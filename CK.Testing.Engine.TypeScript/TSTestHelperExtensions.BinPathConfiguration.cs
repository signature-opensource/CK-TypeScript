using CK.AppIdentity;
using CK.Core;
using CK.Setup;
using CK.TypeScript;
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

namespace CK.Testing;

public static partial class TSTestHelperExtensions
{
    // The BinPath of each "TypeScript" section that EnsureTypeScriptClient returns (EnsureCrisFrontier burns in its CompiledValues).
    static readonly ConditionalWeakTable<JsonObject, BinPathConfiguration> _tsSections = new();

    /// <summary>
    /// The name of the client that <see cref="EnsureTypeScriptConfigurationAspect(BinPathConfiguration, NormalizedPath, Type[])"/>
    /// declares.
    /// </summary>
    public const string DefaultClientName = "Client";

    /// <summary>
    /// Declares the <see cref="DefaultClientName"/> TypeScript client of the App of this BinPath, configured for the
    /// <paramref name="targetProjectPath"/> (see <see cref="EnsureTypeScriptConfigurationAspect(BinPathConfiguration, string, NormalizedPath, Type[])"/>).
    /// </summary>
    /// <param name="binPath">This BinPath configuration to configure.</param>
    /// <param name="targetProjectPath">
    /// Obtained from <see cref="GetTypeScriptInlineTargetProjectPath(IMonitorTestHelper, string?)"/> or one of
    /// the other similar methods.
    /// </param>
    /// <param name="tsTypes">The types to generate in TypeScript.</param>
    /// <returns>The "TypeScript" section of the client, that the test can change until the run.</returns>
    public static JsonObject EnsureTypeScriptConfigurationAspect( this BinPathConfiguration binPath,
                                                                  NormalizedPath targetProjectPath,
                                                                  params Type[] tsTypes )
    {
        return EnsureTypeScriptConfigurationAspect( binPath, DefaultClientName, targetProjectPath, tsTypes );
    }

    /// <summary>
    /// Declares a TypeScript client of the App of this BinPath (see <see cref="EnsureTypeScriptClient(BinPathConfiguration, string, Type[])"/>)
    /// configured for the <paramref name="targetProjectPath"/>: its path drives the test mode (a "TSGeneratedOnly" target doesn't
    /// install Yarn nor Jest and has no integration).
    /// </summary>
    /// <param name="binPath">This BinPath configuration to configure.</param>
    /// <param name="clientName">The client name (letters and digits, starting with a letter).</param>
    /// <param name="targetProjectPath">
    /// Obtained from <see cref="GetTypeScriptInlineTargetProjectPath(IMonitorTestHelper, string?)"/> or one of
    /// the other similar methods.
    /// </param>
    /// <param name="tsTypes">The types to generate in TypeScript.</param>
    /// <returns>The "TypeScript" section of the client, that the test can change until the run.</returns>
    public static JsonObject EnsureTypeScriptConfigurationAspect( this BinPathConfiguration binPath,
                                                                  string clientName,
                                                                  NormalizedPath targetProjectPath,
                                                                  params Type[] tsTypes )
    {
        // The target path is (or is below) a path that the TestHelper methods give.
        var mode = targetProjectPath.Parts.LastOrDefault( p => p is "TSGeneratedOnly" or "TSInlineTests" );
        var testMode = mode switch
        {
            "TSGeneratedOnly" => GenerateMode.GenerateOnly,
            "TSInlineTests" => GenerateMode.Inline,
            _ => Throw.ArgumentException<GenerateMode>( nameof( targetProjectPath ), $"""
                                                        Unsupported target project path: '{targetProjectPath}'.
                                                        The target path must be obtained with TestHelper methods (or be below such a path):
                                                        - GetTypeScriptGeneratedOnlyTargetProjectPath()
                                                        - GetTypeScriptInlineTargetProjectPath()
                                                        """ )
        };
        var ts = EnsureTypeScriptClient( binPath, clientName, tsTypes );
        ts[nameof( TypeScriptClientConfiguration.TargetProjectPath )] = targetProjectPath.Path;
        if( testMode == GenerateMode.GenerateOnly )
        {
            ts[nameof( TypeScriptClientConfiguration.AutoInstallJest )] = false;
            ts[nameof( TypeScriptClientConfiguration.InstallYarn )] = nameof( YarnInstallOption.None );
            ts[nameof( TypeScriptClientConfiguration.IntegrationMode )] = nameof( CKGenIntegrationMode.None );
        }
        return ts;
    }

