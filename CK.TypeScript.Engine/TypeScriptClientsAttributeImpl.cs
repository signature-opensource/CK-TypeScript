using CK.AppIdentity;
using CK.Core;
using CK.Engine.ReaDI;
using CK.TypeCache;
using CK.TypeScript;
using CK.TypeScript.CodeGen;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CK.Setup;

/// <summary>
/// The TypeScript engine, the engine of the "TypeScript" client feature (<see cref="TypeScriptClientsAttribute"/>, on the
/// driver of the feature): the TypeScript targets are the clients of the root party of the App that have the feature.
/// <list type="bullet">
///   <item>In the App: the targets (<see cref="TypeScriptTargets"/>, that the engines of the other client features
///   complete, then <see cref="TypeScriptClients"/>), the selection of their packages (<see cref="TypeScriptPackageSelection"/>),
///   the values burnt in the generated code for each client (<see cref="TypeScriptClientConfiguration.ProjectPath"/>,
///   <see cref="TypeScriptClientConfiguration.Facts"/>: the union of the <see cref="PartyClientFactAttribute"/> of its
///   selected packages) and the "$StObjGen/Clients.props" of the host (<see cref="ClientsPropsFileName"/>: one
///   <c>CKClientApplication</c> item per client application, its folder, its built output, the absolute path of its
///   yarn, that the publication of the host reads to build them: the "buildTransitive" targets of CK.TS.AspNet.Clients).</item>
///   <item>In each target (<see cref="TypeScriptGenContext"/>): the <see cref="TypeScriptInitializer"/> (the engines of
///   the target add their global generators), the <see cref="TypeScriptContext"/>, the resource space and the install of
///   the "ck-gen" folder.</item>
///   <item>At the end of the run, when nothing failed: the files of the targets ("package.json", yarn, the integration).</item>
/// </list>
/// </summary>
[ReaDI]
public sealed class TypeScriptClientsAttributeImpl : EngineAttributeImpl<ICachedType, TypeScriptClientsAttribute>
{
    /// <summary>
    /// The MSBuild file of the client applications, in the "$StObjGen" folder of the host.
    /// </summary>
    public const string ClientsPropsFileName = "Clients.props";

    /// <summary>
    /// Reads the TypeScript targets of the App: the clients of its root party whose "TypeScript" feature is there (true
    /// or its section).
    /// </summary>
    /// <param name="monitor">The monitor.</param>
    /// <param name="app">The App.</param>
    /// <param name="check">The check of the party of the App. Null when the App has no party components.</param>
    /// <returns>The targets, null on error.</returns>
    [ReaDI]
    public TypeScriptTargets? ReadTargets( IActivityMonitor monitor, AppGenContext app, PartyConfigurationCheck? check = null )
    {
        var targets = new List<TypeScriptTargetConfiguration>();
        // The purely unified App has no host.
        if( app.IsUnifiedPure || check == null || check.Parties.Count == 0 ) return new TypeScriptTargets( targets );
        // The clients are declared by the root party (the instances of a fleet App share the clients of their template).
        if( !PartyClientAppBuilderContributor.TryReadClients( monitor, check.Parties[0].Resolution.Local.Anchor, out var clients ) )
        {
            return null;
        }
        if( clients == null ) return new TypeScriptTargets( targets );
        bool success = true;
        var binPath = app.Group.Configurations[0];
        foreach( var (name, client) in clients.Clients )
        {
            var declaration = client.Features.TryGetSlot( TypeScriptAppBuilderContributor.FeatureName );
            if( declaration == null || PartyConfigurationCheck.IsFalse( declaration ) ) continue;
            // A bare true has no section: the defaults of the model.
            var section = declaration.Value == null ? declaration : null;
            var t = TypeScriptTargetConfiguration.Read( monitor, name, client.Features.Owner!, section, binPath );
            if( t == null ) success = false;
            else targets.Add( t );
        }
        return success ? new TypeScriptTargets( targets ) : null;
    }

