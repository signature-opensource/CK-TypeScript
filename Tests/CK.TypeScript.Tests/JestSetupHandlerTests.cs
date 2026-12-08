using CK.Core;
using CK.Setup;
using NUnit.Framework;
using Shouldly;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using static CK.Testing.MonitorTestHelper;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

namespace CK.TypeScript.Tests;

[TestFixture]
public class JestSetupHandlerTests
{
    // Reaches the protected static methods. Never instantiated.
    sealed class Handler : TypeScriptIntegrationContext.JestSetupHandler
    {
        Handler() : base( null! ) { }
        public static bool ShouldWrite( NormalizedPath file, string content ) => ShouldWriteAllowAutoUpdateFile( TestHelper.Monitor, file, content );
        public static void Write( NormalizedPath file, string content ) => WriteAllowAutoUpdateFile( TestHelper.Monitor, file, content );
    }

    const string CRLF = "\r\n";
    const string LF = "\n";
    static string Other( string newLine ) => newLine == LF ? CRLF : LF;

    // The generated jest.config.js, reduced to its first line and its two marked regions.
    static string Template( string newLine ) => """
        //-AllowAutoUpdate
        module.exports = {
            globals: {
                // Start-CKTypeScriptEnv
                CKTypeScriptEnv: {}
                // Stop-CKTypeScriptEnv
            },
            testEnvironmentOptions: {
                // Start-CKTypeScriptSrv
                url: 'http://localhost'
                // Stop-CKTypeScriptSrv
            }
        };
        """.ReplaceLineEndings( newLine );

    // What the test runner leaves when a run ends.
    static string Comma( string newLine ) => Template( newLine ).Replace( "{}", "{}," ).Replace( "localhost'", "localhost'," );

    // A jest.config.js path in a new folder that has a package.json whose "test" script is jest.
    static NormalizedPath NewFile( [CallerMemberName] string? test = null )
    {
        NormalizedPath folder = TestHelper.TestProjectFolder.Combine( "Obj/JestSetupHandler/" + test );
        TestHelper.CleanupFolder( folder );
        File.WriteAllText( folder.AppendPart( "package.json" ), """{ "name": "t", "version": "1.0.0", "scripts": { "test": "jest" } }""" );
        return folder.AppendPart( "jest.config.js" );
    }

    [TestCase( CRLF, LF )]
    [TestCase( LF, CRLF )]
    public void the_same_content_with_another_newline_is_up_to_date( string fileNewLine, string textNewLine )
    {
        var file = NewFile();
        File.WriteAllText( file, Template( fileNewLine ) );
        Handler.ShouldWrite( file, Template( textNewLine ) ).ShouldBeFalse();
    }

    [Test] // Review focus 1.
    public void a_final_newline_added_to_the_file_does_not_make_it_out_of_date()
    {
        var file = NewFile();
        File.WriteAllText( file, Template( LF ) + LF );
        Handler.ShouldWrite( file, Template( LF ) ).ShouldBeFalse();
    }

    [TestCase( CRLF, LF )]
    [TestCase( LF, CRLF )]
    public void an_up_to_date_file_keeps_its_bytes( string fileNewLine, string textNewLine )
    {
        var file = NewFile();
        File.WriteAllText( file, Template( fileNewLine ) );
        var bytes = File.ReadAllBytes( file );
        Handler.Write( file, Template( textNewLine ) );
        File.ReadAllBytes( file ).ShouldBe( bytes );
    }

    [TestCase( CRLF )]
    [TestCase( LF )]
    public void a_changed_content_is_written_with_the_newline_of_the_file( string newLine )
    {
        var file = NewFile();
        File.WriteAllText( file, Comma( newLine ) );
        Handler.Write( file, Template( Other( newLine ) ) );
        // The comparer makes the comparison exact: ShouldBe( string ) ignores the newline style.
        File.ReadAllText( file ).ShouldBe( Template( newLine ), StringComparer.Ordinal );
    }

    [Test]
    public void a_new_file_is_written_with_the_newline_of_the_machine()
    {
        var file = NewFile();
        Handler.Write( file, Template( Other( Environment.NewLine ) ) );
        File.ReadAllText( file ).ShouldBe( Template( Environment.NewLine ), StringComparer.Ordinal );
    }

    [Test] // Review focus 2.
    public void a_file_with_mixed_newlines_is_written_with_CRLF()
    {
        var file = NewFile();
        File.WriteAllText( file, Comma( LF ).Replace( "{}," + LF, "{}," + CRLF ) );
        Handler.Write( file, Template( LF ) );
        File.ReadAllText( file ).ShouldBe( Template( CRLF ), StringComparer.Ordinal );
    }

