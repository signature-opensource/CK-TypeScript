using CK.Core;
using CK.Setup;
using CK.TypeScript.CodeGen;
using CSemVer;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using DependencyKind = CK.TypeScript.CodeGen.DependencyKind;

namespace CK.Setup;

/// <summary>
/// Supports integration for <see cref="CKGenIntegrationMode.Inline"/>.
/// </summary>
public sealed partial class TypeScriptIntegrationContext
{
    /// <summary>
    /// The default TypeScript version to consider when none can be found in the context.
    /// </summary>
    public const string DefaultTypeScriptVersion = "5.4.5";

    readonly TypeScriptBinPathAspectConfiguration _configuration;
    readonly NormalizedPath _ckGenFolder;
    readonly PackageJsonFile _targetPackageJson;
    readonly TSConfigJsonFile _tsConfigJson;
    readonly int _initialCKVersion;
    readonly bool _initialEmptyTargetPackage;
    readonly ImmutableDictionary<string, SVersionBound> _libVersionsConfig;
    readonly NormalizedPath _srcFolderPath;
    NormalizedPath _yarnPath;
    SVersion? _typeScriptSdkVersion;
    // Computed once by SettleTypeScriptDependency.
    PackageDependency? _settledTypeScriptDep;
    bool _shouldAlignYarnSdkVersion;
    // We must keep this as a member to be able to expose SettleTypeScriptDependency() on the BeforeEventArgs. 
    DependencyCollection? _saver;
    // Not null when AutoInstallJest is true. Can be substituted by BeforeEventArgs. 
    JestSetupHandler? _jestSetup;
    // Cached content of the target package.json file (the content known on disk).
    string _lastInstalledTargetPackageJsonContent;
    // The Yarn settings declared by the packages. Set by Run.
    YarnSettings? _yarnSettings;
    // The used libraries made of ES modules in ".js" files. Set by Run.
    ImmutableArray<string> _esmInJsFilesLibraries = ImmutableArray<string>.Empty;

    TypeScriptIntegrationContext( TypeScriptBinPathAspectConfiguration configuration,
                                  PackageJsonFile targetPackageJson,
                                  TSConfigJsonFile tSConfigJson,
                                  ImmutableDictionary<string, SVersionBound> libVersionsConfig )
    {
        _initialCKVersion = targetPackageJson.CKVersion;
        _initialEmptyTargetPackage = targetPackageJson.IsEmpty;
        _lastInstalledTargetPackageJsonContent = "";
        // Avoids a write that inserts the required fields at the top of the file,
        // making the name and other properties appear at the bottom once set.
        _lastInstalledTargetPackageJsonContent = targetPackageJson.IsEmpty
                                                    ? "{}"
                                                    : targetPackageJson.WriteAsString();
        targetPackageJson.CKVersion = TypeScriptContext.CKTypeScriptCurrentVersion;
        _configuration = configuration;
        _ckGenFolder = configuration.TargetProjectPath.AppendPart( "ck-gen" );
        _targetPackageJson = targetPackageJson;
        _tsConfigJson = tSConfigJson;
        _libVersionsConfig = libVersionsConfig;
        _srcFolderPath = configuration.TargetProjectPath.AppendPart( "src" );
        if( configuration.AutoInstallJest )
        {
            _jestSetup = new JestSetupHandler( this );
        }
    }

    /// <summary>
    /// Gets the names of the used libraries that are made of ES modules in ".js" files (<c>EsmInJsFiles</c> of
    /// <c>[TypeScriptImportLibrary]</c>), ordered. The tools that judge a file by its extension must be told: the
    /// <see cref="JestSetupHandler"/> lets Jest convert them. Empty until the integration runs.
    /// </summary>
    public ImmutableArray<string> EsmInJsFilesLibraries => _esmInJsFilesLibraries;

    /// <summary>
    /// Gets the TypeScript configuration for the current BinPath.
    /// </summary>
    public TypeScriptBinPathAspectConfiguration Configuration => _configuration;

    /// <summary>
    /// Gets the ck-gen/ folder.
    /// </summary>
    public NormalizedPath CKGenFolder => _ckGenFolder;

    /// <summary>
    /// Gets the project target <see cref="PackageJsonFile"/>.
    /// </summary>
    public PackageJsonFile TargetPackageJson => _targetPackageJson;

    /// <summary>
    /// Gets the project target <see cref="TSConfigJsonFile"/>.
    /// </summary>
    public TSConfigJsonFile TSConfigJson => _tsConfigJson;

    /// <summary>
    /// Gets the /src folder.
    /// When starting from scratch, this direcory is guaranteed to exists after
    /// the <see cref="OnBeforeIntegration"/> step. Otherwise it should always exist.
    /// </summary>
    public NormalizedPath SrcFolderPath => _srcFolderPath;

