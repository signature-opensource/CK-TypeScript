using CK.CrisLike;
using CK.Setup;
using CK.Testing;
using Shouldly;
using NUnit.Framework;
using System;
using System.IO;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

namespace CK.TypeScript.Tests.CrisLike;

[TestFixture]
public partial class CommandLikeTests
{
    /// <summary>
    /// Power level.
    /// </summary>
    [TypeScriptType( SameFolderAs = typeof( ICommandOne ) )]
    public enum Power
    {
        /// <summary>
        /// No Power.
        /// </summary>
        None,

        /// <summary>
        /// Intermediate power.
        /// </summary>
        Medium,

        /// <summary>
        /// Full power.
        /// </summary>
        Strong
    }

    /// <summary>
    /// The command n°1 has a <see cref="Friend"/> command.
    /// </summary>
    [TypeScriptType( Folder = "TheFolder" )]
    public partial interface ICommandOne : ICommand
    {
        /// <summary>
        /// Gets or sets the name.
        /// </summary>
        string Name { get; set; }

        /// <summary>
        /// Gets or sets the power.
        /// </summary>
        Power Power { get; set; }

        /// <summary>
        /// Gets the friend.
        /// </summary>
        ICommandTwo Friend { get; }
    }

    public partial interface ICommandTwo : ICommand
    {
        int Age { get; set; }

        Power AnotherPower { get; set; }

        ICommandOne? AnotherFriend { get; set; }

        ICommandThree FriendThree { get; set; }
    }

    [TypeScriptType( SameFileAs = typeof( ICommandOne ) )]
    public partial interface ICommandThree : ICommand
    {
        int NumberThree { get; set; }

        DateTime StartDate { get; set; }
    }

    /// <summary>
    /// Simple record data.
    /// </summary>
    /// <param name="Index">The data index.</param>
    /// <param name="SuperName">A great name for the data.</param>
    public record struct RecordData( int Index, string SuperName );

    /// <summary>
    /// This one tests the record comments.
    /// </summary>
    public partial interface ICommandFour : ICommand
    {
        /// <summary>
        /// Gets or sets a unique identifier.
        /// </summary>
        Guid? UniqueId { get; set; }

        /// <summary>
        /// The record data.
        /// </summary>
        ref RecordData Data { get; }

        /// <summary>
        /// Gets or sets a command that returns a string.
        /// Since NO such command exist,
        /// </summary>
        ICommand<string>? ThereIsNoSuchCommand { get; set; }
    }

    // The types that the tests generate: a client generates what its packages register.
    [TypeScriptPackage]
    [RegisterTypeScriptType<Power>]
    [RegisterTypeScriptType<ICommandOne>]
    [RegisterTypeScriptType<ICommandTwo>]
    [RegisterTypeScriptType<ICommandThree>]
    [RegisterTypeScriptType<ICommandFour>]
    public sealed class CommandLikeSamplePackage : TypeScriptPackage { }

    [TypeScriptPackage]
    [RegisterTypeScriptType<IWithStandardResultCommand>]
    [RegisterTypeScriptType<ISomeResult>]
    public sealed class StandardResultPackage : TypeScriptPackage { }

    [TypeScriptPackage]
    [RegisterTypeScriptType<IStringResultCommand>]
    [RegisterTypeScriptType<INullableStringResultCommand>]
    [RegisterTypeScriptType<INamedTupleResultCommand>]
    [RegisterTypeScriptType<INamedNullableTupleResultCommand>]
    [RegisterTypeScriptType<ITupleResultCommand>]
    public sealed class DeclaredResultsPackage : TypeScriptPackage { }

    [TypeScriptPackage]
    [RegisterTypeScriptType<IMyQuery>]
    [RegisterTypeScriptType<IItemQueryExt>]
    [RegisterTypeScriptType<IResult>]
    public sealed class AbstractBasesPackage : TypeScriptPackage { }

    [Test]
    public async Task command_like_sample_with_interfaces_Async()
    {
        var targetProjectPath = TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath();

        var tsTypes = new[]
{
            typeof( CommandLikeSamplePackage ),
            typeof( Power ),
            typeof( ICommandOne ),
            typeof( ICommandTwo ),
            typeof( ICommandThree ),
            typeof( ICommandFour )
        };

        // We don't need any C# backend here.
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );
        engineConfig.FirstBinPath.EnsureTypeScriptConfigurationAspect( targetProjectPath );

        // Registers IAspNetXXX and IUbiquitousValues only as Poco type: it is the
        // FakeTypeScriptCrisCommandGeneratorImpl that ensures that they belong to
        // the TypeScriptSet.
        engineConfig.FirstBinPath.Types.Add( tsTypes )
                                       .Add( typeof( IAspNetCrisResult ),
                                             typeof( IAspNetCrisResultError ),
                                             typeof( IUbiquitousValues ),
                                             typeof( FakeTypeScriptCrisCommandGeneratorWithFolders ) );
        await engineConfig.RunSuccessfullyAsync();


