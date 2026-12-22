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
    /// <param name="packages">
    /// The TypeScript packages of the client: the roots of its type set (they are added to the BinPath). A client generates
    /// what its packages register (<see cref="RegisterTypeScriptTypeAttribute{T}"/>) and what its frontier brings: a test
    /// declares the types that it generates with a test package.
    /// </param>
    /// <returns>The "TypeScript" section of the client, that the test can change until the run.</returns>
    public static JsonObject EnsureTypeScriptConfigurationAspect( this BinPathConfiguration binPath,
                                                                  NormalizedPath targetProjectPath,
                                                                  params Type[] packages )
    {
        return EnsureTypeScriptConfigurationAspect( binPath, DefaultClientName, targetProjectPath, packages );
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
    /// <param name="packages">
    /// The TypeScript packages of the client: the roots of its type set (they are added to the BinPath). A client generates
    /// what its packages register (<see cref="RegisterTypeScriptTypeAttribute{T}"/>) and what its frontier brings: a test
    /// declares the types that it generates with a test package.
    /// </param>
    /// <returns>The "TypeScript" section of the client, that the test can change until the run.</returns>
    public static JsonObject EnsureTypeScriptConfigurationAspect( this BinPathConfiguration binPath,
                                                                  string clientName,
                                                                  NormalizedPath targetProjectPath,
                                                                  params Type[] packages )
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
        var ts = EnsureTypeScriptClient( binPath, clientName, packages );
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
    ///   <item>The BinPath gets the <paramref name="packages"/>, the client's type set (named after the client) whose types
    ///   are the <paramref name="packages"/> (its roots), and the types that read the client (<see cref="PartyComponentDirectory"/>
    ///   and <see cref="TypeScriptClientFeatureDriver"/>).</item>
    /// </list>
    /// </summary>
    /// <param name="binPath">This BinPath configuration to configure.</param>
    /// <param name="clientName">The client name (letters and digits, starting with a letter).</param>
    /// <param name="packages">
    /// The TypeScript packages of the client: the roots of its type set (they are added to the BinPath). A client generates
    /// what its packages register (<see cref="RegisterTypeScriptTypeAttribute{T}"/>) and what its frontier brings: a test
    /// declares the types that it generates with a test package.
    /// </param>
    /// <returns>The "TypeScript" section of the client, that the test can change until the run.</returns>
    public static JsonObject EnsureTypeScriptClient( this BinPathConfiguration binPath, string clientName, params Type[] packages )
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
        // A package restricts the packages of the client (a root of its set). The "Types" of a client are packages: a Poco
        // travels by its frontier, a type is generated when a package registers it.
        foreach( var t in packages )
        {
            Throw.CheckArgument( $"'{t:C}' is not a TypeScript package: a client generates what its packages register ([RegisterTypeScriptType]) and what its frontier brings, a test declares the types that it generates with a test package.",
                                 t.GetCustomAttributes( inherit: false ).OfType<ITypeScriptGroupOrPackageAttribute>().Any() );
            clientSet.Types.Add( t );
            binPath.Types.Add( t );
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
    /// The frontier is a <c>[Compile]</c> value, always an object (<c>{ "Types": [...] }</c>): it is also burnt in the
    /// <see cref="BinPathConfiguration.CompiledValues"/> of the BinPath of the client, as the App builder does (the engine
    /// compiles it into the filter of the client and burns it absent).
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
        if( frontier.Length == 0 ) frontier = new[] { "AllExchangeable" };
        client["Cris"] = new JsonObject
        {
            ["Frontier"] = new JsonObject { ["Types"] = new JsonArray( frontier.Select( f => (JsonNode?)f ).ToArray() ) }
        };
        // The path of the frontier in the configuration of the App.
        var path = $"AppIdentity:Local:{PartyClientConfiguration.FeatureName}:{client.GetPropertyName()}:Cris:Frontier";
        var compiled = binPath!.CompiledValues;
        foreach( var k in compiled.Keys.Where( k => k.Equals( path, StringComparison.OrdinalIgnoreCase )
                                                    || k.StartsWith( path + ':', StringComparison.OrdinalIgnoreCase ) ).ToList() )
        {
            compiled.Remove( k );
        }
        for( int i = 0; i < frontier.Length; ++i ) compiled[$"{path}:Types:{i}"] = frontier[i];
        return typeScript;
    }
}