    /// <summary>
    /// Checks the targets of the App once the engines of the other client features have completed them.
    /// </summary>
    /// <param name="monitor">The monitor.</param>
    /// <param name="app">The App.</param>
    /// <param name="targets">The closed targets.</param>
    /// <returns>The checked targets, null on error.</returns>
    [ReaDI]
    public TypeScriptClients? CheckTargets( IActivityMonitor monitor, AppGenContext app, Closed<TypeScriptTargets> targets )
    {
        var configurations = targets.Value.Close();
        bool success = true;
        foreach( var g in configurations.GroupBy( c => c.TargetProjectPath.Path, StringComparer.OrdinalIgnoreCase ).Where( g => g.Count() > 1 ) )
        {
            monitor.Error( $"The TypeScript clients '{g.Select( c => c.Name ).Concatenate( "', '" )}' of {app} have the same target project '{g.Key}': each client must target a different project." );
            success = false;
        }
        foreach( var c in configurations )
        {
            // The Name is an identifier (it is used in a folder, a TypeFilterName and a request path).
            if( !IsValidName( c.Name ) )
            {
                monitor.Error( $"Invalid TypeScript client name '{c.Name}': it must contain only letters and digits and start with a letter." );
                success = false;
            }
            if( c.Kind != ClientKind.None && c.DevServerPort is not (> 0 and <= 65535) )
            {
                monitor.Error( $"The TypeScript client '{c.Name}' is a client application: it requires a DevServerPort (between 1 and 65535)." );
                success = false;
            }
            // This test is important: the TypeFilterName MUST be "None" or start with "TypeScript".
            if( c.TypeFilterName != "None" && !c.TypeFilterName.StartsWith( "TypeScript" ) )
            {
                monitor.Error( $"Invalid TypeFilterName '{c.TypeFilterName}' of the TypeScript client '{c.Name}': it must be \"None\" or start with \"TypeScript\"." );
                success = false;
            }
        }
        // In an App (a host): the request paths are unique, there is at most one default client application.
        foreach( var g in configurations.Where( c => c.RequestPath != null ).GroupBy( c => c.RequestPath!, StringComparer.OrdinalIgnoreCase ).Where( g => g.Count() > 1 ) )
        {
            monitor.Error( $"The TypeScript clients '{g.Select( c => c.Name ).Concatenate( "', '" )}' of {app} have the same request path \"{g.Key}\"." );
            success = false;
        }
        foreach( var g in configurations.Where( c => c.Kind != ClientKind.None && c.DevServerPort != null ).GroupBy( c => c.DevServerPort ).Where( g => g.Count() > 1 ) )
        {
            monitor.Error( $"The client applications '{g.Select( c => c.Name ).Concatenate( "', '" )}' of {app} have the same DevServerPort {g.Key}." );
            success = false;
        }
        var defaults = configurations.Where( c => c.Kind == ClientKind.DefaultApp ).ToList();
        if( defaults.Count > 1 )
        {
            monitor.Error( $"The {app} has more than one default client application: '{defaults.Select( c => c.Name ).Concatenate( "', '" )}'." );
            success = false;
        }
        // The TypeFilterName is registered (as an ExchangeableRuntimeFilter): each set of types must be uniquely identified.
        foreach( var g in configurations.Where( c => c.TypeFilterName != "None" ).GroupBy( c => c.TypeFilterName, StringComparer.OrdinalIgnoreCase ).Where( g => g.Count() > 1 ) )
        {
            monitor.Error( $"The TypeScript clients '{g.Select( c => c.Name ).Concatenate( "', '" )}' of {app} have the same TypeFilterName \"{g.Key}\": they identify different sets of types for the serialization layer." );
            success = false;
        }
        // The type set of each client (named after it).
        var binPath = app.Group.Configurations[0];
        var result = new List<TypeScriptGenContext>();
        foreach( var c in configurations )
        {
            var clientSet = binPath.FindTypeSet( c.Name );
            if( clientSet == null || !app.Group.TypeSets.TryGetValue( clientSet.Name, out var members ) )
            {
                monitor.Error( $"The type set '{c.Name}' of the TypeScript client '{c.Name}' of {app} has not been computed." );
                success = false;
                continue;
            }
            result.Add( new TypeScriptGenContext( app, c, clientSet, members ) );
        }
        return success ? new TypeScriptClients( result ) : null;

        static bool IsValidName( string name ) => name.Length > 0 && char.IsAsciiLetter( name[0] ) && name.All( char.IsAsciiLetterOrDigit );
    }