    /// <summary>
    /// Gets the initial "ckVersion" from the <see cref="TargetPackageJson"/>.
    /// Used to handle migrations to the current <see cref="TypeScriptContext.CKTypeScriptCurrentVersion"/>:
    /// The <see cref="TargetPackageJson"/> <see cref="PackageJsonFile.CKVersion"/> is set to <see cref="TypeScriptContext.CKTypeScriptCurrentVersion"/>.
    /// </summary>
    public int InitialCKVersion => _initialCKVersion;

    /// <summary>
    /// Gets the configured library versions.
    /// </summary>
    public ImmutableDictionary<string, SVersionBound> ConfiguredLibraries => _libVersionsConfig;

    /// <summary>
    /// Calls Yarn with the provided <paramref name="command"/>.
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="command">The command to run.</param>
    /// <param name="environmentVariables">Optional environment variables to set.</param>
    /// <param name="workingDirectory">Optional working directory. Deadults to <see cref="TypeScriptBinPathAspectConfiguration.TargetProjectPath"/>.</param>
    /// <returns>True on success, false if the process failed.</returns>
    public bool RunYarn( IActivityMonitor monitor,
                         string command,
                         Dictionary<string, string>? environmentVariables = null,
                         NormalizedPath workingDirectory = default )
    {
        if( workingDirectory.IsEmptyPath ) workingDirectory = _configuration.TargetProjectPath;
        return YarnHelper.DoRunYarn( monitor, workingDirectory, command, _yarnPath, environmentVariables );
    }

    /// <summary>
    /// Executes a command.
    /// </summary>
    /// <param name="fileName">The process file name.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="environmentVariables">Optional environment variables.</param>
    /// <param name="workingDirectory">Optional working directory. Defaults to <see cref="TargetProjectPath"/>.</param>
    /// <returns>The process exit code.</returns>
    public int RunProcess( IActivityMonitor monitor,
                           string fileName,
                           string arguments,
                           Dictionary<string, string>? environmentVariables = null,
                           NormalizedPath workingDirectory = default )
    {
        if( workingDirectory.IsEmptyPath ) workingDirectory = _configuration.TargetProjectPath;
        return YarnHelper.RunProcess( monitor.ParallelLogger, fileName, arguments, workingDirectory, environmentVariables, out _ );
    }

    /// <summary>
    /// Result of <see cref="RunYarnProcess"/>.
    /// </summary>
    /// <param name="ExitCode">
    /// The process exit code. When <paramref name="TimedOut"/> is true, it does not come from the process:
    /// it is the code of the kill, or -1 when the killed process has not ended. Its value then depends on the
    /// platform and carries no meaning, so callers test <paramref name="TimedOut"/> first.
    /// </param>
    /// <param name="TimedOut">True when the process was still running at the timeout and its process tree has been killed.</param>
    public readonly record struct ProcessResult( int ExitCode, bool TimedOut );

    /// <summary>
    /// Calls Yarn with the provided <paramref name="command"/> and leaves the handling of a failure to the caller:
    /// unlike <see cref="RunYarn"/>, nothing is retried and no error is logged. The output is logged at the Trace level.
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="command">The command to run.</param>
    /// <param name="environmentVariables">
    /// Optional environment variables that override the inherited ones. A null value removes the variable.
    /// </param>
    /// <param name="workingDirectory">Optional working directory. Defaults to <see cref="TypeScriptBinPathAspectConfiguration.TargetProjectPath"/>.</param>
    /// <param name="outputLines">Optional list that receives the standard output and error lines.</param>
    /// <param name="timeout">
    /// Optional timeout. When the process still runs after it, its process tree is killed and <see cref="ProcessResult.TimedOut"/> is true.
    /// A positive timeout also bounds the wait for the end of the output to a few seconds after the process ends: lines written
    /// later by a process outside the tree are dropped and a warning is logged. Zero or negative (the default) means no limit.
    /// </param>
    /// <returns>The exit code and whether the timeout has been reached.</returns>
    public ProcessResult RunYarnProcess( IActivityMonitor monitor,
                                         string command,
                                         Dictionary<string, string?>? environmentVariables = null,
                                         NormalizedPath workingDirectory = default,
                                         List<string>? outputLines = null,
                                         TimeSpan timeout = default )
    {
        if( workingDirectory.IsEmptyPath ) workingDirectory = _configuration.TargetProjectPath;
        using( monitor.OpenTrace( $"Running 'yarn {command}' in '{workingDirectory}'." ) )
        {
            var (exitCode, timedOut) = YarnHelper.RunNodeProcess( monitor.ParallelLogger,
                                                                  "node", $"\"{_yarnPath}\" {command}",
                                                                  workingDirectory,
                                                                  environmentVariables,
                                                                  outputLines,
                                                                  timeout,
                                                                  out _ );
            return new ProcessResult( exitCode, timedOut );
        }
    }

