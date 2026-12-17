using CK.Setup;
using CK.Testing;
using NUnit.Framework;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

namespace CK.TypeScript.Tests;


[TestFixture]
public class TypeScriptPackageTests
{
    [TypeScriptPackage]
    [SpecializedPackage]
    public class SomeBuggyPackage : TypeScriptPackage
    {
    }

    [Test]
    public async Task single_TypeScriptPackage_attribute_is_allowed_Async()
    {
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );
        engineConfig.FirstBinPath.Types.Add( typeof( SomeBuggyPackage ) );
        engineConfig.FirstBinPath.EnsureTypeScriptConfigurationAspect( TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath() );

        await engineConfig.GetFailedAutomaticServicesAsync( """
                    TypeScript package 'CK.TypeScript.Tests.TypeScriptPackageTests.SomeBuggyPackage' is decorated with more than one [TypeScriptPackage] or specialized attribute:
                    [TypeScriptPackageAttribute], [SpecializedPackageAttribute]
                    """ );
    }

    [WithoutReaDIPackage]
    public class PackageWithoutReaDI : TypeScriptPackage
    {
    }

    [Test]
    public async Task a_package_implementation_must_carry_ReaDI_Async()
    {
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );
        engineConfig.FirstBinPath.Types.Add( typeof( PackageWithoutReaDI ) );
        engineConfig.FirstBinPath.EnsureTypeScriptConfigurationAspect( TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath() );

        await engineConfig.GetFailedAutomaticServicesAsync( "The TypeScript package implementation 'CK.TypeScript.Tests.WithoutReaDIPackageAttributeImpl' must carry [ReaDI] (it is not inherited): its package would never be registered." );
    }

    [TypeScriptPackage]
    [WithoutReaDIExtension]
    public class ExtensionWithoutReaDI : TypeScriptPackage
    {
    }

    [Test]
    public async Task a_package_extension_implementation_must_carry_ReaDI_Async()
    {
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );
        engineConfig.FirstBinPath.Types.Add( typeof( ExtensionWithoutReaDI ) );
        engineConfig.FirstBinPath.EnsureTypeScriptConfigurationAspect( TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath() );

        await engineConfig.GetFailedAutomaticServicesAsync( "The TypeScript package extension 'CK.TypeScript.Tests.WithoutReaDIExtensionAttributeImpl' must carry [ReaDI] (it is not inherited): it would never be called." );
    }

}