    /// <summary>
    /// Selects the packages of each target of the App (the package implementations of the types of the App, read from
    /// the type cache: the engine handlers of the packages).
    /// </summary>
    /// <param name="monitor">The monitor.</param>
    /// <param name="app">The App.</param>
    /// <param name="clients">The targets of the App.</param>
    /// <returns>The selection, null on error.</returns>
    [ReaDI]
    public TypeScriptPackageSelection? SelectPackages( IActivityMonitor monitor, AppGenContext app, TypeScriptClients clients )
    {
        var allPackages = TypeScriptInitializer.GetAllPackages( monitor, app.Group.ConfiguredTypes.AllTypes );
        if( allPackages == null ) return null;
        var space = TypeScriptInitializer.GetSpace( monitor, app.Group.TypeCache, allPackages );
        var selection = new Dictionary<string, TypeScriptPackageSelection.Target>();
        bool success = true;
        foreach( var target in clients.Targets )
        {
            var s = TypeScriptInitializer.SelectPackages( monitor, app.Group.TypeCache, target.Configuration, target.ClientSet, target.Members, allPackages, space );
            if( s == null ) success = false;
            else selection.Add( target.Configuration.Name, s );
        }
        return success ? new TypeScriptPackageSelection( selection ) : null;
    }

    /// <summary>
    /// Burns the values of the clients of the App and writes its "Clients.props".
    /// </summary>
    /// <param name="monitor">The monitor.</param>
    /// <param name="app">The App.</param>
    /// <param name="clients">The targets of the App.</param>
    /// <param name="selection">The selected packages of the targets.</param>
    /// <param name="compiled">The values burnt in the generated code of the App.</param>
    [ReaDI]
    public void BurnClients( IActivityMonitor monitor, AppGenContext app, TypeScriptClients clients, TypeScriptPackageSelection selection, CompiledConfigurationBuilder compiled )
    {
        // The purely unified App has no host.
        if( app.IsUnifiedPure ) return;
        var binPath = app.Group.Configurations[0];
        var configurations = clients.Targets.Select( t => t.Configuration ).ToList();
        foreach( var ts in configurations )
        {
            var projectPath = ProjectPath( binPath.ProjectPath, ts.TargetProjectPath );
            compiled.Add( monitor, $"{ts.ConfigurationPath}:{nameof( TypeScriptClientConfiguration.ProjectPath )}", projectPath.Path );
            var facts = GetFacts( selection, ts.Name );
            foreach( var (key, value) in facts.Pairs )
            {
                compiled.Add( monitor, $"{ts.ConfigurationPath}:{nameof( TypeScriptClientConfiguration.Facts )}:{key}", value );
            }
            monitor.Info( facts.IsEmpty
                            ? $"TypeScript client '{ts.Name}' in '{projectPath}'."
                            : $"TypeScript client '{ts.Name}' in '{projectPath}' (facts: {facts})." );
        }
        // The client applications: the default one is the last one (the host maps it after the other ones).
        var applications = configurations.Where( ts => ts.Kind != ClientKind.None )
                                         .OrderBy( ts => ts.Kind == ClientKind.DefaultApp )
                                         .ToList();
        var items = new System.Text.StringBuilder();
        foreach( var ts in applications )
        {
            var projectPath = ProjectPath( binPath.ProjectPath, ts.TargetProjectPath );
            var outputPath = new NormalizedPath( "dist" ).AppendPart( ts.TargetProjectPath.LastPart ).AppendPart( "browser" );
            var yarn = FindYarn( ts.TargetProjectPath );
            items.Append( "    <CKClientApplication Include=\"" ).Append( Escape( projectPath.Path ) )
                 .Append( "\" Name=\"" ).Append( Escape( ts.Name ) )
                 .Append( "\" OutputPath=\"" ).Append( Escape( outputPath.Path ) )
                 .Append( "\" Yarn=\"" ).Append( yarn == null ? "" : Escape( yarn.Value.Path ) )
                 .Append( "\" />" ).Append( Environment.NewLine );
        }
        WriteClientsProps( monitor, binPath.ProjectPath, applications.Count > 0 ? items.ToString() : null );
    }

    /// <summary>
    /// Opens the TypeScript targets of the App.
    /// </summary>
    /// <param name="app">The App.</param>
    /// <param name="clients">The targets of the App.</param>
    /// <returns>The targets.</returns>
    [ReaDI]
    public IReadOnlyList<TypeScriptGenContext> OpenTargets( AppGenContext app, TypeScriptClients clients ) => clients.Targets;

    /// <summary>
    /// Creates the files to save at the end of the run.
    /// </summary>
    /// <param name="gen">The run.</param>
    /// <returns>The targets to save.</returns>
    [ReaDI]
    public TypeScriptSaves CreateSaves( GenContext gen ) => new TypeScriptSaves();