    /// <summary>
    /// Acquires the machine-wide lock on the yarn root (the folder of ".yarn/releases"): the installs of parallel
    /// processes (test projects) share its ".yarn/cache" and can fail on Windows when they write the same package.
    /// A command run by <see cref="RunYarnProcess"/> that installs packages (a "yarn install", an "ng update")
    /// should run under it. The lock must be released (disposed) on the thread that acquired it.
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <returns>A disposable that releases the lock.</returns>
    public IDisposable AcquireYarnRootLock( IActivityMonitor monitor ) => YarnHelper.AcquireYarnRootLock( monitor, _yarnPath );


    /// <summary>
    /// Raised before the integration step when <see cref="TypeScriptBinPathAspectConfiguration.IntegrationMode"/> is
    /// not <see cref="CKGenIntegrationMode.None"/>.
    /// <para>
    /// When this event is raised we only know that Yarn is available but we don't know anything about the integration
    /// context (the TypeScript version is not known yet). The target project folder exists, the ck-gen/ folder has been
    /// generated but it may only contain the ck-gen/ folder.
    /// </para>
    /// This can be used to setup the target project before running (such as initializing from scratch an angular application).
    /// Any project structure can be setup (or altered) and <see cref="BaseEventArgs.RunYarn(string, Dictionary{string, string}?, NormalizedPath)"/>
    /// can be called.
    /// </summary>
    public event EventHandler<BeforeEventArgs>? OnBeforeIntegration;

    /// <summary>
    /// Raised after the integration step when <see cref="TypeScriptBinPathAspectConfiguration.IntegrationMode"/> is
    /// not <see cref="CKGenIntegrationMode.None"/>.
    /// </summary>
    public event EventHandler<AfterEventArgs>? OnAfterIntegration;

    internal static TypeScriptIntegrationContext? Create( IActivityMonitor monitor,
                                                          TypeScriptBinPathAspectConfiguration configuration,
                                                          ImmutableDictionary<string, SVersionBound> libVersionsConfig )
    {
        var targetProjectPath = configuration.TargetProjectPath;
        // The Json files are null if they cannot be read and empty for an unexisting one.
        Throw.DebugAssert( configuration.AspectConfiguration != null );
        var packageJson = PackageJsonFile.ReadFile( monitor, targetProjectPath.AppendPart( "package.json" ), "Target package.json", configuration.AspectConfiguration.IgnoreVersionsBound );
        var tsConfigJson = TSConfigJsonFile.ReadFile( monitor, targetProjectPath.AppendPart( "tsconfig.json" ) );

        if( packageJson == null || tsConfigJson == null )
        {
            var what = packageJson == null ? "package.json" : null;
            if( tsConfigJson == null )
            {
                if( what != null ) what += " and ";
                what += "tsconfig.json";
            }
            monitor.Error( $"The target {what} cannot be read. This needs to be manually fixed." );
            return null;
        }
        var boundLessPackages = packageJson.Dependencies.Values.Where( d => d.IsLatestDependency );
        if( boundLessPackages.Any() )
        {
            monitor.Warn( $"""
                    Detected {boundLessPackages.Count()} packages without version bound in target package.json:
                    '{boundLessPackages.Select( d => d.ToString() ).Concatenate( "', '" )}'.
                    IntegrationMode is '{configuration.IntegrationMode}': {(configuration.IntegrationMode == CKGenIntegrationMode.Inline
                                                                            ? "nothing will be done"
                                                                            : "the latest version will be installed (unless configuration or code specify them)")}.
                    """ );
        }
        return new TypeScriptIntegrationContext( configuration, packageJson, tsConfigJson, libVersionsConfig );
    }

    bool AddOrUpdateTargetProjectDependency( IActivityMonitor monitor, string name, SVersionBound? version, DependencyKind kind, string? packageDefinitionSource )
    {
        var p = LibraryManager.CreatePackageDependency( monitor, _libVersionsConfig, name, version, kind, packageDefinitionSource );
        if( p == null ) return false;
        return _targetPackageJson.Dependencies.AddOrUpdate( monitor, p, cloneAddedDependency: false );
    }

