using CK.AppIdentity;
using CK.Core;
using CK.Engine.ReaDI;
using CK.Setup;
using CK.Testing;
using CK.TypeCache;
using NUnit.Framework;
using Shouldly;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

namespace CK.TypeScript.Tests;

/// <summary>
/// A web build for the tests (the role of "NgApp"): the "FakeApp" key of a client (its "RequestPath" and
/// "DevServerPort") makes it a client application.
/// </summary>
[FakeClientApplication]
public sealed class FakeClientApplicationEngine { }

[System.AttributeUsage( System.AttributeTargets.Class, AllowMultiple = false, Inherited = false )]
public sealed class FakeClientApplicationAttribute : EngineAttribute
{
    public FakeClientApplicationAttribute()
        : base( "CK.TypeScript.Tests.FakeClientApplicationAttributeImpl, CK.TypeScript.Tests" )
    {
    }
}

[ReaDI]
public sealed class FakeClientApplicationAttributeImpl : EngineAttributeImpl<ICachedType, FakeClientApplicationAttribute>
{
    [ReaDI]
    public void CompleteTargets( AppGenContext app, TypeScriptTargets targets )
    {
        foreach( var t in targets.Targets )
        {
            if( t.ClientSection.TryGetSection( "FakeApp" ) is { } s )
            {
                targets.SetClientApplication( t, s["RequestPath"] ?? "/" + t.Name, s["DevServerPort"] is string p ? int.Parse( p ) : null );
            }
        }
    }
}

// An option of the "TypeScript" client feature: a key of its section.
[PartyClientFeatureOption( "TestTsOption" )]
public sealed class TestTsOption : IPartyComponentOption<TypeScriptClientFeature>
{
}

[TestFixture]
public class ClientConfigurationTests
{
    // The path of the "TypeScript" section of a client of the root party in the host's configuration.
    static string SectionOf( string client ) => $"AppIdentity:Local:PartyClient:{client}:TypeScript";

    // A client with "IntegrationMode": "None" (and a client application when requestPath is not null).
    static JsonObject AddClient( EngineConfiguration engineConfig, string name, string? requestPath = null, int? devServerPort = null, params System.Type[] types )
    {
        var root = TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath();
        var ts = engineConfig.FirstBinPath.EnsureTypeScriptClient( name, types );
        ts["TargetProjectPath"] = root.AppendPart( name ).Path;
        ts["IntegrationMode"] = "None";
        ts["InstallYarn"] = "None";
        ts["AutoInstallJest"] = false;
        if( requestPath != null )
        {
            engineConfig.FirstBinPath.Types.Add( typeof( FakeClientApplicationEngine ) );
            var app = new JsonObject { ["RequestPath"] = requestPath };
            if( devServerPort != null ) app["DevServerPort"] = devServerPort.Value;
            var client = (JsonObject)engineConfig.EnsureAppContextConfiguration()["App"]!["AppIdentity"]!["Local"]!["PartyClient"]![name]!;
            client["FakeApp"] = app;
        }
        return ts;
    }

    [Test]
    public async Task a_client_targets_Clients_Name_by_default_Async()
    {
        var projectPath = TestHelper.CleanupFolder( TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath(), false );
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );
        engineConfig.FirstBinPath.ProjectPath = projectPath;
        // The generated sources must not be written in the test project (they would be compiled by it).
        engineConfig.FirstBinPath.GenerateSourceFiles = false;
        var ts = AddClient( engineConfig, "MiniApp" );
        ts.Remove( "TargetProjectPath" );
        await engineConfig.RunSuccessfullyAsync();

