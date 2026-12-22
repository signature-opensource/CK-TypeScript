using CK.Core;
using CK.Setup;
using CK.TypeScript;
using CK.Testing;
using NUnit.Framework;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

namespace CK.TS.JsonGraphSerializer.Tests;

[TestFixture]
public partial class MultipleTypeScriptTests
{
    public partial interface ISamplePoco : IPoco
    {
        string Data { get; set; }
        float Value { get; set; }
    }

    // The clients generate the ISamplePoco: a package registers it.
    [TypeScriptPackage]
    [RegisterTypeScriptType<ISamplePoco>]
    public sealed class SamplePocoPackage : TypeScriptPackage
    {
    }

    [TypeScriptPackage]
    [TypeScriptImportLibrary( "axios", ">=0.0.0-0", DependencyKind.Dependency )]
    public sealed class BringAxiosPackageAsDependency : TypeScriptPackage
    {
    }

    [TypeScriptPackage]
    [TypeScriptImportLibrary( "rxjs", ">=0.0.0-0", DependencyKind.PeerDependency )]
    public sealed class BringRxJSPackageAsPeerDependency : TypeScriptPackage
    {
    }

    [Test]
    public async Task Multiple_TypeScript_Async()
    {
        // We don't need any C# backend here.
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );

        engineConfig.BasePath = TestHelper.TestProjectFolder;
        var binPath = engineConfig.FirstBinPath;
        binPath.Assemblies.Add( "CK.TS.JsonGraphSerializer" );
        binPath.Types.Add( typeof( ISamplePoco ), typeof( SamplePocoPackage ), typeof( BringAxiosPackageAsDependency ), typeof( BringRxJSPackageAsPeerDependency ) );
        // Two clients, with the default IntegrationMode (Inline).
        binPath.EnsureTypeScriptClient( "C1" )["TargetProjectPath"] = "Clients/C1";
        binPath.EnsureTypeScriptClient( "C2" )["TargetProjectPath"] = "Clients/C2";

        await engineConfig.RunSuccessfullyAsync();

        // Runs the Jest tests.
        var t1 = TestHelper.TestProjectFolder.Combine( "Clients/C1" );
        await using var r1 = TestHelper.CreateTypeScriptRunner( t1 );
        r1.Run();

        var t2 = TestHelper.TestProjectFolder.Combine( "Clients/C2" );
        await using var r2 = TestHelper.CreateTypeScriptRunner( t2 );
        r2.Run();
    }
}
