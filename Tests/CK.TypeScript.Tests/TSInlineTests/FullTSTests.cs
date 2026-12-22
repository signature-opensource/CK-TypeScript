using CK.Core;
using CK.CrisLike;
using CK.TypeScript.Tests.CrisLike;
using CK.Testing;
using Microsoft.CodeAnalysis;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Numerics;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

namespace CK.TypeScript.Tests.TSTests;

[TestFixture]
public partial class FullTSTests
{
    public partial interface IWithDefaults : IPoco
    {
        /// <summary>
        /// Gets or sets a nullable int.
        /// </summary>
        int? NullableInt { get; set; }

        /// <summary>
        /// Gets or sets a non nullable int.
        /// </summary>
        int IntNoDefault { get; set; }

        /// <summary>
        /// Gets or sets a non nullable int with default.
        /// </summary>
        [DefaultValue( 3712 )]
        int IntWithDefault { get; set; }

        /// <summary>
        /// Gets or sets a nullable int with default.
        /// </summary>
        [DefaultValue( 42 )]
        int? NullableIntWithDefault { get; set; }
    }

    /// <summary>
    /// Demonstrates the read only properties support.
    /// </summary>
    public partial interface IWithReadOnly : IPoco
    {
        /// <summary>
        /// Gets or sets the required target path.
        /// </summary>
        [DefaultValue( "The/Default/Path" )]
        string TargetPath { get; set; }

        /// <summary>
        /// Gets or sets the power.
        /// </summary>
        int? Power { get; set; }

        /// <summary>
        /// Gets the mutable list of string values.
        /// </summary>
        IList<string> List { get; }

        /// <summary>
        /// Gets the mutable map from name to numeric values.
        /// </summary>
        IDictionary<string, double?> Map { get; }

        /// <summary>
        /// Gets the mutable set of unique string.
        /// </summary>
        ISet<string> Set { get; }

        /// <summary>
        /// Gets the poco with defaults.
        /// </summary>
        IWithDefaults Poco { get; }
    }

    public record struct RecordData( DateTime Time, List<string> Names );

    public partial interface IWithTyped : IPoco
    {
        IList<RecordData> TypedList { get; }
        IDictionary<string, IWithDefaults> TypedDic1 { get; }
        IDictionary<Guid, IWithReadOnly?> TypedDic2 { get; }
    }

    [TypeScriptPackage]
    [RegisterTypeScriptType<IWithReadOnly>]
    [RegisterTypeScriptType<IWithDefaults>]
    [RegisterTypeScriptType<IWithTyped>]
    public sealed class GlobalEnvPackage : TypeScriptPackage { }

    [Test]
    public async Task TypeScriptRunner_with_global_CKTypeScriptEnv_Async()
    {
        var targetProjectPath = TestHelper.GetTypeScriptInlineTargetProjectPath();
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        var types = new[]
        {
            typeof( GlobalEnvPackage ),
            typeof( IWithReadOnly ),
            typeof( IWithDefaults ),
            typeof( IWithTyped )
        };
        configuration.FirstBinPath.Types.Add( types );
        configuration.FirstBinPath.EnsureTypeScriptConfigurationAspect( targetProjectPath );
        await configuration.RunSuccessfullyAsync();

        await using var runner = TestHelper.CreateTypeScriptRunner( targetProjectPath,
                                                                    serverAddress: null,
                                                                    new Dictionary<string, string>()
                                                                    {
                                                                        { "SET_BY_THE_UNIT_TEST", "YES!" }
                                                                    } );
        await TestHelper.SuspendAsync( resume => resume );
        runner.Run();
    }

    public partial interface IWithDecimalCommand : ICommand
    {
        decimal Value { get; set; }
    }

    public partial interface IWithULongCommand : ICommand
    {
        ulong Value { get; set; }
    }

    public partial interface IWithBigIntegerCommand : ICommand
    {
        BigInteger Value { get; set; }
    }

    public partial interface ITestSerializationCommand : ICommand
    {
        string String { get; set; }
        int Int32 { get; set; }
        float Single { get; set; }
        double Double { get; set; }
        long Long { get; set; }
        ulong ULong { get; set; }
        BigInteger BigInteger { get; set; }
        // byte (from CK.Core).
        GrantLevel GrantLevel { get; }
        // From Microsoft.CodeAnalysis.
        TypeKind TypeKind { get; }
        Guid Guid { get; set; }
        DateTime DateTime { get; set; }
        TimeSpan TimeSpan { get; set; }
        // SimpleUserMessage has no default value: we must use the nullable.
        SimpleUserMessage? SimpleUserMessage { get; set; }
        Decimal Decimal { get; set; }
    }

    [TypeScriptPackage]
    [RegisterTypeScriptType<ISomeCommand>]
    [RegisterTypeScriptType<ISomeIsCriticalAndReturnsIntCommand>]
    [RegisterTypeScriptType<ISimpleCommand>]
    [RegisterTypeScriptType<ISimplestCommand>]
    [RegisterTypeScriptType<IWithObjectCommand>]
    [RegisterTypeScriptType<IWithObjectSpecializedAsPocoCommand>]
    [RegisterTypeScriptType<IWithObjectSpecializedAsSuperPocoCommand>]
    [RegisterTypeScriptType<IResult>]
    [RegisterTypeScriptType<ISuperResult>]
    [RegisterTypeScriptType<IWithSecondaryCommand>]
    [RegisterTypeScriptType<IItemQueryExt>]
    [RegisterTypeScriptType<ICommandAbs>]
    [RegisterTypeScriptType<IIntCommand>]
    [RegisterTypeScriptType<IStringCommand>]
    [RegisterTypeScriptType<NamedRecord>]
    [RegisterTypeScriptType<INamedRecordCommand>]
    [RegisterTypeScriptType<IAnonymousRecordCommand>]
    [RegisterTypeScriptType<ICommandAbsWithNullableKey>]
    [RegisterTypeScriptType<ICommandCommand>]
    [RegisterTypeScriptType<ICommandAbsWithResult>]
    [RegisterTypeScriptType<INamedRecordWithResultCommand>]
    [RegisterTypeScriptType<ITestSerializationCommand>]
    [RegisterTypeScriptType<IWithDecimalCommand>]
    [RegisterTypeScriptType<IWithULongCommand>]
    [RegisterTypeScriptType<IWithBigIntegerCommand>]
    public sealed class CrisLikeCommandsPackage : TypeScriptPackage { }