    bool SettleTypeScriptVersion( IActivityMonitor monitor, [NotNullWhen( true )] out PackageDependency? typeScriptDep )
    {
        using var _ = monitor.OpenInfo( "Analyzing TypeScript versions." );
        Throw.DebugAssert( _saver != null && _targetPackageJson != null );

        if( _settledTypeScriptDep != null )
        {
            typeScriptDep = _settledTypeScriptDep;
            return true;
        }
        // The currently installed typescript is in the target package.json if it exists (most common case).
        PackageDependency? fromTargetProject = _targetPackageJson.Dependencies.GetValueOrDefault( "typescript" );

        // Even if we don't know yet whether Yarn is installed, we lookup
        // the Yarn typescript sdk version to check TypeScript version homogeneity.
        // We must ensure that the Yarn typescript sdk is installed: if it's not, package resolution fails miserably.
        // We read the typeScriptSdkVersion here.
        _typeScriptSdkVersion = YarnHelper.GetYarnSdkTypeScriptVersion( monitor, _configuration.TargetProjectPath );

        // The code MAY have declared the typescript dependency.
        PackageDependency? fromCodeDeclared = _saver.GetValueOrDefault( "typescript" );

        // If we have a configured version for TypeScript, this is the one that should be used, no matter what.
        if( _libVersionsConfig.TryGetValue( "typescript", out SVersionBound fromConfiguration ) )
        {
            typeScriptDep = new PackageDependency( "typescript", fromConfiguration, DependencyKind.DevDependency, PackageDependency.ConfigurationSourceName );
            if( !_targetPackageJson.Dependencies.AddOrUpdate( monitor, typeScriptDep, cloneAddedDependency: false ) )
            {
                return false;
            }
        }
        else
        {
            // No configuration. Choose the TypeScript version from these sources (descending order of priority):
            typeScriptDep = FindBestTypeScriptVersion( monitor,
                                                       fromTargetProject,
                                                       fromCodeDeclared,
                                                       _typeScriptSdkVersion,
                                                       _configuration.DefaultTypeScriptVersion );
            Throw.DebugAssert( fromTargetProject == null || fromTargetProject.Version == typeScriptDep.Version );
            if( fromTargetProject == null )
            {
                _targetPackageJson.Dependencies.AddOrReplace( typeScriptDep, false );
            }
        }

        // If code declared is not same as the final version, we must update the generated dependency for coherency sake
        // but mainly for NpmPackage mode: the typescript versions must be aligned.
        //
        // Should we AddOrUpdate or AddOrReplace here?
        // For the moment, continue to use AddOrReplace (honor TypeScriptAspect.IgnoreVersionsBound).
        //
        if( fromCodeDeclared != typeScriptDep
            && !_saver.AddOrUpdate( monitor, typeScriptDep, cloneAddedDependency: false ) )
        {
            return false;
        }
        // Handle Yarn TypeScript sdk.
        _shouldAlignYarnSdkVersion = _typeScriptSdkVersion != typeScriptDep.Version.Base;
        if( _shouldAlignYarnSdkVersion )
        {
            if( _typeScriptSdkVersion != null )
            {
                monitor.Warn( $"The Yarn TypeScript sdk version '{_typeScriptSdkVersion}' differs from the selected one '{typeScriptDep.Version.Base}'.{Environment.NewLine}" +
                                $"This can lead to (very) annoying issues such as import resolution failures. We'll try to fix this." );
            }
            else
            {
                monitor.Warn( $"The Yarn TypeScript sdk will be installed." );
            }
        }
        else
        {
            monitor.Trace( $"The Yarn TypeScript sdk is installed in same version ({_typeScriptSdkVersion})." );
        }

        _settledTypeScriptDep = typeScriptDep;
        monitor.CloseGroup( typeScriptDep.ToString() );
        return true;

        static PackageDependency FindBestTypeScriptVersion( IActivityMonitor monitor,
                                                            PackageDependency? targetProjectVersion,
                                                            PackageDependency? codeDeclaredVersion,
                                                            SVersion? typeScriptSdkVersion,
                                                            string? configurationDefaultTypeScriptVersion )
        {
            PackageDependency result;
            var source = "target project";
            if( targetProjectVersion is not null )
            {
                result = targetProjectVersion;
            }
            else if( codeDeclaredVersion is not null )
            {
                source = "code declared dependency";
                result = codeDeclaredVersion;
            }
            else
            {
                SVersionBound vResult;
                if( typeScriptSdkVersion != null )
                {
                    source = "Yarn TypeScript sdk";
                    vResult = new SVersionBound( typeScriptSdkVersion, SVersionLock.Lock, PackageQuality.Stable );
                }
                else if( configurationDefaultTypeScriptVersion != null )
                {
                    var parseResult = SVersionBound.NpmTryParse( configurationDefaultTypeScriptVersion );
                    if( parseResult.IsValid )
                    {
                        source = "BinPathConfiguration.DefaultTypeScriptVersion property";
                        // Normalize "*" and "" to ">=0.0.0-0".
                        vResult = parseResult.Result.NormalizeNpmVersionBoundAll();
                    }
                    else
                    {
                        monitor.Warn( $"Unable to parse {source}: '{configurationDefaultTypeScriptVersion}'. Using '{DefaultTypeScriptVersion}'." );
                        FromCodeDefault( out vResult, out source );
                    }
                }
                else
                {
                    FromCodeDefault( out vResult, out source );
                }
                result = new PackageDependency( "typescript", vResult, DependencyKind.DevDependency, source );
            }
            monitor.Info( $"Considering TypeScript version '{result.Version}' from {source}." );
            return result;

            static void FromCodeDefault( out SVersionBound result, out string source )
            {
                source = "Code default";
                var parseResult = SVersionBound.NpmTryParse( DefaultTypeScriptVersion );
                Throw.DebugAssert( "The version defined in code is necessarily valid and not All.", parseResult.IsValid && parseResult.Result != SVersionBound.All );
                result = parseResult.Result;
            }
        }
    }

