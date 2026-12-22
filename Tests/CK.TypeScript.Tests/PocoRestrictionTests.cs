using CK.Core;
using CK.Setup;
using CK.Testing;
using CK.TypeCache;
using NUnit.Framework;
using Shouldly;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

namespace CK.TypeScript.Tests;

// The engine handler that restricts the Poco types of the TypeScript targets to the RestrictedInSet Poco (as the
// Cris frontier of a client does).
[RestrictPocoTypesEngine( "CK.TypeScript.Tests.RestrictPocoTypesImpl, CK.TypeScript.Tests" )]
public static class RestrictPocoTypes { }

[AttributeUsage( AttributeTargets.Class, AllowMultiple = false, Inherited = false )]
public sealed class RestrictPocoTypesEngineAttribute : EngineAttribute
{
    public RestrictPocoTypesEngineAttribute( string actualAttributeTypeAssemblyQualifiedName )
        : base( actualAttributeTypeAssemblyQualifiedName )
    {
    }
}

[ReaDI]
public sealed class RestrictPocoTypesImpl : EngineAttributeImpl<ICachedType, RestrictPocoTypesEngineAttribute>
{
    [ReaDI]
    public void Restrict( IActivityMonitor monitor, TypeScriptGenContext target, TypeScriptInitializer initializer )
    {
        var inSet = initializer.PocoTypeSystem.FindByType( typeof( PocoRestrictionTests.IRestrictedInSet ) )!;
        initializer.RestrictPocoTypes( initializer.PocoTypeSystem.SetManager.EmptyExchangeable.Include( [inSet] ),
                                       "the test set",
                                       p => $"Add '{p.CSharpName}' to the test set." );
    }
}

[TestFixture]
public partial class PocoRestrictionTests
{
    [ExternalName( "RestrictedInSet" )]
    public partial interface IRestrictedInSet : IPoco
    {
        int Power { get; set; }
    }

    [ExternalName( "RestrictedOut" )]
    public partial interface IRestrictedOut : IPoco
    {
        int Power { get; set; }
    }

    [ExternalName( "RestrictedOutWithAttribute" )]
    [TypeScriptType( Folder = "Elsewhere" )]
    public partial interface IRestrictedOutWithAttribute : IPoco
    {
        int Power { get; set; }
    }

    [ExternalName( "RestrictedInSetWithAttribute" )]
    [TypeScriptType( Folder = "Elsewhere" )]
    public partial interface IRestrictedInSetWithAttribute : IPoco
    {
        int Power { get; set; }
    }

    [Test]
    public async Task the_Poco_types_are_exactly_the_restriction_Async()
    {
        var targetProjectPath = TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath();
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );
        engineConfig.FirstBinPath.EnsureTypeScriptConfigurationAspect( targetProjectPath );
        engineConfig.FirstBinPath.Types.Add( typeof( RestrictPocoTypes ),
                                             typeof( IRestrictedInSet ),
                                             typeof( IRestrictedOut ),
                                             typeof( IRestrictedOutWithAttribute ) );
        await engineConfig.RunSuccessfullyAsync();

        // The Poco of the set is generated without being registered; a [TypeScriptType] doesn't bring a Poco in.
        File.Exists( targetProjectPath.Combine( "ck-gen/CK/TypeScript/Tests/RestrictedInSet.ts" ) ).ShouldBeTrue();
        File.Exists( targetProjectPath.Combine( "ck-gen/Elsewhere/RestrictedOutWithAttribute.ts" ) ).ShouldBeFalse();
        File.Exists( targetProjectPath.Combine( "ck-gen/CK/TypeScript/Tests/RestrictedOut.ts" ) ).ShouldBeFalse();
    }

    [Test]
    public async Task a_TypeScriptType_configures_a_Poco_of_the_restriction_Async()
    {
        var targetProjectPath = TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath();
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );
        engineConfig.FirstBinPath.EnsureTypeScriptConfigurationAspect( targetProjectPath );
        engineConfig.FirstBinPath.Types.Add( typeof( RestrictPocoTypesWithAttribute ), typeof( IRestrictedInSetWithAttribute ) );
        await engineConfig.RunSuccessfullyAsync();

        File.Exists( targetProjectPath.Combine( "ck-gen/Elsewhere/RestrictedInSetWithAttribute.ts" ) ).ShouldBeTrue();
    }

    [TypeScriptPackage]
    [RegisterTypeScriptType<IRestrictedOut>]
    public sealed class RegistersRestrictedOutPackage : TypeScriptPackage { }

    [Test]
    public async Task a_registered_Poco_type_must_be_in_the_restriction_Async()
    {
        var targetProjectPath = TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath();
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );
        engineConfig.FirstBinPath.EnsureTypeScriptConfigurationAspect( targetProjectPath );
        engineConfig.FirstBinPath.Types.Add( typeof( RestrictPocoTypes ), typeof( IRestrictedInSet ), typeof( IRestrictedOut ), typeof( RegistersRestrictedOutPackage ) );
        await engineConfig.GetFailedAutomaticServicesAsync( "The Poco type 'CK.TypeScript.Tests.PocoRestrictionTests.IRestrictedOut' is registered by the TypeScript package 'CK.TypeScript.Tests.PocoRestrictionTests+RegistersRestrictedOutPackage' but it is not in the test set. Add 'CK.TypeScript.Tests.PocoRestrictionTests.IRestrictedOut' to the test set." );
    }
}

// The same restriction to the IRestrictedInSetWithAttribute Poco.
[RestrictPocoTypesEngine( "CK.TypeScript.Tests.RestrictPocoTypesWithAttributeImpl, CK.TypeScript.Tests" )]
public static class RestrictPocoTypesWithAttribute { }

[ReaDI]
public sealed class RestrictPocoTypesWithAttributeImpl : EngineAttributeImpl<ICachedType, RestrictPocoTypesEngineAttribute>
{
    [ReaDI]
    public void Restrict( IActivityMonitor monitor, TypeScriptGenContext target, TypeScriptInitializer initializer )
    {
        var inSet = initializer.PocoTypeSystem.FindByType( typeof( PocoRestrictionTests.IRestrictedInSetWithAttribute ) )!;
        initializer.RestrictPocoTypes( initializer.PocoTypeSystem.SetManager.EmptyExchangeable.Include( [inSet] ), "the test set" );
    }
}
