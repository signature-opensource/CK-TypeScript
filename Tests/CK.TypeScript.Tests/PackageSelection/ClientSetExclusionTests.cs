using CK.Core;
using CK.Setup;
using CK.Testing;
using CK.TypeScript.Tests.PackageSelection;
using NUnit.Framework;
using Shouldly;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

namespace CK.TypeScript.Tests.Globbing
{
    public partial interface IGlobbedPoco : IPoco
    {
        int Power { get; set; }
    }

    /// <summary>
    /// A regular class: no TypeScript code generator, never generated.
    /// </summary>
    public sealed class GlobbedHelper { }

    public enum EnumG { G }

    [TypeScriptPackage]
    [RegisterTypeScriptType<EnumG>]
    public sealed class GlobbedPackage : TypeScriptPackage { }
}

namespace CK.TypeScript.Tests.PackageSelection
{
    using Globbing;

    [TestFixture]
    public class ClientSetExclusionTests
    {
        static EngineConfiguration CreateConfiguration( out System.Text.Json.Nodes.JsonObject ts, NormalizedPath targetProjectPath )
        {
            var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );
            engineConfig.FirstBinPath.Types.Add( typeof( PackageA ), typeof( PackageB ), typeof( PackageC ),
                                                 typeof( IGlobbedPoco ), typeof( GlobbedHelper ), typeof( GlobbedPackage ) );
            ts = engineConfig.FirstBinPath.EnsureTypeScriptConfigurationAspect( targetProjectPath );
            ts["IntegrationMode"] = "None";
            return engineConfig;
        }

        static string[] GeneratedFiles( NormalizedPath targetProjectPath, string folder )
        {
            var f = targetProjectPath.Combine( "ck-gen/CK/TypeScript/Tests/" + folder );
            return Directory.Exists( f )
                    ? Directory.GetFiles( f, "*.ts" ).Select( p => Path.GetFileNameWithoutExtension( p ) ).Order().ToArray()
                    : [];
        }

        [Test]
        public async Task the_type_set_of_the_client_excludes_the_packages_Async()
        {
            var targetProjectPath = TestHelper.CleanupFolder( TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath(), false );
            var engineConfig = CreateConfiguration( out _, targetProjectPath );
            engineConfig.FirstBinPath.FindTypeSet( TSTestHelperExtensions.DefaultClientName )!.ExcludedTypes.Add( typeof( PackageC ) );
            await engineConfig.RunSuccessfullyAsync();

            GeneratedFiles( targetProjectPath, "PackageSelection" ).ShouldBe( ["EnumA", "EnumB"] );
            // A Poco that no package registers (and no frontier brings) is not generated.
            GeneratedFiles( targetProjectPath, "Globbing" ).ShouldBe( ["EnumG"] );
        }
    }
}