    bool SaveTargetPackageJsonAndYarnInstall( IActivityMonitor monitor )
    {
        using var _ = monitor.OpenInfo( "Saving target package.json, running Yarn install if needed." );
        if( !SettleTypeScriptVersion( monitor, out var _ ) )
        {
            return false;
        }
        // The declared resolutions are (re)applied before each install: the package.json may have been
        // recreated since the last one (OnBeforeIntegration).
        if( _yarnSettings != null )
        {
            foreach( var (pattern, d) in _yarnSettings.Resolutions )
            {
                SetResolution( monitor, pattern, d );
            }
        }
        // We try to skip the install by default but if Yarn TypeScript sdk must be handled
        // or there are "latest" versions to install, this will not be possible.
        bool canSkipInstall = true;
        var finalCommand = new StringBuilder();
        if( _shouldAlignYarnSdkVersion )
        {
            canSkipInstall = false;
            // Temporary workaround: @yarnpkg/core@4.9.2 (required by @yarnpkg/sdks@3.3.1 through "^4.9.1") has been published
            // with a "got": "patch:got@npm%3A11.8.2#~/.yarn/patches/..." dependency that references a patch file of the Yarn
            // repository itself: resolution fails with ENOENT in any project without a yarn.lock.
            // To be removed once a fixed @yarnpkg/core is published (the pin remains in the projects generated meanwhile).
            // This resolution is registered before the declared ones (a declared one is merged with it).
            var pin = new YarnSettings.Declaration( "4.9.1", "CK.TypeScript.Engine", "version 4.9.2 is broken." );
            if( _yarnSettings != null
                && _yarnSettings.Resolutions.TryGetValue( "@yarnpkg/core", out var declared )
                && !pin.Merge( monitor, "Package resolution '@yarnpkg/core'", declared, IgnoreVersionsBound ) )
            {
                return false;
            }
            SetResolution( monitor, "@yarnpkg/core", pin );
            finalCommand.Append( "yarn add -D @yarnpkg/sdks && yarn sdks vscode" );
            _shouldAlignYarnSdkVersion = false;
        }
        else
        {
            finalCommand.Append( "yarn install" );
            if( !YarnHelper.HasInstallStateGZ( _configuration.TargetProjectPath ) )
            {
                monitor.Trace( $"No '.yarn/install-state.gz' found. 'yarn install' will be done. " );
                canSkipInstall = false;
            }
            if( !YarnHelper.HasYarnLockFile( _configuration.TargetProjectPath ) )
            {
                monitor.Trace( $"No 'yarn.lock' file found. 'yarn install' will be done. " );
                canSkipInstall = false;
            }
            else if( !YarnHelper.HasWorkspaceEntry( _configuration.TargetProjectPath, _targetPackageJson.Name ) )
            {
                // The "name" of the package.json changed since the last install: the install state is stale (yarn
                // doesn't find the workspace of the project).
                monitor.Trace( $"The 'yarn.lock' has no entry for the workspace '{_targetPackageJson.Name}'. 'yarn install' will be done. " );
                canSkipInstall = false;
            }
        }
        ExtractLatestDependencies( monitor,
                                   _targetPackageJson,
                                   finalCommand,
                                   out PackageDependency[] manualPeerDeps,
                                   ref canSkipInstall );
        // The application's .yarnrc.yml: the engine owns its "packageExtensions" setting only (Yarn itself
        // writes settings in it, for instance when it migrates an older lockfile).
        var yarnRcPath = _configuration.TargetProjectPath.AppendPart( ".yarnrc.yml" );
        var currentYarnRc = File.Exists( yarnRcPath ) ? File.ReadAllText( yarnRcPath ) : null;
        var newYarnRc = YarnSettings.UpdateYarnRc( currentYarnRc, _yarnSettings );
        // The install marker is the hash of the package.json and .yarnrc.yml texts that have been installed.
        var markerPath = YarnHelper.GetInstallMarkerPath( _configuration.TargetProjectPath );
        if( canSkipInstall && manualPeerDeps.Length == 0 )
        {
            var text = _targetPackageJson.WriteAsString();
            var marker = File.Exists( markerPath ) ? File.ReadAllText( markerPath ) : null;
            if( marker == YarnHelper.ComputeInstallHash( text, newYarnRc ) )
            {
                // The files on disk are written only when they differ (no rewrite that reorders the package.json).
                if( text != _lastInstalledTargetPackageJsonContent )
                {
                    WritePackageJson( _targetPackageJson.FilePath, text );
                    _lastInstalledTargetPackageJsonContent = text;
                }
                WriteYarnRc( monitor, yarnRcPath, currentYarnRc, newYarnRc );
                monitor.CloseGroup( "Files package.json and .yarnrc.yml are installed." );
                return true;
            }
            monitor.Trace( marker == null
                            ? "No install marker found. 'yarn install' will be done."
                            : "The package.json or the .yarnrc.yml changed since the last install. 'yarn install' will be done." );
            WritePackageJson( _targetPackageJson.FilePath, text );
        }
        else
        {
            WritePackageJson( _targetPackageJson.FilePath, _targetPackageJson.WriteAsString() );
        }
        WriteYarnRc( monitor, yarnRcPath, currentYarnRc, newYarnRc );
        // Whatever stops the install (an error, a killed process) leaves no marker: the next run installs.
        if( File.Exists( markerPath ) ) File.Delete( markerPath );
        bool success;
        // The installs of parallel test processes share the ".yarn/cache" of the yarn root.
        using( YarnHelper.AcquireYarnRootLock( monitor, _yarnPath ) )
        {
            success = RunSavePackageJsonFinalCommand( monitor, finalCommand, _configuration.TargetProjectPath );
        }
        if( !success )
        {
            return false;
        }
        YarnHelper.EnsureYarnSdksGitAttributes( monitor, _configuration.TargetProjectPath );
        ReloadAndUpdateLatestDependencies( monitor, _targetPackageJson, manualPeerDeps );
        // Only after an install: the .pnp.cjs is the one it wrote (see YarnPnpDuplicatedInstances for the design).
        YarnPnpDuplicatedInstances.Check( monitor,
                                          _configuration.TargetProjectPath,
                                          _targetPackageJson.Dependencies.Values
                                                .Where( d => d.DependencyKind is DependencyKind.Dependency or DependencyKind.PeerDependency )
                                                .Select( d => d.Name ) );
        _lastInstalledTargetPackageJsonContent = _targetPackageJson.WriteAsString();
        // Yarn may have written the .yarnrc.yml (a migration): the marker hashes what is on disk.
        var installedYarnRc = File.Exists( yarnRcPath ) ? File.ReadAllText( yarnRcPath ) : null;
        Directory.CreateDirectory( markerPath.RemoveLastPart() );
        File.WriteAllText( markerPath, YarnHelper.ComputeInstallHash( _lastInstalledTargetPackageJsonContent, installedYarnRc ) );
        return true;
    }