    /// <summary>
    /// Starts the code generation of a target: its <see cref="TypeScriptInitializer"/>, that the engines of the target
    /// complete (their global generators).
    /// </summary>
    /// <param name="monitor">The monitor.</param>
    /// <param name="target">The target.</param>
    /// <param name="typeSystem">The locked Poco type system.</param>
    /// <param name="selection">The selected packages.</param>
    /// <param name="layer">The serialization layer (absent without the Poco serialization).</param>
    /// <returns>The initializer, null on error.</returns>
    [ReaDI]
    public TypeScriptInitializer? StartCode( IActivityMonitor monitor,
                                             TypeScriptGenContext target,
                                             IPocoTypeSystem typeSystem,
                                             TypeScriptPackageSelection selection,
                                             PocoSerializationLayer? layer = null )
    {
        // The JSON names and the runtime filter require the Json serialization: "JSON is here" when the App contains
        // its support type.
        Throw.DebugAssert( typeof( CommonPocoJsonSupport ).Assembly.GetName().Name == "CK.Poco.Exc.Json" );
        bool isJsonHere = layer != null
                          && target.App.Group.TypeCache.Find( typeof( CommonPocoJsonSupport ) ) is { } json
                          && target.App.Contains( json );
        return TypeScriptInitializer.Create( monitor,
                                             target,
                                             typeSystem.SetManager.AllExchangeable,
                                             isJsonHere ? layer : null,
                                             selection.Get( target.Configuration.Name ) );
    }

    /// <summary>
    /// Creates the <see cref="TypeScriptContext"/> of a target once its initializer is closed: the TypeScript exchangeable
    /// set (registered as a runtime filter in the serialization layer when the Json serialization is here), its names.
    /// </summary>
    /// <param name="monitor">The monitor.</param>
    /// <param name="target">The target.</param>
    /// <param name="initializer">The closed initializer.</param>
    /// <param name="layer">The serialization layer (the runtime filters are registered before it is closed).</param>
    /// <returns>The context, null on error.</returns>
    [ReaDI]
    public TypeScriptContext? CreateContext( IActivityMonitor monitor,
                                             TypeScriptGenContext target,
                                             Closed<TypeScriptInitializer> initializer,
                                             PocoSerializationLayer? layer = null )
    {
        var i = initializer.Value;
        var tsSet = i.Close( monitor );
        // The JSON names of the TypeScript exchangeable set (a dedicated name map when the sets differ: this cannot be a
        // subset of the names because of anonymous record names that expose their fields).
        IPocoTypeNameMap? names = null;
        var serialization = i.SerializationLayer;
        if( serialization != null && target.Configuration.TypeFilterName != "None" )
        {
            names = tsSet.SameContentAs( i.AllExchangeableSet )
                        ? serialization.SerializableNames
                        : serialization.SerializableNames.Clone( tsSet );
            // Regardless of whether it is the same as AllExchangeable or a sub set, the ExchangeableRuntimeFilter is registered.
            if( !serialization.RegisterExchangeableRuntimeFilter( monitor, target.Configuration.TypeFilterName, tsSet ) ) return null;
        }
        var context = new TypeScriptContext( i, tsSet, names );
        return context.StartCode( monitor ) ? context : null;
    }

    /// <summary>
    /// Creates the configuration of the resource space of a target.
    /// </summary>
    [ReaDI]
    public ResSpaceConfiguration? StartSpace( IActivityMonitor monitor, TypeScriptGenContext target, TypeScriptContext context ) => context.StartSpace( monitor );

    /// <summary>
    /// Sorts the packages of the resource space of a target once its configuration is closed (the packages register
    /// themselves in it: <see cref="TypeScriptGroupOrPackageAttributeImpl.RegisterPackage"/>).
    /// </summary>
    [ReaDI]
    public ResSpaceData? Sort( IActivityMonitor monitor, TypeScriptGenContext target, TypeScriptContext context, Closed<ResSpaceConfiguration> space ) => context.Sort( monitor, space.Value );

    /// <summary>
    /// Exposes the TypeScript code of a target (<see cref="TypeScriptContext.Root"/>) once its resource space is sorted:
    /// the engines of the target contribute to it (the packages: <see cref="TypeScriptGroupOrPackageAttributeImpl.GenerateCode"/>),
    /// then it is published.
    /// </summary>
    [ReaDI]
    public TypeScriptRoot OpenCode( TypeScriptGenContext target, TypeScriptContext context, ResSpaceData space ) => context.Root;

    /// <summary>
    /// Generates and publishes the TypeScript code of a target once the engines of the target have contributed to it.
    /// </summary>
    [ReaDI]
    public TypeScriptCode? Publish( IActivityMonitor monitor, TypeScriptGenContext target, TypeScriptContext context, Closed<TypeScriptRoot> code ) => context.Publish( monitor );

