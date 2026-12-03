using CK.AppIdentity;
using CK.Core;
using CK.Setup;
using NUnit.Framework;
using Shouldly;
using System.Linq;
using static CK.Testing.MonitorTestHelper;

namespace CK.TypeScript.Tests;

[TestFixture]
public class TypeScriptAppBuilderContributorTests
{
    public sealed class Configured { }

    static (AppBuilderContext Context, PartyClientAppBuilderContributor Clients, bool Success) Contribute( string appJson )
    {
        var engine = new EngineConfiguration();
        var section = ImmutableConfigurationSection.CreateFromJson( "ckonf:Apps", "Front", appJson );
        var app = new AppConfiguration( "Front", TestHelper.TestProjectFolder, TestHelper.TestProjectFolder, section, engine.FirstBinPath );
        app.ConfigurableTypes = [typeof( TypeScriptClientFeature )];
        var context = new AppBuilderContext( engine, [app] );
        var appIdentity = new AppIdentityAppBuilderContributor();
        var clients = new PartyClientAppBuilderContributor( appIdentity );
        var success = appIdentity.Contribute( TestHelper.Monitor, context );
        success &= clients.Contribute( TestHelper.Monitor, context );
        success &= new TypeScriptAppBuilderContributor( clients ).Contribute( TestHelper.Monitor, context );
        return (context, clients, success);
    }

    [Test]
    public void the_TypeScript_clients_configure_the_aspect()
    {
        var (context, clients, success) = Contribute( """
            {
              "AppIdentity": {
                "FullName": "Sample/$Front",
                "Local": {
                  "PartyClient": {
                    "App": { "TypeScript": true },
                    "MiniApp": {
                      "Types": [ "CK.TypeScript.Tests.TypeScriptAppBuilderContributorTests, CK.TypeScript.Tests" ],
                      "TypeScript": {
                        "ActiveCultures": [ "en", "fr" ],
                        "Types": [ { "Name": "CK.TypeScript.Tests.TypeScriptAppBuilderContributorTests+Configured, CK.TypeScript.Tests", "TypeName": "Renamed" } ]
                      },
                      "Hosting": { "UseDist": true, "StaticFiles": { "AssetsMaxAge": "01:00:00" } }
                    },
                    "Tool": { "Native": { "Store": "Play" } }
                  }
                }
              }
            }
            """ );
        success.ShouldBeTrue();
        context.EngineConfiguration.FindAspect<TypeScriptAspectConfiguration>().ShouldNotBeNull();
        var head = context.EngineConfiguration.FirstBinPath.FindAspect<TypeScriptBinPathAspectConfiguration>().ShouldNotBeNull();
        var all = head.AllConfigurations.Cast<TypeScriptBinPathAspectConfiguration>().ToDictionary( c => c.Name! );
        all.Keys.ShouldBe( ["App", "MiniApp"], ignoreOrder: true );
        // Not a client application until its framework says so (its web build: "NgApp").
        all["App"].Kind.ShouldBe( ClientKind.None );
        // Where the engine burns what it computes for the client.
        all["MiniApp"].ConfigurationPath.ShouldBe( "AppIdentity:Local:PartyClient:MiniApp:TypeScript" );
        all["MiniApp"].ActiveCultures.Select( c => c.Name ).ShouldBe( ["en", "fr"], ignoreOrder: true );
        // The type set of the client is read by the TypeScript engine from the computed set: the TypeScript settings of
        // its types are the "Types" of the model.
        all["MiniApp"].Types.Keys.ShouldBe( [typeof( Configured )] );
        all["MiniApp"].Types[typeof( Configured )].ShouldNotBeNull().TypeName.ShouldBe( "Renamed" );

        // The TypeScript clients are handled, not the "Native" one.
        clients.Clients.Where( c => c.IsHandled ).Select( c => c.Name ).ShouldBe( ["App", "MiniApp"], ignoreOrder: true );
        // The Compile values of the model are burnt (the AppIdentity contributor declares them), with the type set as
        // compile keys; not the run time keys of "Hosting".
        var app = context.Apps[0];
        app.CompileValues.ShouldBe( ["AppIdentity:Local:PartyClient:MiniApp:TypeScript:ActiveCultures",
                                     "AppIdentity:Local:PartyClient:MiniApp:TypeScript:Types"], ignoreOrder: true );
        app.CompileKeys.ShouldBe( ["AppIdentity:Local:PartyClient:MiniApp:Types",
                                   "AppIdentity:Local:PartyClient:MiniApp:TypeScript:ActiveCultures",
                                   "AppIdentity:Local:PartyClient:MiniApp:TypeScript:Types"], ignoreOrder: true );
        // The features stay declared in the projection.
        app.DeclarationKeys.ShouldBe( ["AppIdentity:Local:PartyClient:App:TypeScript", "AppIdentity:Local:PartyClient:MiniApp:TypeScript"], ignoreOrder: true );
    }

    [TestCase( """{ "TypeScript": { "Kind": "App" } }""", "Unknown key 'ckonf:Apps:Front:AppIdentity:Local:PartyClient:App:TypeScript:Kind'" )]
    [TestCase( """{ "TypeScript": "yes" }""", "a feature is declared by true or by its section" )]
    [TestCase( """{ "TypeScript": { "Facts": { "Admin": "" } } }""", "can't be configured: the engine computes it." )]
    [TestCase( """{ "TypeScript": { "ProjectPath": "Clients/App" } }""", "can't be configured: the engine computes it." )]
    public void invalid_clients_are_build_errors( string client, string expected )
    {
        using( TestHelper.Monitor.CollectTexts( out var texts ) )
        {
            var (_, _, success) = Contribute( $$"""{ "AppIdentity": { "FullName": "Sample/$Front", "Local": { "PartyClient": { "App": {{client}} } } } }""" );
            success.ShouldBeFalse();
            texts.ShouldContain( t => t.Contains( expected ), $"Expected: {expected}" );
        }
    }

    [Test]
    public void without_TypeScript_client_there_is_no_aspect()
    {
        var (context, _, success) = Contribute( """{ "AppIdentity": { "FullName": "Sample/$Front" } }""" );
        success.ShouldBeTrue();
        context.EngineConfiguration.FindAspect<TypeScriptAspectConfiguration>().ShouldBeNull();
    }
}