    [Test]
    public async Task CrisLike_commands_and_results_Async()
    {
        var targetProjectPath = TestHelper.GetTypeScriptInlineTargetProjectPath();

        var tsTypes = new[]
        {
            typeof( CrisLikeCommandsPackage ),
            // SampleCommands
            typeof( ISomeCommand ),
            typeof( ISomeIsCriticalAndReturnsIntCommand ),
            typeof( ISimpleCommand ),
            typeof( ISimplestCommand ),
            // WithObject
            typeof( IWithObjectCommand ),
            typeof( IWithObjectSpecializedAsPocoCommand ), // => result = IResult
            typeof( IWithObjectSpecializedAsSuperPocoCommand ), // => result = ISuperResult
            // Adding this one would fail.
            // typeof( IWithObjectSpecializedAsStringCommand ), // => result = string
            typeof( IResult ),
            typeof( ISuperResult ),
            typeof( IWithSecondaryCommand ),
            // DeclaredResults: a family that narrows the result of its abstract base.
            typeof( IItemQueryExt ),
            // AbstractCommands
            typeof( ICommandAbs ),
            typeof( IIntCommand ),
            typeof( IStringCommand ),
            typeof( NamedRecord ),
            typeof( INamedRecordCommand ),
            typeof( IAnonymousRecordCommand ),
            typeof( ICommandAbsWithNullableKey ),
            typeof( ICommandCommand ),
            typeof( ICommandAbsWithResult ),
            typeof( INamedRecordWithResultCommand ),
            // Basic types.
            typeof( ITestSerializationCommand ),
            typeof( IWithDecimalCommand ),
            typeof( IWithULongCommand ),
            typeof( IWithBigIntegerCommand )
        };

        var configuration = TestHelper.CreateDefaultEngineConfiguration();

        configuration.FirstBinPath.Types.Add( tsTypes )
                                        .Add( typeof( IAspNetCrisResult ),
                                              typeof( IAspNetCrisResultError ),
                                              typeof( IUbiquitousValues ),
                                              typeof( CommonPocoJsonSupport ),
                                              typeof( FakeTypeScriptCrisCommandGenerator ) );
        configuration.FirstBinPath.EnsureTypeScriptConfigurationAspect( targetProjectPath );

        await configuration.RunSuccessfullyAsync();

        await using var runner = TestHelper.CreateTypeScriptRunner( targetProjectPath );
        await TestHelper.SuspendAsync( resume => resume );
        runner.Run();
    }

    public partial interface IWithCulture : IPoco
    {
        NormalizedCultureInfo Culture { get; set; }
    }

    // NormalizedCultureInfo.codeDefault is created when its module is loaded and its constructor tags it with its
    // CTSType entry: when CTSType.ts is the first module loaded (it imports NormalizedCultureInfo), CTSType must not be
    // read before the end of its module (see the src/culture.spec.ts).
    [TypeScriptPackage]
    [RegisterTypeScriptType<IWithCulture>]
    public sealed class WithCulturePackage : TypeScriptPackage { }

    [Test]
    public async Task CTSType_can_be_the_first_module_loaded_with_a_culture_Async()
    {
        var targetProjectPath = TestHelper.GetTypeScriptInlineTargetProjectPath();
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        // CommonPocoJsonSupport: the serialization, so the CTSType.
        configuration.FirstBinPath.Types.Add( typeof( IWithCulture ), typeof( WithCulturePackage ), typeof( CommonPocoJsonSupport ) );
        configuration.FirstBinPath.EnsureTypeScriptConfigurationAspect( targetProjectPath );
        await configuration.RunSuccessfullyAsync();

        await using var runner = TestHelper.CreateTypeScriptRunner( targetProjectPath );
        await TestHelper.SuspendAsync( resume => resume );
        runner.Run();
    }

    //[Test]
    //public async Task FullTest_from_scratch_with_explicit_BinPathConfiguration_DefaultTypeScriptVersion_Async()
    //{
    //    var targetProjectPath = TestHelper.GetTypeScriptNpmPackageTargetProjectPath();

    //    TestHelper.CleanupFolder( targetProjectPath, ensureFolderAvailable: true );
    //    System.IO.File.WriteAllText( targetProjectPath.AppendPart( ".gitignore" ), "*" );

    //    var config = TestHelper.CreateDefaultEngineConfiguration();
    //    config.FirstBinPath.Types.Add( typeof( IWithReadOnly ), typeof( IWithDefaults ) );
    //    config.FirstBinPath.EnsureTypeScriptConfigurationAspect( targetProjectPath, typeof( IWithReadOnly ), typeof( IWithDefaults ) )
    //                       .DefaultTypeScriptVersion = "5.4.2";

    //    await config.RunSuccessfullyAsync();

    //    await using var runner = TestHelper.CreateTypeScriptRunner( targetProjectPath );
    //    await TestHelper.SuspendAsync( resume => resume );
    //    runner.Run();
    //}
}