    /// <summary>
    /// Declares a TypeScript client of the App of this BinPath: there is no TypeScript without a client (the targets are
    /// the clients of the root party of the App that have the "TypeScript" client feature). The client's "TypeScript"
    /// section is reset: the test configures it (its "TargetProjectPath" defaults to "Clients/{clientName}" in the
    /// ProjectPath of the BinPath).
    /// <list type="bullet">
    ///   <item>The configuration of the AppContext of the run (<see cref="EngineTestHelperExtensions.EnsureAppContextConfiguration(EngineConfiguration)"/>)
    ///   gets a party ("AppIdentity", unless the test declares one) and its client ("Local:PartyClient:{clientName}")
    ///   with its "TypeScript" section.</item>
    ///   <item>The BinPath gets the client's type set (named after the client) whose types are the TypeScript packages and
    ///   groups among the <paramref name="tsTypes"/> (its roots), the other <paramref name="tsTypes"/> (the set would register
    ///   its Pocos), and the types that read the client (<see cref="PartyComponentDirectory"/> and <see cref="TypeScriptClientFeatureDriver"/>).</item>
    ///   <item>The <paramref name="tsTypes"/> are also the "Types" of the "TypeScript" section: they are generated.</item>
    /// </list>
    /// </summary>
    /// <param name="binPath">This BinPath configuration to configure.</param>
    /// <param name="clientName">The client name (letters and digits, starting with a letter).</param>
    /// <param name="tsTypes">The types to generate in TypeScript.</param>
    /// <returns>The "TypeScript" section of the client, that the test can change until the run.</returns>
    public static JsonObject EnsureTypeScriptClient( this BinPathConfiguration binPath, string clientName, params Type[] tsTypes )
    {
        Throw.CheckNotNullArgument( binPath );
        Throw.CheckNotNullOrWhiteSpaceArgument( clientName );
        Throw.CheckArgument( "The BinPath must belong to an engine configuration.", binPath.Owner != null );
        // The types that read the clients: the directory of the party components (its engine checks the party and
        // reads its clients) and the driver of the "TypeScript" client feature (the TypeScript engine).
        binPath.Types.Add( typeof( PartyComponentDirectory ) );
        binPath.Types.Add( typeof( TypeScriptClientFeatureDriver ) );
        // The type set of the client.
        var clientSet = binPath.FindTypeSet( clientName );
        if( clientSet == null )
        {
            clientSet = new TypeSetConfiguration( clientName );
            binPath.AddTypeSet( clientSet );
        }
        // A package restricts the packages of the client (a root of its set); the other types are members of the set when
        // they are in the BinPath (in the set, a Poco would be registered by the set: useless with a frontier).
        foreach( var t in tsTypes )
        {
            if( t.GetCustomAttributes( inherit: false ).OfType<ITypeScriptGroupOrPackageAttribute>().Any() ) clientSet.Types.Add( t );
            else binPath.Types.Add( t );
        }
        // The App of the BinPath: "App" for the single App, "Apps:{Name}" otherwise (the BinPaths must be added first).
        var appContext = binPath.Owner.EnsureAppContextConfiguration();
        var app = binPath.Owner.BinPaths.Count == 1
                    ? Ensure( appContext, "App" )
                    : Ensure( Ensure( appContext, "Apps" ), binPath.Name );
        var identity = Ensure( app, "AppIdentity" );
        identity["FullName"] ??= "Test/$TypeScriptTest";
        var client = Ensure( Ensure( Ensure( identity, "Local" ), PartyClientConfiguration.FeatureName ), clientName );
        var ts = new JsonObject();
        client[TypeScriptAppBuilderContributor.FeatureName] = ts;
        _tsSections.AddOrUpdate( ts, binPath );
        if( tsTypes.Length > 0 )
        {
            ts[nameof( TypeScriptClientConfiguration.Types )] = new JsonArray( tsTypes.Select( t => (JsonNode?)new JsonObject { ["Name"] = t.GetWeakAssemblyQualifiedName() } ).ToArray() );
        }
        return ts;

        static JsonObject Ensure( JsonObject o, string key )
        {
            if( o[key] is JsonObject e ) return e;
            e = new JsonObject();
            o[key] = e;
            return e;
        }
    }

    /// <summary>
    /// Gives a frontier made of types to the client of this "TypeScript" section (see <see cref="EnsureCrisFrontier(JsonObject, string[])"/>):
    /// these Poco types (the commands that the client sends), with their closure.
    /// </summary>
    /// <param name="typeScript">The "TypeScript" section of a client.</param>
    /// <param name="type">The first type of the frontier.</param>
    /// <param name="others">The other types of the frontier.</param>
    /// <returns>This section.</returns>
    public static JsonObject EnsureCrisFrontier( this JsonObject typeScript, Type type, params Type[] others )
    {
        Throw.CheckNotNullArgument( type );
        return EnsureCrisFrontier( typeScript, others.Prepend( type ).Select( t => $"{t.FullName}, {t.Assembly.GetName().Name}" ).ToArray() );
    }

