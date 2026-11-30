using CK.AppIdentity;
using CK.Core;
using CK.Engine.ReaDI;
using CK.TypeCache;
using CK.TypeScript;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CK.Setup;

/// <summary>
/// The engine of the TypeScript clients (<see cref="TypeScriptClientsAttribute"/>, on the driver of the "TypeScript"
/// client feature), an engine handler: once the legacy engine has generated the code of an App (its TypeScript aspect
/// has selected the packages of each client), it burns in the generated code what the build computes for each client
/// that is the client of a party (<see cref="TypeScriptBinPathAspectConfiguration.ConfigurationPath"/>):
/// <list type="bullet">
///   <item>its <see cref="TypeScriptClientConfiguration.ProjectPath"/>: the resolved target project, relative to the host's
///   project when it is under it;</item>
///   <item>its <see cref="TypeScriptClientConfiguration.Facts"/>: the union of the <see cref="PartyClientFactAttribute"/>
///   of its selected TypeScript packages.</item>
/// </list>
/// It also writes the "$StObjGen/Clients.props" of the host (<see cref="ClientsPropsFileName"/>): one
/// <c>CKClientApplication</c> item per client application (<see cref="TypeScriptBinPathAspectConfiguration.Kind"/>: its
/// folder, its built output, the absolute path of its yarn), that the publication of the host reads to build them (the
/// "buildTransitive" targets of CK.TS.AspNet.Clients).
/// </summary>
[ReaDI]
public sealed class TypeScriptClientsAttributeImpl : EngineAttributeImpl<ICachedType, TypeScriptClientsAttribute>
{
    /// <summary>
    /// The MSBuild file of the client applications, in the "$StObjGen" folder of the host.
    /// </summary>
    public const string ClientsPropsFileName = "Clients.props";

    /// <summary>
    /// Burns the values of the clients of the App and writes its "Clients.props".
    /// </summary>
    /// <param name="monitor">The monitor.</param>
    /// <param name="app">The App.</param>
    /// <param name="legacy">What the legacy engine leaves: the package selection of its TypeScript aspect.</param>
    /// <param name="compiled">The values burnt in the generated code of the App.</param>
    [ReaDI]
    public void BurnClients( IActivityMonitor monitor, AppGenContext app, LegacyAppCode legacy, CompiledConfigurationBuilder compiled )
    {
        // The purely unified App has no host.
        if( app.IsUnifiedPure ) return;
        var binPath = app.Group.Configurations[0];
        var configurations = binPath.FindAspect<TypeScriptBinPathAspectConfiguration>()?
                                    .AllConfigurations
                                    .Cast<TypeScriptBinPathAspectConfiguration>()
                                    .ToList()
                             ?? [];
        // The package selection is published by the TypeScript aspect during the legacy code generation.
        var selection = legacy.Services.GetService( typeof( TypeScriptPackageSelection ) ) as TypeScriptPackageSelection;
        foreach( var ts in configurations.Where( c => c.ConfigurationPath != null && c.Name != null ) )
        {
            var projectPath = ProjectPath( binPath.ProjectPath, ts.TargetProjectPath );
            compiled.Add( monitor, $"{ts.ConfigurationPath}:{nameof( TypeScriptClientConfiguration.ProjectPath )}", projectPath.Path );
            var facts = selection != null ? GetFacts( selection, ts.Name! ) : ClientApplicationFacts.Empty;
            foreach( var (key, value) in facts.Pairs )
            {
                compiled.Add( monitor, $"{ts.ConfigurationPath}:{nameof( TypeScriptClientConfiguration.Facts )}:{key}", value );
            }
            monitor.Info( facts.IsEmpty
                            ? $"TypeScript client '{ts.Name}' in '{projectPath}'."
                            : $"TypeScript client '{ts.Name}' in '{projectPath}' (facts: {facts})." );
        }
        // The client applications: the default one is the last one (the host maps it after the other ones).
        var applications = configurations.Where( ts => ts.Kind != ClientKind.None && ts.Name != null )
                                         .OrderBy( ts => ts.Kind == ClientKind.DefaultApp )
                                         .ToList();
        var items = new System.Text.StringBuilder();
        foreach( var ts in applications )
        {
            var projectPath = ProjectPath( binPath.ProjectPath, ts.TargetProjectPath );
            var outputPath = new NormalizedPath( "dist" ).AppendPart( ts.TargetProjectPath.LastPart ).AppendPart( "browser" );
            var yarn = FindYarn( ts.TargetProjectPath );
            items.Append( "    <CKClientApplication Include=\"" ).Append( Escape( projectPath.Path ) )
                 .Append( "\" Name=\"" ).Append( Escape( ts.Name! ) )
                 .Append( "\" OutputPath=\"" ).Append( Escape( outputPath.Path ) )
                 .Append( "\" Yarn=\"" ).Append( yarn == null ? "" : Escape( yarn.Value.Path ) )
                 .Append( "\" />" ).Append( Environment.NewLine );
        }
        WriteClientsProps( monitor, binPath.ProjectPath, applications.Count > 0 ? items.ToString() : null );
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
    static ClientApplicationFacts GetFacts( TypeScriptPackageSelection selection, string configurationName )
    {
        return ClientApplicationFacts.Create( selection.GetPackages( configurationName )
                                                       .SelectMany( t => t.GetCustomAttributes<PartyClientFactAttribute>( inherit: false ) )
                                                       .Select( a => new KeyValuePair<string, string>( a.Key, a.Value ) ) );
    }
}