        var p = targetProjectPath.Combine( "ck-gen" );
        File.ReadAllText( p.Combine( "TheFolder/Power.ts" ) ).ShouldContain( "export enum Power" );

        var tOne = File.ReadAllText( p.Combine( "TheFolder/CMDCommandOne.ts" ) );
        tOne.ShouldContain( """import { Power } from './Power';""" );
        tOne.ShouldContain( """import { CommandTwo } from '../Commands/CrisLike/CMDCommandTwo';""" );

        tOne.ShouldContain( "export class CommandOne implements ICommand {" );
        tOne.ShouldContain( """
                 public constructor()
                 public constructor(
                 name?: string,
                 power?: Power,
                 friend?: CommandTwo)
                 constructor(
                 name?: string,
                 power?: Power,
                 friend?: CommandTwo)
                 {
                 this.name = name ?? "";
                 this.power = power ?? Power.None;
                 this.friend = friend ?? new CommandTwo();
                 }
                 """ );


        var tTwo = File.ReadAllText( p.Combine( "Commands/CrisLike/CMDCommandTwo.ts" ) );
        tTwo.ShouldContain( """import { Power } from '../../TheFolder/Power';""" );
        tTwo.ShouldContain( """import { CommandOne, CommandThree } from '../../TheFolder/CMDCommandOne';""" );
        tTwo.ShouldContain( """import { ICommandModel, ICommand } from '../../CK/Cris/Model';""" );

        tTwo.ShouldContain( "export class CommandTwo implements ICommand {" );
        tTwo.ShouldContain( """
                public constructor()
                public constructor(
                age?: number,
                anotherPower?: Power,
                anotherFriend?: CommandOne,
                friendThree?: CommandThree)
                constructor(
                age?: number,
                anotherPower?: Power,
                anotherFriend?: CommandOne,
                friendThree?: CommandThree)
                {
                this.age = age ?? 0;
                this.anotherPower = anotherPower ?? Power.None;
                this.anotherFriend = anotherFriend;
                this.friendThree = friendThree ?? new CommandThree();
                }
                """ );

        var tFour = File.ReadAllText( p.Combine( "Commands/CrisLike/CMDCommandFour.ts" ) );
        tFour.ShouldContain( "export class CommandFour implements ICommand {" );
        tFour.ShouldContain( """
                public constructor()
                public constructor(
                uniqueId?: Guid,
                data?: RecordData)
                constructor(
                uniqueId?: Guid,
                data?: RecordData)
                {
                this.uniqueId = uniqueId;
                this.data = data ?? new RecordData();
                }
                """ );