    /// <summary>
    /// Writes the package.json only when its content changes: the file is usually committed, an unchanged
    /// content keeps its bytes (its line endings and its final newline).
    /// The written file ends with a newline, like the package.json that Yarn rewrites when it installs:
    /// otherwise the final newline would flip between the engine's writes and Yarn's ones.
    /// </summary>
    static void WritePackageJson( NormalizedPath path, string text )
    {
        if( File.Exists( path ) && NormalizeNewLines( File.ReadAllText( path ) ) == NormalizeNewLines( text ) ) return;
        File.WriteAllText( path, text.EndsWith( '\n' ) ? text : text + Environment.NewLine );
    }

    // Two texts have the same content when they only differ by their line endings or by a final newline.
    static string NormalizeNewLines( string s ) => s.ReplaceLineEndings( "\n" ).TrimEnd( '\n' );

    static void WriteYarnRc( IActivityMonitor monitor, NormalizedPath yarnRcPath, string? current, string? newOne )
    {
        if( current == newOne ) return;
        if( newOne == null )
        {
            monitor.Info( $"Deleting '{yarnRcPath}': no more package extensions." );
            File.Delete( yarnRcPath );
        }
        else
        {
            monitor.Info( $"Writing '{yarnRcPath}':{Environment.NewLine}{newOne}" );
            File.WriteAllText( yarnRcPath, newOne );
        }
    }

    bool IgnoreVersionsBound => _configuration.AspectConfiguration?.IgnoreVersionsBound ?? false;

    void SetResolution( IActivityMonitor monitor, string pattern, YarnSettings.Declaration d )
    {
        if( _targetPackageJson.SetResolution( pattern, d.Value, out var previous ) )
        {
            var reason = d.Reason != null ? $": {d.Reason}" : ".";
            monitor.Info( previous == null
                            ? $"Resolution \"{pattern}\": \"{d.Value}\" added by '{d.Source}'{reason}"
                            : $"Resolution \"{pattern}\": \"{previous}\" replaced by \"{d.Value}\" by '{d.Source}'{reason}" );
        }
    }

    static void ExtractLatestDependencies( IActivityMonitor monitor,
                                           PackageJsonFile packageJson,
                                           StringBuilder finalCommand,
                                           out PackageDependency[] manualPeerDeps,
                                           ref bool canSkipInstall )
    {
        var manual = packageJson.Dependencies.RemoveLatestDependencies();
        int idxLocalCkGen = manual.IndexOf( dep => dep.Name == "@local/ck-gen" );
        if( idxLocalCkGen >= 0 )
        {
            monitor.Trace( "'@local/ck-gen' has been registered in the target package dependencies. It has been removed." );
            manual.RemoveAt( idxLocalCkGen );
        }
        manualPeerDeps = [];
        if( manual.Count > 0 )
        {
            var regDeps = manual.Where( d => d.DependencyKind is DependencyKind.Dependency );
            var devDeps = manual.Where( d => d.DependencyKind is DependencyKind.DevDependency or DependencyKind.PeerDependency );
            manualPeerDeps = manual.Where( d => d.DependencyKind is DependencyKind.PeerDependency ).ToArray();
            if( regDeps.Any() ) finalCommand.Append( $" && yarn add {regDeps.Select( d => d.Name ).Concatenate( " " )}" );
            if( devDeps.Any() ) finalCommand.Append( $" && yarn add -D {devDeps.Select( d => d.Name ).Concatenate( " " )}" );
            canSkipInstall = false;
        }
    }