    [Test] // Review focus 3.
    public void a_file_without_its_first_line_is_never_written()
    {
        var file = NewFile();
        File.WriteAllText( file, Comma( CRLF ).Replace( "//-AllowAutoUpdate" + CRLF, "" ) );
        var bytes = File.ReadAllBytes( file );
        Handler.Write( file, Template( LF ) );
        File.ReadAllBytes( file ).ShouldBe( bytes );
    }

    [Test] // Review focus 4.
    public void a_file_of_the_previous_format_is_written_with_its_newline()
    {
        var file = NewFile();
        File.WriteAllText( file, "//-Auto-Version: 1" + CRLF + "module.exports = {};" );
        Handler.Write( file, Template( LF ) );
        File.ReadAllText( file ).ShouldBe( Template( CRLF ), StringComparer.Ordinal );
    }

    [TestCase( CRLF )]
    [TestCase( LF )]
    public void a_test_run_gives_back_the_bytes_of_the_tracked_file( string newLine )
    {
        var file = NewFile();
        File.WriteAllText( file, Comma( newLine ) );
        var bytes = File.ReadAllBytes( file );

        // The engine: its template has the other newline.
        Handler.Write( file, Template( Other( newLine ) ) );
        // The test runner, before the tests.
        var env = new Dictionary<string, string> { { "A", "B" } };
        TypeScriptIntegrationContext.JestSetupHandler.PrepareJestRun( TestHelper.Monitor, file.RemoveLastPart(), out var afterRun, "http://[::1]:55235", env ).ShouldBeTrue();
        var running = File.ReadAllText( file );
        running.ShouldContain( "\"A\":\"B\"" );
        running.ShouldContain( "url: 'http://[::1]:55235'," );
        running.ShouldBe( running.ReplaceLineEndings( newLine ), StringComparer.Ordinal, "Only the newline of the file." );
        // The test runner, after the tests.
        afterRun!( TestHelper.Monitor );
        File.ReadAllBytes( file ).ShouldBe( bytes );
    }

    [TestCase( CRLF )]
    [TestCase( LF )] // Review focus 3.
    public void the_runner_keeps_the_newline_of_a_file_without_its_first_line( string newLine )
    {
        var file = NewFile();
        File.WriteAllText( file, Comma( newLine ).Replace( "//-AllowAutoUpdate" + newLine, "" ) );
        var bytes = File.ReadAllBytes( file );
        TypeScriptIntegrationContext.JestSetupHandler.PrepareJestRun( TestHelper.Monitor, file.RemoveLastPart(), out var afterRun ).ShouldBeTrue();
        afterRun!( TestHelper.Monitor );
        File.ReadAllBytes( file ).ShouldBe( bytes );
    }

    [TestCase( CRLF )]
    [TestCase( LF )] // Review focus 5.
    public void a_run_that_never_ended_is_repaired_by_the_next_one( string newLine )
    {
        var file = NewFile();
        File.WriteAllText( file, Comma( newLine ) );
        var bytes = File.ReadAllBytes( file );
        TypeScriptIntegrationContext.JestSetupHandler.PrepareJestRun( TestHelper.Monitor, file.RemoveLastPart(), out _, "http://[::1]:55235" ).ShouldBeTrue();

        Handler.Write( file, Template( Other( newLine ) ) );
        TypeScriptIntegrationContext.JestSetupHandler.PrepareJestRun( TestHelper.Monitor, file.RemoveLastPart(), out var afterRun ).ShouldBeTrue();
        afterRun!( TestHelper.Monitor );
        File.ReadAllBytes( file ).ShouldBe( bytes );
    }

    [TestCase( CRLF )]
    [TestCase( LF )] // Review focus 1, for a file that the engine rewrites.
    public void a_rewritten_file_keeps_its_final_newline( string newLine )
    {
        var file = NewFile();
        File.WriteAllText( file, Comma( newLine ) + newLine );
        var bytes = File.ReadAllBytes( file );

        Handler.Write( file, Template( Other( newLine ) ) );
        File.ReadAllText( file ).ShouldBe( Template( newLine ) + newLine, StringComparer.Ordinal );
        TypeScriptIntegrationContext.JestSetupHandler.PrepareJestRun( TestHelper.Monitor, file.RemoveLastPart(), out var afterRun ).ShouldBeTrue();
        afterRun!( TestHelper.Monitor );
        File.ReadAllBytes( file ).ShouldBe( bytes );
    }
}