    /// <summary>
    /// Gives a frontier to the client of this "TypeScript" section: its "Cris" client feature (CK.Cris.AspNet: the App must
    /// contain it, an unknown client feature is an error). Every client that gets the TypeScript of the Cris commands needs
    /// one: its Poco types are the ones of its frontier.
    /// <para>
    /// The Pocos (<see cref="IPoco"/>) listed without TypeScript settings by the "Types" of this section are removed: the
    /// frontier brings them (they would be useless).
    /// </para>
    /// <para>
    /// The frontier is a <c>[Compile]</c> value: it is also burnt in the <see cref="BinPathConfiguration.CompiledValues"/> of
    /// the BinPath of the client, as the App builder does (the engine replaces it by the name of the filter of the client).
    /// This section must be the one that <see cref="EnsureTypeScriptClient(BinPathConfiguration, string, Type[])"/> returned.
    /// </para>
    /// </summary>
    /// <param name="typeScript">The "TypeScript" section of a client.</param>
    /// <param name="frontier">
    /// The frontier: "AllExchangeable" (its public commands), "None" (the protocol only), a named frontier or a list of
    /// assembly qualified names and globs ("*, Assembly").
    /// </param>
    /// <returns>This section.</returns>
    public static JsonObject EnsureCrisFrontier( this JsonObject typeScript, params string[] frontier )
    {
        Throw.CheckNotNullArgument( typeScript );
        var client = typeScript.Parent as JsonObject;
        Throw.CheckArgument( "This must be the \"TypeScript\" section that EnsureTypeScriptClient returned.",
                             client != null && _tsSections.TryGetValue( typeScript, out _ ) );
        _tsSections.TryGetValue( typeScript, out var binPath );
        client["Cris"] = new JsonObject
        {
            ["Frontier"] = frontier.Length switch
            {
                0 => "AllExchangeable",
                1 => frontier[0],
                _ => new JsonArray( frontier.Select( f => (JsonNode?)f ).ToArray() )
            }
        };
        // The path of the frontier in the configuration of the App.
        var path = $"AppIdentity:Local:{PartyClientConfiguration.FeatureName}:{client.GetPropertyName()}:Cris:Frontier";
        var compiled = binPath!.CompiledValues;
        foreach( var k in compiled.Keys.Where( k => k.Equals( path, StringComparison.OrdinalIgnoreCase )
                                                    || k.StartsWith( path + ':', StringComparison.OrdinalIgnoreCase ) ).ToList() )
        {
            compiled.Remove( k );
        }
        if( frontier.Length <= 1 ) compiled[path] = frontier.Length == 0 ? "AllExchangeable" : frontier[0];
        else for( int i = 0; i < frontier.Length; ++i ) compiled[$"{path}:{i}"] = frontier[i];
        if( typeScript[nameof( TypeScriptClientConfiguration.Types )] is JsonArray types )
        {
            foreach( var alone in types.OfType<JsonObject>()
                                       .Where( o => o.Count == 1
                                                    && (string?)o["Name"] is string n
                                                    && Type.GetType( n, throwOnError: false ) is Type t
                                                    && typeof( IPoco ).IsAssignableFrom( t ) )
                                       .ToList() )
            {
                types.Remove( alone );
            }
            if( types.Count == 0 ) typeScript.Remove( nameof( TypeScriptClientConfiguration.Types ) );
        }
        return typeScript;
    }

    /// <summary>
    /// Adds the TypeScript settings of a type to this "TypeScript" section of a client (its "Types").
    /// </summary>
    /// <param name="typeScript">The "TypeScript" section of a client.</param>
    /// <param name="type">The type.</param>
    /// <param name="settings">The TypeScript settings of the type (none: the type is generated with its default settings).</param>
    /// <returns>This section.</returns>
    public static JsonObject AddType( this JsonObject typeScript, Type type, TypeScriptTypeAttribute? settings = null )
    {
        Throw.CheckNotNullArgument( type );
        return AddType( typeScript, type.GetWeakAssemblyQualifiedName()!, settings );
    }

    /// <summary>
    /// Adds the TypeScript settings of a type or a type name pattern to this "TypeScript" section of a client (its "Types").
    /// An existing entry with the same name is replaced.
    /// </summary>
    /// <param name="typeScript">The "TypeScript" section of a client.</param>
    /// <param name="name">The assembly qualified type name or a type name pattern.</param>
    /// <param name="settings">The TypeScript settings (only the Folder for a pattern).</param>
    /// <returns>This section.</returns>
    public static JsonObject AddType( this JsonObject typeScript, string name, TypeScriptTypeAttribute? settings = null )
    {
        Throw.CheckNotNullArgument( typeScript );
        Throw.CheckNotNullOrWhiteSpaceArgument( name );
        if( typeScript[nameof( TypeScriptClientConfiguration.Types )] is not JsonArray types )
        {
            types = new JsonArray();
            typeScript[nameof( TypeScriptClientConfiguration.Types )] = types;
        }
        var existing = types.FirstOrDefault( t => t is JsonObject o && (string?)o["Name"] == name );
        if( existing != null ) types.Remove( existing );
        var e = new JsonObject { ["Name"] = name };
        if( settings != null )
        {
            if( settings.TypeName != null ) e["TypeName"] = settings.TypeName;
            if( settings.Folder != null ) e["Folder"] = settings.Folder;
            if( settings.FileName != null ) e["FileName"] = settings.FileName;
            if( settings.SameFileAs != null ) e["SameFileAs"] = settings.SameFileAs.GetWeakAssemblyQualifiedName();
            if( settings.SameFolderAs != null ) e["SameFolderAs"] = settings.SameFolderAs.GetWeakAssemblyQualifiedName();
        }
        types.Add( e );
        return typeScript;
    }
}