    /// <summary>
    /// Creates the builder of the resource space of a target.
    /// </summary>
    [ReaDI]
    public ResSpaceBuilder? StartInstall( IActivityMonitor monitor, TypeScriptGenContext target, TypeScriptContext context, ResSpaceData space, TypeScriptCode code )
    {
        return context.StartInstall( monitor, space, code );
    }

    /// <summary>
    /// Installs the "ck-gen" folder of a target once the builder of its resource space is closed. Its other files are
    /// saved at the end of the run.
    /// </summary>
    [ReaDI]
    public void Install( IActivityMonitor monitor, TypeScriptGenContext target, TypeScriptContext context, ResSpaceData space, Closed<ResSpaceBuilder> builder, TypeScriptSaves saves )
    {
        if( context.Install( monitor, builder.Value ) )
        {
            monitor.Info( "Deferring files save and target project integration." );
            saves._contexts.Add( context );
        }
    }

    /// <summary>
    /// Saves the files of the targets ("package.json", yarn, the integration) when nothing failed.
    /// </summary>
    [ReaDI]
    public void Save( IActivityMonitor monitor, Ending<GenContext> gen, TypeScriptSaves saves )
    {
        foreach( var c in saves._contexts )
        {
            c.Save( monitor );
        }
    }

    // The target project of a client: relative to the host's project when it is under it, absolute otherwise.
    static NormalizedPath ProjectPath( NormalizedPath hostProject, NormalizedPath targetProjectPath )
    {
        return !hostProject.IsEmptyPath && targetProjectPath.StartsWith( hostProject )
                ? targetProjectPath.RemovePrefix( hostProject )
                : targetProjectPath;
    }

    // The "$StObjGen/Clients.props" of the host (when the BinPath has a host project): written when it changes, deleted
    // without client application.
    static void WriteClientsProps( IActivityMonitor monitor, NormalizedPath hostProject, string? items )
    {
        if( hostProject.IsEmptyPath || !System.IO.Directory.Exists( hostProject ) ) return;
        var file = hostProject.AppendPart( "$StObjGen" ).AppendPart( ClientsPropsFileName );
        try
        {
            if( items == null )
            {
                if( System.IO.File.Exists( file ) ) System.IO.File.Delete( file );
                return;
            }
            var nl = Environment.NewLine;
            // The publication reads it when it runs (the MSBuild task on its target): the builder writes it during the build of
            // the host, after the evaluation of the host project.
            var text = $"<Project>{nl}  <!-- Generated by the TypeScript engine (the client applications of the host): do not edit. -->{nl}"
                       + $"  <ItemGroup>{nl}{items}  </ItemGroup>{nl}"
                       + $"  <Target Name=\"CKGetClientApplications\" Returns=\"@(CKClientApplication)\" />{nl}</Project>{nl}";
            if( System.IO.File.Exists( file ) && System.IO.File.ReadAllText( file ) == text ) return;
            System.IO.Directory.CreateDirectory( file.RemoveLastPart() );
            System.IO.File.WriteAllText( file, text );
        }
        catch( Exception ex )
        {
            monitor.Error( $"While writing '{file}'.", ex );
        }
    }

    static string Escape( string s ) => System.Security.SecurityElement.Escape( s );

    // The yarn of a client application: the first ".yarn/releases/yarn*js" in or above its folder (the lookup of its dev
    // server).
    static NormalizedPath? FindYarn( NormalizedPath projectPath )
    {
        for( var d = projectPath; !d.IsEmptyPath; d = d.RemoveLastPart() )
        {
            var releases = d.AppendPart( ".yarn" ).AppendPart( "releases" );
            if( System.IO.Directory.Exists( releases ) )
            {
                var yarn = System.IO.Directory.GetFiles( releases )
                                              .FirstOrDefault( f => System.IO.Path.GetFileName( f ).StartsWith( "yarn" ) && f.EndsWith( "js" ) );
                if( yarn != null ) return new NormalizedPath( yarn );
            }
        }
        return null;
    }

    // The union of the facts of the selected packages of a client.
    static ClientApplicationFacts GetFacts( TypeScriptPackageSelection selection, string targetName )
    {
        return ClientApplicationFacts.Create( selection.GetPackages( targetName )
                                                       .SelectMany( t => t.GetCustomAttributes<PartyClientFactAttribute>( inherit: false ) )
                                                       .Select( a => new KeyValuePair<string, string>( a.Key, a.Value ) ) );
    }
}