    static void ReloadAndUpdateLatestDependencies( IActivityMonitor monitor, PackageJsonFile packageJson, PackageDependency[] manualPeerDeps )
    {
        packageJson.Reload( monitor );
        if( manualPeerDeps.Length > 0 )
        {
            using( monitor.OpenInfo( $"Updating \"peerDependencies\" section for '{manualPeerDeps.Select( d => d.Name ).Concatenate( "', " )}'." ) )
            {
                foreach( var peer in manualPeerDeps )
                {
                    if( !packageJson.Dependencies.TryGetValue( peer.Name, out var p )
                        || p.DependencyKind != DependencyKind.DevDependency )
                    {
                        monitor.Warn( $"Unable to find dependency '{peer.Name}' in \"devDependencies\". Skipping insertion in the \"peerDependencies\" section." );
                    }
                    else
                    {
                        p.UnconditionalSetDependencyKind( DependencyKind.PeerDependency );
                    }
                }
                WritePackageJson( packageJson.FilePath, packageJson.WriteAsString() );
            }
        }
    }

    static bool RunSavePackageJsonFinalCommand( IActivityMonitor monitor, StringBuilder finalCommand, NormalizedPath targetProjectPath )
    {
        var cmd = finalCommand.ToString();
        var displayCmd = cmd.Substring( 3 ).Replace( " && ", Environment.NewLine );
        using( monitor.OpenInfo( $"Running:{Environment.NewLine}{displayCmd}" ) )
        {
            int code;
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                code = YarnHelper.RunNodeProcess( monitor.ParallelLogger, "cmd.exe", "/C " + cmd, targetProjectPath, null, out _ );
            }
            else
            {
                code = YarnHelper.RunNodeProcess( monitor.ParallelLogger, "/bin/bash", "-c \"" + cmd + "\"", targetProjectPath, null, out _ );
            }
            if( code != 0 )
            {
                monitor.Error( $"Command:{Environment.NewLine}{displayCmd}{Environment.NewLine}Failed with code {code}." );
                return false;
            }
        }
        return true;
    }

    internal bool Initialize( IActivityMonitor monitor )
    {
        Throw.DebugAssert( _configuration.IntegrationMode is CKGenIntegrationMode.Inline );

        // Obtains the yarn path or error.
        var yarnPath = YarnHelper.EnsureYarnInstallAndGetPath( monitor,
                                                               _configuration.TargetProjectPath,
                                                               _configuration.InstallYarn,
                                                               out var yarnVersion );
        if( !yarnPath.HasValue ) return false;
        _yarnPath = yarnPath.Value;

        // Sets the "packageManager" to the yarn version (even if we don't use CorePack) to avoid warnings if possible.
        Throw.DebugAssert( yarnVersion != null );
        _targetPackageJson.PackageManager = $"yarn@{yarnVersion.ToString( 3 )}";
        return true;
    }


    internal bool Run( IActivityMonitor monitor,
                       DependencyCollection generatedDependencies,
                       YarnSettings yarnSettings,
                       ImmutableArray<string> esmInJsFilesLibraries )
    {
        _yarnSettings = yarnSettings;
        _esmInJsFilesLibraries = esmInJsFilesLibraries;
        // Setup the target project dependencies according to the integration mode.
        using( monitor.OpenInfo( $"Updating target package.json dependencies from code generated ones." ) )
        {
            var updates = generatedDependencies.Values;
            if( !_targetPackageJson.Dependencies.AddOrUpdate( monitor, updates, LogLevel.Info, cloneDependencies: false ) )
            {
                return false;
            }
            if( _configuration.AutoInstallJest )
            {
                _targetPackageJson.Scripts.TryAdd( "test", "jest" );
                if( !AddOrUpdateTargetProjectDependency( monitor, "jest", SVersionBound.All, DependencyKind.DevDependency, "AutoInstallJest configuration" )
                    || !AddOrUpdateTargetProjectDependency( monitor, "ts-jest", SVersionBound.All, DependencyKind.DevDependency, "AutoInstallJest configuration" )
                    || !AddOrUpdateTargetProjectDependency( monitor, "jest-util", SVersionBound.All, DependencyKind.DevDependency, "AutoInstallJest configuration" )
                    || !AddOrUpdateTargetProjectDependency( monitor, "@types/jest", SVersionBound.All, DependencyKind.DevDependency, "AutoInstallJest configuration" )
                    || !AddOrUpdateTargetProjectDependency( monitor, "@types/node", SVersionBound.All, DependencyKind.DevDependency, "AutoInstallJest configuration" )
                    || !AddOrUpdateTargetProjectDependency( monitor, "jest-environment-jsdom", SVersionBound.All, DependencyKind.DevDependency, "AutoInstallJest configuration" ) )
                {
                    return false;
                }
            }
        }
        // Raising OnBeforeIntegration.
        _saver = generatedDependencies;
        var hBefore = OnBeforeIntegration;
        if( hBefore != null
            && !RaiseEvent( monitor, hBefore, new BeforeEventArgs( monitor, this, _yarnPath ), nameof( OnBeforeIntegration ) ) )
        {
            return false;
        }
        // It is important to settle the TypeScript version here to ensure
        // that the _saver.GeneratedDependencies contains the right TypeScript version.
        if( !SettleTypeScriptVersion( monitor, out var typeScriptDep ) )
        {
            return false;
        }
        var success = _configuration.IntegrationMode switch
        {
            CKGenIntegrationMode.Inline => TSPathInlineIntegrate( monitor ),
            _ => Throw.NotSupportedException<bool>()
        };
        // Assumes that the /src folder exists.
        Directory.CreateDirectory( _srcFolderPath );
        // Raise the AfterIntegrationEvent
        var hAfter = OnAfterIntegration;
        if( hAfter != null
            && !RaiseEvent( monitor, hAfter, new AfterEventArgs( monitor, this, _yarnPath, success ), nameof( OnAfterIntegration ) ) )
        {
            success = false;
        }
        if( success )
        {
            // Running Jest setup if AutoInstallJest is true.
            if( _jestSetup != null )
            {
                success = _jestSetup.DoRun( monitor );
            }
        }
        // NpmPackageIntegrate and TSPathInlineIntegrate have done their job.
        // It is up to OnAfterIntegration to take care of saving any modification to package.json
        // or other resources.
        return success;

        bool RaiseEvent<T>( IActivityMonitor monitor, EventHandler<T> h, T e, string name )
        {
            var error = false;
            using( monitor.OpenInfo( $"Raising {name} event." ) )
            using( monitor.OnError( () => error = true ) )
            {
                try
                {
                    h( this, e );
                }
                catch( Exception ex )
                {
                    monitor.Error( ex );
                }
                if( error ) monitor.CloseGroup( "Failed." );
            }
            return !error;
        }
    }

    bool TSPathInlineIntegrate( IActivityMonitor monitor )
    {
        using var _ = monitor.OpenInfo( "Inline integration mode." );
        if( _initialEmptyTargetPackage )
        {
            _targetPackageJson.Name ??= _targetPackageJson.SafeName;
            _targetPackageJson.Private = true;
        }
        else
        {
            // [Legacy] Remove NpmPackage mode if any.
            if( _targetPackageJson.Dependencies.Remove( "@local/ck-gen" ) )
            {
                monitor.Info( "Removed '@local/ck-gen' package dependency (Legacy NpmPackage integration mode)." );
            }
            if( _targetPackageJson.Workspaces?.Remove( "ck-gen" ) is true )
            {
                monitor.Info( $"Removed 'ck-gen' Yarn workspace (Legacy NpmPackage integration mode)." );
            }
        }

        // If the tsConfig is empty (it doesn't exist), let's create a default one.
        bool shouldSaveTSConfig = _tsConfigJson.EnsureDefault( monitor );

        // Ensure that the compilerOptions:paths has entries:
        //   "@local/ck-gen": ["./ck-gen"]
        //   "@local/ck-gen/*": ["./ck-gen/*"]
        if( !_tsConfigJson.ResolvedBaseUrl.TryGetRelativePathTo( _configuration.TargetCKGenPath, out NormalizedPath mapping ) )
        {
            monitor.Error( $"Unable to compute relative path from tsConfig.json baseUrl '{_tsConfigJson.ResolvedBaseUrl}' to {_configuration.TargetCKGenPath}." );
            return false;
        }
        string to = "./" + mapping;
        // Only one | here! (We want to do both.)
        if( _tsConfigJson.CompileOptionsPathEnsureMapping( "@local/ck-gen", to )
            | _tsConfigJson.CompileOptionsPathEnsureMapping( "@local/ck-gen/*", to + "/*" ) )
        {
            monitor.Info( $"CompilerOption Paths mapped \"@local/ck-gen\" to \"{mapping}\"." );
            shouldSaveTSConfig = true;
        }
        if( shouldSaveTSConfig )
        {
            _tsConfigJson.Save();
        }
        // Installs everything.
        // We don't build anything (we don't knwon the build command at this level).
        return SaveTargetPackageJsonAndYarnInstall( monitor );
    }

}
