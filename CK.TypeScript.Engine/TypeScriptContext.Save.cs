using CK.Core;
using CK.TypeScript.CodeGen;
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;

namespace CK.Setup;

public sealed partial class TypeScriptContext // Save
{
    /// <summary>
    /// The current version of this tooling is saved in the "ckVersion" property of
    /// the <see cref="TypeScriptIntegrationContext.TargetPackageJson"/> file.
    /// </summary>
    public const int CKTypeScriptCurrentVersion = 1;

    internal bool Save( IActivityMonitor monitor )
    {
        bool success = true;
        using( monitor.OpenInfo( $"Saving generated TypeScript for:{Environment.NewLine}{BinPathConfiguration.ToOnlyThisXml()}" ) )
        {
            var generatedDependencies = _tsRoot.LibraryManager.ExportDependencyCollection( monitor );
            if( generatedDependencies == null ) return false;
            var yarnSettings = CreateYarnSettings( monitor );
            if( yarnSettings == null ) return false;
            // Fix stupid mistake in code that may have declared typescript as a regular dependency.
            if( generatedDependencies.TryGetValue( "typescript", out var typeScriptFromCode ) )
            {
                if( typeScriptFromCode.DependencyKind != DependencyKind.DevDependency )
                {
                    monitor.Warn( $"Some package declared \"typescript\" as a '{typeScriptFromCode.DependencyKind}'. This has been corrected to a DevDependency." );
                    // Come on, code! typescript is a dev dependency.
                    typeScriptFromCode.UnconditionalSetDependencyKind( DependencyKind.DevDependency );
                }
            }
            if( BinPathConfiguration.GitIgnoreCKGenFolder )
            {
                File.WriteAllText( Path.Combine( BinPathConfiguration.TargetCKGenPath, ".gitignore" ), "*" );
            }
            if( _integrationContext == null )
            {
                monitor.Info( "Skipping any TypeScript project setup since IntegrationMode is None." );
                if( yarnSettings.Extensions.Count > 0 || yarnSettings.Resolutions.Count > 0 )
                {
                    monitor.Info( "The declared Yarn package extensions and resolutions are ignored since IntegrationMode is None." );
                }
            }
            else
            {
                var liveEnginePath = typeof( TypeScript.LiveEngine.Runner ).Assembly.Location;
                if( BinPathConfiguration.TargetProjectPath.TryGetRelativePathTo( liveEnginePath,
                                                                                    out var relative ) )
                {
                    _integrationContext.TargetPackageJson.Scripts["ck-watch"] = $"""
                    dotnet "$PROJECT_CWD/{GetCKWatchPath( relative )}"
                    """;
                }
                else
                {
                    monitor.Warn( $"""
                        Unable to compute relative path from:
                        {BinPathConfiguration.TargetProjectPath}
                        to:
                        {liveEnginePath}
                        No 'yarn ck-watch' command available.
                        """ );
                    _integrationContext.TargetPackageJson.Scripts.Remove( "ck-watch" );
                }
                // The used libraries whose ES modules are in ".js" files: the Jest setup must let Jest convert them.
                var esmInJsFiles = _tsRoot.LibraryManager.LibraryImports.Values
                                        .Where( l => l.IsUsed && l.EsmInJsFiles )
                                        .Select( l => l.Name )
                                        .Order( StringComparer.Ordinal )
                                        .ToImmutableArray();
                success &= _integrationContext.Run( monitor, generatedDependencies, yarnSettings, esmInJsFiles );
            }
        }
        return success;
    }

    /// <summary>
    /// The "ck-watch" script must not depend on the build configuration: the package.json is committed and
    /// a CI build (Debug) and a Release build would change it. The configuration folder (the part after the
    /// last "bin" of ".../bin/Debug/net10.0/CK.TypeScript.LiveEngine.dll") is replaced by the
    /// BUILD_CONFIGURATION environment variable that defaults to "Debug" (the Yarn shell expands it on every OS).
    /// </summary>
    /// <param name="relative">The relative path from the target project to the LiveEngine assembly.</param>
    /// <returns>The path to use in the script.</returns>
    internal static string GetCKWatchPath( NormalizedPath relative )
    {
        var parts = relative.Parts;
        // "bin", the configuration, the target framework and the file.
        for( int i = parts.Count - 4; i >= 0; --i )
        {
            if( parts[i].Equals( "bin", StringComparison.OrdinalIgnoreCase ) )
            {
                return string.Join( '/', parts.Take( i + 1 ) )
                       + "/${BUILD_CONFIGURATION:-Debug}/"
                       + string.Join( '/', parts.Skip( i + 2 ) );
            }
        }
        return relative.Path;
    }

    /// <summary>
    /// Reusable helper (until we find a host for this one).
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="folderPath">The fully qualified path to delete.</param>
    /// <param name="recursive">True to delete all files and folders. By default the folder must be empty.</param>
    /// <returns>True on success, false on error.</returns>
    public static bool DeleteFolder( IActivityMonitor monitor, string folderPath, bool recursive = false )
    {
        Throw.CheckArgument( Path.IsPathFullyQualified( folderPath ) );
        int retryCount = 0;
        retry:
        try
        {
            if( Directory.Exists( folderPath ) )
            {
                Directory.Delete( folderPath, recursive );
            }
            if( File.Exists( folderPath ) )
            {
                monitor.Error( $"Unable to delete a folder: it is a file. Path: '{folderPath}'." );
                return false;
            }
            return true;
        }
        catch( DirectoryNotFoundException )
        {
            return !Path.Exists( folderPath );
        }
        catch( Exception ex )
        {
            if( retryCount++ > 5 )
            {
                monitor.Error( $"Unable to delete folder '{folderPath}'.", ex );
                return false;
            }
            if( retryCount == 1 ) monitor.Warn( $"Deleting folder '{folderPath}' failed. Retrying up tp 5 times." );
            Thread.Sleep( retryCount * 50 );
            goto retry;
        }
    }


}