        var tRecord = File.ReadAllText( p.Combine( "CK/TypeScript/Tests/CrisLike/RecordData.ts" ) );
        tRecord.ShouldStartWith( """
            /**
             * Simple record data.
             **/
            export class RecordData {
            public constructor(
            /**
             * The data index.
             **/
            public index: number = 0,
            /**
             * A great name for the data.
             **/
            public superName: string = "")
            {
            }
            """ );
    }

    [Test]
    public async Task command_with_simple_results_specialized_Async()
    {
        var targetProjectPath = TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath();
        var tsTypes = new[]
        {
            typeof( IWithObjectCommand ),
            typeof( IWithObjectSpecializedAsStringCommand )
        };
        // We don't need any C# backend here.
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );
        engineConfig.FirstBinPath.EnsureTypeScriptConfigurationAspect( targetProjectPath );

        // Registers IAspNetXXX and IUbiquitousValues only as Poco type: it is the
        // FakeTypeScriptCrisCommandGeneratorImpl that ensures that they belong to
        // the TypeScriptSet.
        engineConfig.FirstBinPath.Types.Add( tsTypes )
                                       .Add( typeof( IAspNetCrisResult ),
                                             typeof( IAspNetCrisResultError ),
                                             typeof( IUbiquitousValues ),
                                             typeof( FakeTypeScriptCrisCommandGeneratorWithFolders ) );
        await engineConfig.RunSuccessfullyAsync();
    }

    [Test]
    public async Task command_with_poco_results_specialized_and_parts_Async()
    {
        var targetProjectPath = TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath();
        var tsTypes = new[]
        {
            typeof( ISomeCommand ),
            typeof( ISomeIsCriticalAndReturnsIntCommand ),
            typeof( IWithObjectCommand ),
            typeof( IWithObjectSpecializedAsPocoCommand ),
            typeof( IResult ),
            typeof( IWithObjectSpecializedAsSuperPocoCommand ),
            typeof( ISuperResult )
        };
        // We don't need any C# backend here.
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );
        engineConfig.FirstBinPath.EnsureTypeScriptConfigurationAspect( targetProjectPath );

        // Registers IAspNetXXX and IUbiquitousValues only as Poco type: it is the
        // FakeTypeScriptCrisCommandGeneratorImpl that ensures that they belong to
        // the TypeScriptSet.
        engineConfig.FirstBinPath.Types.Add( tsTypes )
                                       .Add( typeof( IAspNetCrisResult ),
                                             typeof( IAspNetCrisResultError ),
                                             typeof( IUbiquitousValues ),
                                             typeof( FakeTypeScriptCrisCommandGeneratorWithFolders ) );
        await engineConfig.RunSuccessfullyAsync();
    }

    [Test]
    public async Task commands_with_string_and_command_Async()
    {
        var targetProjectPath = TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath();

        var tsTypes = new[] { typeof( IStringCommand ), typeof( ICommandCommand ) };

        // We don't need any C# backend here.
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );
        engineConfig.FirstBinPath.EnsureTypeScriptConfigurationAspect( targetProjectPath );

        // Registers IAspNetXXX and IUbiquitousValues only as Poco type: it is the
        // FakeTypeScriptCrisCommandGeneratorImpl that ensures that they belong to
        // the TypeScriptSet.
        engineConfig.FirstBinPath.Types.Add( tsTypes )
                                       .Add( typeof( IAspNetCrisResult ),
                                             typeof( IAspNetCrisResultError ),
                                             typeof( IUbiquitousValues ),
                                             typeof( FakeTypeScriptCrisCommandGenerator ) );
        await engineConfig.RunSuccessfullyAsync();

        var p = targetProjectPath.Combine( "ck-gen" );
        var tS = File.ReadAllText( p.Combine( "CK/TypeScript/Tests/CrisLike/StringCommand.ts" ) );
        tS.ShouldStartWith( """
            import { ICommandModel, ICommand } from '../../../Cris/Model';
            import { ICommandAbs } from './ICommandAbs';
            """.ReplaceLineEndings() );
        tS.ShouldContain( "export class StringCommand implements ICommand, ICommandAbs {" );
        tS.ShouldContain( """
            constructor(
            key?: string,
            keyList?: Array<string>,
            keySet?: Set<string>,
            keyDictionary?: Map<string,string>)
            {
            this.key = key ?? "";
            this.keyList = keyList ?? [];
            this.keySet = keySet ?? new Set<string>();
            this.keyDictionary = keyDictionary ?? new Map<string,string>();
            }
            """ );

        var tC = File.ReadAllText( p.Combine( "CK/TypeScript/Tests/CrisLike/CommandCommand.ts" ) );
        tC.ShouldStartWith( """
            import { ICommandModel, ICommand } from '../../../Cris/Model';
            import { ICommandAbsWithNullableKey } from './ICommandAbsWithNullableKey';
            import { ExtendedCultureInfo } from '../../../Core/ExtendedCultureInfo';
            """.ReplaceLineEndings() );
        tC.ShouldContain( "export class CommandCommand implements ICommand, ICommandAbsWithNullableKey {" );
        tC.ShouldContain( """
            constructor(
            key?: ICommand,
            keyList?: Array<ICommand>,
            keySet?: Set<ExtendedCultureInfo>,
            keyDictionary?: Map<string,ICommand>)
            {
            this.key = key;
            this.keyList = keyList ?? [];
            this.keySet = keySet ?? new Set<ExtendedCultureInfo>();
            this.keyDictionary = keyDictionary ?? new Map<string,ICommand>();
            }
            """ );

    }


    public partial interface ISomeResult : IStandardResultPart
    {
    }

    public partial interface IWithStandardResultCommand : ICommand<ISomeResult>
    {
        int Value { get; set; }
    }

    [Test]
    public async Task command_with_IStandardResultPart_Async()
    {
        var targetProjectPath = TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath();

        var tsTypes = new[] { typeof( StandardResultPackage ), typeof( IWithStandardResultCommand ), typeof( ISomeResult ) };

        // We don't need any C# backend here.
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );
        engineConfig.FirstBinPath.EnsureTypeScriptConfigurationAspect( targetProjectPath );

        // Registers IAspNetXXX and IUbiquitousValues only as Poco type: it is the
        // FakeTypeScriptCrisCommandGeneratorImpl that ensures that they belong to
        // the TypeScriptSet.
        engineConfig.FirstBinPath.Types.Add( tsTypes )
                                       .Add( typeof( IAspNetCrisResult ),
                                             typeof( IAspNetCrisResultError ),
                                             typeof( IUbiquitousValues ),
                                             typeof( FakeTypeScriptCrisCommandGenerator ) );
        await engineConfig.RunSuccessfullyAsync();

        var p = targetProjectPath.Combine( "ck-gen" );
        var tS = File.ReadAllText( p.Combine( "CK/TypeScript/Tests/CrisLike/SomeResult.ts" ) );
        tS.ShouldContain( """
            export class SomeResult implements IStandardResultPart {
            /**
             * Whether the command succeeded or failed.
             * Defaults to true.
             **/
            public success: boolean;
            /**
             * A mutable list of user messages.
             **/
            public readonly userMessages: Array<SimpleUserMessage>;
            public constructor()
            public constructor(
            success?: boolean,
            userMessages?: Array<SimpleUserMessage>)
            constructor(
            success?: boolean,
            userMessages?: Array<SimpleUserMessage>)
            {
            this.success = success ?? true;
            this.userMessages = userMessages ?? [];
            }
            readonly _brand!: IStandardResultPart["_brand"] & {"3":any};
            }
            """ );
    }

    [Test]
    public async Task declared_results_reach_the_generated_TypeScript_Async()
    {
        var targetProjectPath = TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath();
        var tsTypes = new[] { typeof( DeclaredResultsPackage ), typeof( IStringResultCommand ), typeof( INullableStringResultCommand ), typeof( INamedTupleResultCommand ), typeof( INamedNullableTupleResultCommand ), typeof( ITupleResultCommand ) };
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );
        engineConfig.FirstBinPath.EnsureTypeScriptConfigurationAspect( targetProjectPath );
        engineConfig.FirstBinPath.Types.Add( tsTypes )
                                       .Add( typeof( IAspNetCrisResult ),
                                             typeof( IAspNetCrisResultError ),
                                             typeof( IUbiquitousValues ),
                                             typeof( FakeTypeScriptCrisCommandGenerator ) );
        await engineConfig.RunSuccessfullyAsync();

        var p = targetProjectPath.Combine( "ck-gen/CK/TypeScript/Tests/CrisLike" );
        File.ReadAllText( p.Combine( "StringResultCommand.ts" ) ).ShouldContain( "export class StringResultCommand implements ICommand<string> {" );
        File.ReadAllText( p.Combine( "NullableStringResultCommand.ts" ) ).ShouldContain( "export class NullableStringResultCommand implements ICommand<string|undefined> {" );
        File.ReadAllText( p.Combine( "TupleResultCommand.ts" ) ).ShouldContain( "export class TupleResultCommand implements ICommand<[number, string]> {" );
        // A result travels with its runtime type, a value tuple without names (a TypeScript array): the arguments are
        // written without their names, with their nullability.
        File.ReadAllText( p.Combine( "NamedTupleResultCommand.ts" ) ).ShouldContain( "export class NamedTupleResultCommand implements ICommand<[number, string]> {" );
        File.ReadAllText( p.Combine( "NamedNullableTupleResultCommand.ts" ) ).ShouldContain( "export class NamedNullableTupleResultCommand implements ICommand<[number, string?]> {" );
    }

    [Test]
    public async Task abstract_bases_carry_their_declared_results_Async()
    {
        var targetProjectPath = TestHelper.GetTypeScriptGeneratedOnlyTargetProjectPath();
        var tsTypes = new[] { typeof( AbstractBasesPackage ), typeof( IMyQuery ), typeof( IItemQueryExt ), typeof( IResult ) };
        var engineConfig = TestHelper.CreateDefaultEngineConfiguration( compileOption: CompileOption.None );
        engineConfig.FirstBinPath.EnsureTypeScriptConfigurationAspect( targetProjectPath );
        engineConfig.FirstBinPath.Types.Add( tsTypes )
                                       .Add( typeof( IAspNetCrisResult ),
                                             typeof( IAspNetCrisResultError ),
                                             typeof( IUbiquitousValues ),
                                             typeof( FakeTypeScriptCrisCommandGenerator ) );
        await engineConfig.RunSuccessfullyAsync();

        var p = targetProjectPath.Combine( "ck-gen/CK/TypeScript/Tests/CrisLike" );
        File.ReadAllText( p.Combine( "IBaseQuery.ts" ) ).ShouldContain( "extends ICommand<string>" );
        File.ReadAllText( p.Combine( "MyQuery.ts" ) ).ShouldContain( "implements IBaseQuery {" );
        File.ReadAllText( p.Combine( "IBaseItemQuery.ts" ) ).ShouldContain( "extends ICommand<Result|undefined>" );
        // The family narrows the result of its abstract base: the generic instance is listed with its argument.
        File.ReadAllText( p.Combine( "ItemQuery.ts" ) ).ShouldContain( "implements IBaseItemQuery, ICommand<Result> {" );
    }
}