        Directory.Exists( projectPath.Combine( "Clients/MiniApp/ck-gen" ) ).ShouldBeTrue();
    }

    [Test]
    public async Task a_client_whose_keys_are_declared_runs_the_engines_of_the_services_of_its_App_Async()
    {
        // As the App builder declares them: the set of the client has its packages and its written types only (the
        // services of the App are not its own), the engine handlers of the App's services still run in its scope.
        var projectPath = TestHelper.CleanupFolder( TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath(), false );
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );
        engineConfig.FirstBinPath.ProjectPath = projectPath;
        engineConfig.FirstBinPath.GenerateSourceFiles = false;
        AddClient( engineConfig, "MiniApp" ).Remove( "TargetProjectPath" );
        var set = engineConfig.FirstBinPath.FindTypeSet( "MiniApp" ).ShouldNotBeNull();
        set.RootSectionKind = "Client";
        set.DeclaredKeys.Add( "TypeScript", true );
        await engineConfig.RunSuccessfullyAsync();

        Directory.Exists( projectPath.Combine( "Clients/MiniApp/ck-gen" ) ).ShouldBeTrue();
    }

    [Test]
    public async Task the_options_of_TypeScript_are_keys_of_its_section_Async()
    {
        var projectPath = TestHelper.CleanupFolder( TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath(), false );
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );
        engineConfig.FirstBinPath.ProjectPath = projectPath;
        engineConfig.FirstBinPath.GenerateSourceFiles = false;
        engineConfig.FirstBinPath.Types.Add( typeof( TestTsOption ) );
        var ts = AddClient( engineConfig, "App" );
        ts["TestTsOption"] = true;
        await engineConfig.RunSuccessfullyAsync();
    }

    [Test]
    public async Task the_engine_burns_the_ProjectPath_of_the_clients_and_writes_the_client_applications_Async()
    {
        // The host project exists: its "$StObjGen/Clients.props" is written before the code generation.
        var projectPath = TestHelper.CleanupFolder( TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath() );
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration();
        engineConfig.FirstBinPath.ProjectPath = projectPath;
        // The generated sources must not be written in the test project (they would be compiled by it).
        engineConfig.FirstBinPath.GenerateSourceFiles = false;
        AddClient( engineConfig, "App", "/", 4200 ).Remove( "TargetProjectPath" );
        AddClient( engineConfig, "MiniApp", "/mini-app", 4201 ).Remove( "TargetProjectPath" );
        // Not a client application.
        AddClient( engineConfig, "Lib" ).Remove( "TargetProjectPath" );

        var map = (await engineConfig.RunSuccessfullyAsync()).LoadMap();
        var burnt = map.CompiledConfiguration.Values;
        burnt[$"{SectionOf( "MiniApp" )}:ProjectPath"].ShouldBe( "Clients/MiniApp" );
        burnt[$"{SectionOf( "App" )}:ProjectPath"].ShouldBe( "Clients/App" );
        burnt[$"{SectionOf( "Lib" )}:ProjectPath"].ShouldBe( "Clients/Lib" );
        // The client applications that the publication of the host builds: the default one is the last one.
        var props = File.ReadAllText( projectPath.Combine( "$StObjGen/Clients.props" ) );
        props.ShouldContain( "<CKClientApplication Include=\"Clients/MiniApp\" Name=\"MiniApp\" OutputPath=\"dist/MiniApp/browser\"" );
        props.IndexOf( "Name=\"MiniApp\"" ).ShouldBeLessThan( props.IndexOf( "Name=\"App\"" ) );
        props.ShouldNotContain( "Lib" );
    }

    [Test]
    public async Task without_TypeScript_client_nothing_is_burnt_Async()
    {
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration();
        engineConfig.FirstBinPath.Types.Add( typeof( TypeScriptClientFeatureDriver ) );
        var map = (await engineConfig.RunSuccessfullyAsync()).LoadMap();
        map.CompiledConfiguration.Values.ShouldBeEmpty();
    }

    [TypeScriptPackage]
    [PartyClientFact( "Enlistment", "app-identity/enlist" )]
    [Requires<AdminFactPackage>]
    public sealed class EnlistmentFactPackage : TypeScriptPackage { }

    [TypeScriptPackage]
    [PartyClientFact( "Admin" )]
    [PartyClientFact( "Console" )]
    public sealed class AdminFactPackage : TypeScriptPackage { }

    [TypeScriptPackage]
    [PartyClientFact( "Other" )]
    public sealed class OtherFactPackage : TypeScriptPackage { }

    [Test]
    public async Task the_facts_of_a_client_are_the_ones_of_its_selected_packages_Async()
    {
        var projectPath = TestHelper.CleanupFolder( TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath(), false );
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration();
        engineConfig.FirstBinPath.ProjectPath = projectPath;
        engineConfig.FirstBinPath.GenerateSourceFiles = false;
        engineConfig.FirstBinPath.Types.Add( typeof( EnlistmentFactPackage ),
                                             typeof( AdminFactPackage ),
                                             typeof( OtherFactPackage ) );
        // The App lists the Enlistment package: it requires the Admin one.
        AddClient( engineConfig, "App", "/", 4200, typeof( EnlistmentFactPackage ) );
        AddClient( engineConfig, "MiniApp", "/mini-app", 4201, typeof( OtherFactPackage ) );

        var map = (await engineConfig.RunSuccessfullyAsync()).LoadMap();
        var burnt = map.CompiledConfiguration.Values;
        // A fact without value has an empty value.
        burnt.Where( kv => kv.Key.StartsWith( $"{SectionOf( "App" )}:Facts:" ) )
             .Select( kv => $"{kv.Key[(SectionOf( "App" ).Length + 7)..]}={kv.Value}" )
             .ShouldBe( ["Admin=", "Console=", "Enlistment=app-identity/enlist"], ignoreOrder: true );
        burnt[$"{SectionOf( "MiniApp" )}:Facts:Other"].ShouldBe( "" );
        burnt.Keys.Count( k => k.StartsWith( $"{SectionOf( "MiniApp" )}:Facts:" ) ).ShouldBe( 1 );
    }

    static EngineConfiguration CreateConfiguration() => TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );

    [Test]
    public async Task the_Name_must_be_an_identifier_Async()
    {
        var engineConfig = CreateConfiguration();
        AddClient( engineConfig, "Mini-App" );
        await engineConfig.GetFailedAutomaticServicesAsync( "Invalid TypeScript client name 'Mini-App': it must contain only letters and digits and start with a letter." );
    }

    [Test]
    public async Task there_is_at_most_one_default_client_application_Async()
    {
        var engineConfig = CreateConfiguration();
        AddClient( engineConfig, "App", "/", 4200 );
        AddClient( engineConfig, "Other", "/", 4201 );
        await engineConfig.GetFailedAutomaticServicesAsync( "The App 'First' has more than one default client application: 'App', 'Other'." );
    }

    [Test]
    public async Task a_client_application_requires_a_DevServerPort_Async()
    {
        var engineConfig = CreateConfiguration();
        AddClient( engineConfig, "App", "/app" );
        AddClient( engineConfig, "Other" );
        await engineConfig.GetFailedAutomaticServicesAsync( "The TypeScript client 'App' is a client application: it requires a DevServerPort (between 1 and 65535)." );
    }

    [Test]
    public async Task the_DevServerPorts_are_unique_Async()
    {
        var engineConfig = CreateConfiguration();
        AddClient( engineConfig, "App", "/", 4200 );
        AddClient( engineConfig, "Other", "/other", 4200 );
        await engineConfig.GetFailedAutomaticServicesAsync( "The client applications 'App', 'Other' of App 'First' have the same DevServerPort 4200." );
    }
}
