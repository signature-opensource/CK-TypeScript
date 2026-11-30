using CK.AppIdentity;
using CK.Core;
using CK.Setup;
using CK.Testing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shouldly;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

namespace CK.TypeScript.Tests;

[TestFixture]
public class ClientConfigurationTests
{
    [Test]
    public void the_Name_drives_the_TypeFilterName_and_the_RequestPath()
    {
        var c = new TypeScriptBinPathAspectConfiguration();
        c.TypeFilterName.ShouldBe( "TypeScript" );
        c.RequestPath.ShouldBeNull();

        c.Name = "MiniApp";
        c.TypeFilterName.ShouldBe( "TypeScriptMiniApp" );
        // Kind is None: not served.
        c.RequestPath.ShouldBeNull();
        c.Kind = ClientKind.App;
        c.RequestPath.ShouldBe( "/mini-app" );
        c.Kind = ClientKind.DefaultApp;
        c.RequestPath.ShouldBe( "/" );
        // An explicit RequestPath sets the Kind.
        c.RequestPath = "/admin";
        c.Kind.ShouldBe( ClientKind.App );
        c.RequestPath.ShouldBe( "/admin" );
        c.RequestPath = "/";
        c.Kind.ShouldBe( ClientKind.DefaultApp );

        // An explicit TypeFilterName wins.
        c.TypeFilterName = "TypeScriptOther";
        c.TypeFilterName.ShouldBe( "TypeScriptOther" );
    }

    [Test]
    public async Task a_named_configuration_targets_Clients_Name_Async()
    {
        var projectPath = TestHelper.CleanupFolder( TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath(), false );
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );
        engineConfig.FirstBinPath.ProjectPath = projectPath;
        // The generated sources must not be written in the test project (they would be compiled by it).
        engineConfig.FirstBinPath.GenerateSourceFiles = false;
        engineConfig.EnsureAspect<TypeScriptAspectConfiguration>();
        var ts = engineConfig.FirstBinPath.EnsureAspect<TypeScriptBinPathAspectConfiguration>();
        ts.Name = "MiniApp";
        ts.Kind = ClientKind.App;
        ts.DevServerPort = 4201;
        ts.IntegrationMode = CKGenIntegrationMode.None;
        await engineConfig.RunSuccessfullyAsync();

