using CK.Core;
using CK.Setup;
using CK.Testing;
using Shouldly;
using NUnit.Framework;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

namespace CK.TypeScript.Tests;


[TestFixture]
public partial class PocoTypeScriptTests
{
    [ExternalName( "NotGeneratedByDefault" )]
    public partial interface INotGeneratedByDefault : IPoco
    {
        int Power { get; set; }
    }

    /// <summary>
    /// IPoco are not automatically exported.
    /// Using the [TypeScript] attribute declares the type.
    /// </summary>
    [TypeScriptType]
    public partial interface IGeneratedByDefault : IPoco
    {
        INotGeneratedByDefault Some { get; set; }
    }

    [Test]
    public async Task no_TypeScript_attribute_provide_no_generation_Async()
    {
        // NotGeneratedByDefault is not generated.
        var targetProjectPath = TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath();

        // We don't need any C# backend here.
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );
        engineConfig.FirstBinPath.EnsureTypeScriptConfigurationAspect( targetProjectPath );
        engineConfig.FirstBinPath.Types.Add( typeof( INotGeneratedByDefault ) );
        await engineConfig.RunSuccessfullyAsync();

        File.Exists( targetProjectPath.Combine( "ck-gen/src/CK.TypeScript/Tests/NotGeneratedByDefault.ts" ) ).ShouldBeFalse();
    }

    [Test]
    public async Task no_TypeScript_attribute_is_generated_when_referenced_Async()
    {
        // NotGeneratedByDefault is generated because it is referenced by IGeneratedByDefault.
        var targetProjectPath = TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath();

        // We don't need any C# backend here.
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );
        engineConfig.FirstBinPath.EnsureTypeScriptConfigurationAspect( targetProjectPath );
        engineConfig.FirstBinPath.Types.Add( typeof( IGeneratedByDefault ), typeof( INotGeneratedByDefault ) );
        await engineConfig.RunSuccessfullyAsync();

        File.Exists( targetProjectPath.Combine( "ck-gen/CK/TypeScript/Tests/NotGeneratedByDefault.ts" ) ).ShouldBeTrue();
    }

    [Test]
    public async Task no_TypeScript_attribute_is_generated_when_Type_appears_in_Aspect_Async()
    {
        // NotGeneratedByDefault is generated because it is configured.
        var targetProjectPath = TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath();
        // We don't need any C# backend here.
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );
        engineConfig.FirstBinPath.EnsureTypeScriptConfigurationAspect( targetProjectPath, typeof( INotGeneratedByDefault ) );
        engineConfig.FirstBinPath.Types.Add( typeof( INotGeneratedByDefault ) );
        await engineConfig.RunSuccessfullyAsync();

        File.ReadAllText( targetProjectPath.Combine( "ck-gen/CK/TypeScript/Tests/NotGeneratedByDefault.ts" ) )
            .ShouldContain( "export class NotGeneratedByDefault" );
    }

    [ExternalName( "ReservedNames" )]
    public partial interface IReservedNames : IPoco
    {
        IDictionary<string, string> Arguments { get; }

        string Default { get; set; }

        int Power { get; set; }
    }

    [Test]
    public async Task a_field_named_after_a_reserved_word_is_a_valid_constructor_parameter_Async()
    {
        var targetProjectPath = TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath();
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );
        engineConfig.FirstBinPath.EnsureTypeScriptConfigurationAspect( targetProjectPath, typeof( IReservedNames ) );
        engineConfig.FirstBinPath.Types.Add( typeof( IReservedNames ) );
        await engineConfig.RunSuccessfullyAsync();

        var ts = File.ReadAllText( targetProjectPath.Combine( "ck-gen/CK/TypeScript/Tests/ReservedNames.ts" ) );
        // The fields keep their names.
        ts.ShouldContain( "public readonly arguments: Map<string,string>;" );
        ts.ShouldContain( "public default: string;" );
        // "arguments" and "default" can't be parameter names (a class is in strict mode): their parameters are suffixed.
        ts.ShouldContain( "arguments_?: Map<string,string>" );
        ts.ShouldContain( "this.arguments = arguments_ ?? " );
        ts.ShouldContain( "default_?: string" );
        ts.ShouldContain( "this.default = default_ ?? " );
        ts.ShouldContain( "power?: number" );
        ts.ShouldContain( "this.power = power ?? " );
    }

    public partial interface IRecursive : IPoco
    {
        IList<IRecursive> Children { get; }
    }

    [Test]
    public async Task recursive_type_dont_import_themselves_Async()
    {
        var targetProjectPath = TestHelper.GetTypeScriptInlineTargetProjectPath();
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration();
        engineConfig.FirstBinPath.EnsureTypeScriptConfigurationAspect( targetProjectPath, typeof( IRecursive ) );
        engineConfig.FirstBinPath.Types.Add( typeof( IRecursive ) );
        await engineConfig.RunSuccessfullyAsync();
    }
}