        ts.TargetProjectPath.ShouldBe( projectPath.Combine( "Clients/MiniApp" ) );
        Directory.Exists( projectPath.Combine( "Clients/MiniApp/ck-gen" ) ).ShouldBeTrue();
    }

    // The path of the "TypeScript" section of a client of the root party in the host's configuration.
    static string SectionOf( string client ) => $"CK-AppIdentity:Local:PartyClient:{client}:TypeScript";

    [Test]
    public async Task the_engine_burns_the_ProjectPath_of_the_clients_and_writes_the_client_applications_Async()
    {
        var projectPath = TestHelper.CleanupFolder( TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath(), false );
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration();
        engineConfig.FirstBinPath.ProjectPath = projectPath;
        // The generated sources must not be written in the test project (they would be compiled by it).
        engineConfig.FirstBinPath.GenerateSourceFiles = false;
        // The engine of the TypeScript clients is the one of the driver of the "TypeScript" client feature.
        engineConfig.FirstBinPath.Types.Add( typeof( TypeScriptClientFeatureDriver ) );
        engineConfig.EnsureAspect<TypeScriptAspectConfiguration>();
        var app = engineConfig.FirstBinPath.EnsureAspect<TypeScriptBinPathAspectConfiguration>();
        app.Name = "App";
        app.Kind = ClientKind.DefaultApp;
        app.DevServerPort = 4200;
        app.IntegrationMode = CKGenIntegrationMode.None;
        app.ConfigurationPath = SectionOf( "App" );
        app.AddOtherConfiguration( new TypeScriptBinPathAspectConfiguration { Name = "MiniApp", Kind = ClientKind.App, DevServerPort = 4201, IntegrationMode = CKGenIntegrationMode.None, ConfigurationPath = SectionOf( "MiniApp" ) } );
        // Not a client application, not the client of a party.
        app.AddOtherConfiguration( new TypeScriptBinPathAspectConfiguration { Name = "Lib", IntegrationMode = CKGenIntegrationMode.None } );

        var map = (await engineConfig.RunSuccessfullyAsync()).LoadMap();
        var burnt = map.CompiledConfiguration.Values;
        burnt[$"{SectionOf( "MiniApp" )}:ProjectPath"].ShouldBe( "Clients/MiniApp" );
        burnt[$"{SectionOf( "App" )}:ProjectPath"].ShouldBe( "Clients/App" );
        burnt.Keys.ShouldNotContain( k => k.Contains( "Lib" ) );
        // The client applications that the publication of the host builds: the default one is the last one.
        var props = File.ReadAllText( projectPath.Combine( "$StObjGen/Clients.props" ) );
        props.ShouldContain( "<CKClientApplication Include=\"Clients/MiniApp\" Name=\"MiniApp\" OutputPath=\"dist/MiniApp/browser\"" );
        props.IndexOf( "Name=\"MiniApp\"" ).ShouldBeLessThan( props.IndexOf( "Name=\"App\"" ) );
        props.ShouldNotContain( "Lib" );
    }

    [Test]
    public async Task without_TypeScript_aspect_nothing_is_burnt_Async()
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
        engineConfig.FirstBinPath.Types.Add( typeof( TypeScriptClientFeatureDriver ),
                                             typeof( EnlistmentFactPackage ),
                                             typeof( AdminFactPackage ),
                                             typeof( OtherFactPackage ) );
        engineConfig.EnsureAspect<TypeScriptAspectConfiguration>();
        var app = engineConfig.FirstBinPath.EnsureAspect<TypeScriptBinPathAspectConfiguration>();
        app.Name = "App";
        app.Kind = ClientKind.DefaultApp;
        app.DevServerPort = 4200;
        app.IntegrationMode = CKGenIntegrationMode.None;
        app.ConfigurationPath = SectionOf( "App" );
        // The App lists the Enlistment package: it requires the Admin one.
        app.Types.Add( typeof( EnlistmentFactPackage ), null );
        var mini = new TypeScriptBinPathAspectConfiguration { Name = "MiniApp", Kind = ClientKind.App, DevServerPort = 4201, IntegrationMode = CKGenIntegrationMode.None, ConfigurationPath = SectionOf( "MiniApp" ) };
        mini.Types.Add( typeof( OtherFactPackage ), null );
        app.AddOtherConfiguration( mini );

        var map = (await engineConfig.RunSuccessfullyAsync()).LoadMap();
        var burnt = map.CompiledConfiguration.Values;
        // A fact without value has an empty value.
        burnt.Where( kv => kv.Key.StartsWith( $"{SectionOf( "App" )}:Facts:" ) )
             .Select( kv => $"{kv.Key[(SectionOf( "App" ).Length + 7)..]}={kv.Value}" )
             .ShouldBe( ["Admin=", "Console=", "Enlistment=app-identity/enlist"], ignoreOrder: true );
        burnt[$"{SectionOf( "MiniApp" )}:Facts:Other"].ShouldBe( "" );
        burnt.Keys.Count( k => k.StartsWith( $"{SectionOf( "MiniApp" )}:Facts:" ) ).ShouldBe( 1 );
    }

    static EngineConfiguration CreateTwoConfigurations(TypeScriptBinPathAspectConfiguration c1, TypeScriptBinPathAspectConfiguration c2 )
    {
        var root = TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath();
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );
        engineConfig.EnsureAspect<TypeScriptAspectConfiguration>();
        c1.TargetProjectPath = root.AppendPart( "c1" );
        c1.IntegrationMode = CKGenIntegrationMode.None;
        c2.TargetProjectPath = root.AppendPart( "c2" );
        c2.IntegrationMode = CKGenIntegrationMode.None;
        engineConfig.FirstBinPath.AddAspect( c1 );
        c1.AddOtherConfiguration( c2 );
        return engineConfig;
    }

    [Test]
    public async Task a_client_application_requires_a_Name_Async()
    {
        var engineConfig = CreateTwoConfigurations( new TypeScriptBinPathAspectConfiguration { Kind = ClientKind.App },
                                                    new TypeScriptBinPathAspectConfiguration { Name = "Other" } );
        await engineConfig.GetFailedAutomaticServicesAsync( "is a client application (Kind=\"App\"): it requires a Name." );
    }

    [Test]
    public async Task the_Name_must_be_an_identifier_Async()
    {
        var engineConfig = CreateTwoConfigurations( new TypeScriptBinPathAspectConfiguration { Name = "Mini-App" },
                                                    new TypeScriptBinPathAspectConfiguration { Name = "Other" } );
        await engineConfig.GetFailedAutomaticServicesAsync( "Invalid TypeScript configuration Name 'Mini-App': it must contain only letters and digits and start with a letter." );
    }

    [Test]
    public async Task there_is_at_most_one_default_client_application_Async()
    {
        var engineConfig = CreateTwoConfigurations( new TypeScriptBinPathAspectConfiguration { Name = "App", Kind = ClientKind.DefaultApp, DevServerPort = 4200 },
                                                    new TypeScriptBinPathAspectConfiguration { Name = "Other", Kind = ClientKind.DefaultApp, DevServerPort = 4201 } );
        await engineConfig.GetFailedAutomaticServicesAsync( "BinPath 'First' has more than one default client application: 'App', 'Other'." );
    }

    [Test]
    public async Task a_client_application_requires_a_DevServerPort_Async()
    {
        var engineConfig = CreateTwoConfigurations( new TypeScriptBinPathAspectConfiguration { Name = "App", Kind = ClientKind.App },
                                                    new TypeScriptBinPathAspectConfiguration { Name = "Other" } );
        await engineConfig.GetFailedAutomaticServicesAsync( "TypeScript configuration 'App' is a client application: it requires a DevServerPort (between 1 and 65535)." );
    }

    [Test]
    public async Task the_DevServerPorts_are_unique_Async()
    {
        var engineConfig = CreateTwoConfigurations( new TypeScriptBinPathAspectConfiguration { Name = "App", Kind = ClientKind.DefaultApp, DevServerPort = 4200 },
                                                    new TypeScriptBinPathAspectConfiguration { Name = "Other", Kind = ClientKind.App, DevServerPort = 4200 } );
        await engineConfig.GetFailedAutomaticServicesAsync( "Client applications 'App', 'Other' of BinPath 'First' have the same DevServerPort 4200." );
    }

    [Test]
    public async Task the_names_are_unique_Async()
    {
        var engineConfig = CreateTwoConfigurations( new TypeScriptBinPathAspectConfiguration { Name = "App" },
                                                    new TypeScriptBinPathAspectConfiguration { Name = "APP", TypeFilterName = "TypeScriptOther" } );
        await engineConfig.GetFailedAutomaticServicesAsync( "TypeScript configuration Name \"App\" appears more than once in BinPath 'First'." );
    }
}
