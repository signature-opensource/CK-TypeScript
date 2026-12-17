using CK.AppIdentity;
using CK.Core;
using CK.TypeScript;
using CSemVer;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace CK.Setup;

/// <summary>
/// The configuration of a TypeScript target: a client of the root party of an App that has the "TypeScript" client
/// feature (<see cref="TypeScriptClientFeature"/>), read by the engine from the Compile view of its
/// <see cref="TypeScriptClientConfiguration"/> (the "TypeScript" section of the client), with its defaults applied and
/// its paths resolved.
/// <para>
/// The engine of the "NgApp" client feature makes it a client application served by its host (see
/// <see cref="TypeScriptTargets.SetClientApplication(TypeScriptTargetConfiguration, string, int?)"/>).
/// </para>
/// </summary>
public sealed class TypeScriptTargetConfiguration
{
    string? _requestPath;
    int? _devServerPort;

    internal TypeScriptTargetConfiguration( string name,
                                            ImmutableConfigurationSection clientSection,
                                            BinPathConfiguration binPath,
                                            NormalizedPath targetProjectPath,
                                            IReadOnlyDictionary<Type, TypeScriptTypeAttribute?> types,
                                            IReadOnlyList<TypeScriptTypeGlobConfiguration> globTypes,
                                            NormalizedCultureInfo defaultCulture,
                                            IReadOnlySet<NormalizedCultureInfo> activeCultures,
                                            string typeFilterName,
                                            CKGenIntegrationMode integrationMode,
                                            string? defaultTypeScriptVersion,
                                            YarnInstallOption installYarn,
                                            bool autoInstallJest,
                                            bool gitIgnoreCKGenFolder,
                                            bool enableTSProjectReferences,
                                            IReadOnlySet<string> barrels,
                                            ImmutableDictionary<string, SVersionBound> libraryVersions,
                                            bool ignoreVersionsBound,
                                            bool generateDocumentation )
    {
        Name = name;
        ClientSection = clientSection;
        BinPath = binPath;
        TargetProjectPath = targetProjectPath;
        TargetCKGenPath = targetProjectPath.AppendPart( "ck-gen" );
        Types = types;
        GlobTypes = globTypes;
        DefaultCulture = defaultCulture;
        ActiveCultures = activeCultures;
        TypeFilterName = typeFilterName;
        IntegrationMode = integrationMode;
        DefaultTypeScriptVersion = defaultTypeScriptVersion;
        InstallYarn = installYarn;
        AutoInstallJest = autoInstallJest;
        GitIgnoreCKGenFolder = gitIgnoreCKGenFolder;
        EnableTSProjectReferences = enableTSProjectReferences;
        Barrels = barrels;
        LibraryVersions = libraryVersions;
        IgnoreVersionsBound = ignoreVersionsBound;
        GenerateDocumentation = generateDocumentation;
    }

    /// <summary>
    /// Gets the name of the client: its key in "AppIdentity:Local:PartyClient". It is also the name of its type set.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the section of the client ("AppIdentity:Local:PartyClient:{Name}" of the App): the other client features
    /// read their own section there ("NgApp").
    /// </summary>
    public ImmutableConfigurationSection ClientSection { get; }

    /// <summary>
    /// Gets the BinPath of the App (its host project is its <see cref="BinPathConfiguration.ProjectPath"/>).
    /// </summary>
    public BinPathConfiguration BinPath { get; }

    /// <summary>
    /// Gets the path of the "TypeScript" section of the client relative to the configuration of its App: the engine
    /// burns there what it computes (<see cref="TypeScriptClientConfiguration.ProjectPath"/>, <see cref="TypeScriptClientConfiguration.Facts"/>).
    /// </summary>
    public string ConfigurationPath => $"{AppIdentityResolution.SectionName}:Local:{PartyClientConfiguration.FeatureName}:{Name}:{TypeScriptAppBuilderContributor.FeatureName}";

    /// <summary>
    /// Gets whether this client is a client application served by its host (and how).
    /// </summary>
    public ClientKind Kind => _requestPath == null ? ClientKind.None : (_requestPath == "/" ? ClientKind.DefaultApp : ClientKind.App);

    /// <summary>
    /// Gets the request path of a client application: "/" for the <see cref="ClientKind.DefaultApp"/>, null when this
    /// client is not a client application.
    /// </summary>
    public string? RequestPath => _requestPath;

    /// <summary>
    /// Gets the port of the dev server of a client application.
    /// </summary>
    public int? DevServerPort => _devServerPort;

    internal void SetClientApplication( string requestPath, int? devServerPort )
    {
        _requestPath = requestPath;
        _devServerPort = devServerPort;
    }

    /// <summary>
    /// Gets the absolute path of the target project that contains the "ck-gen" folder:
    /// "{ProjectPath}/Clients/{Name}" by default (see <see cref="TypeScriptClientConfiguration.TargetProjectPath"/>).
    /// </summary>
    public NormalizedPath TargetProjectPath { get; }

    /// <summary>
    /// Gets the "ck-gen" folder of the <see cref="TargetProjectPath"/>.
    /// </summary>
    public NormalizedPath TargetCKGenPath { get; }

    /// <summary>
    /// Gets the TypeScript settings of types (see <see cref="TypeScriptClientConfiguration.Types"/>): a listed package
    /// is a root of the package selection (it has no settings).
    /// </summary>
    public IReadOnlyDictionary<Type, TypeScriptTypeAttribute?> Types { get; }

    /// <summary>
    /// Gets the type name patterns of the <see cref="TypeScriptClientConfiguration.Types"/>.
    /// </summary>
    public IReadOnlyList<TypeScriptTypeGlobConfiguration> GlobTypes { get; }

    /// <summary>
    /// Gets the default culture (the code default, "en", when not configured).
    /// </summary>
    public NormalizedCultureInfo DefaultCulture { get; }

    /// <summary>
    /// Gets the active cultures (they contain the <see cref="DefaultCulture"/>).
    /// </summary>
    public IReadOnlySet<NormalizedCultureInfo> ActiveCultures { get; }

    /// <summary>
    /// Gets the name of the runtime filter of the exchangeable Poco types of this client: "TypeScript{Name}" by default,
    /// "None" to generate no Poco type.
    /// </summary>
    public string TypeFilterName { get; }

    /// <summary>
    /// Gets the integration mode (<see cref="CKGenIntegrationMode.Inline"/> by default).
    /// </summary>
    public CKGenIntegrationMode IntegrationMode { get; }

    /// <summary>
    /// Gets the TypeScript version to install when TypeScript is not installed.
    /// </summary>
    public string? DefaultTypeScriptVersion { get; }

    /// <summary>
    /// Gets how yarn is installed (<see cref="YarnInstallOption.AutoUpgrade"/> by default).
    /// </summary>
    public YarnInstallOption InstallYarn { get; }

    /// <summary>
    /// Gets whether jest is installed (true by default).
    /// </summary>
    public bool AutoInstallJest { get; }

    /// <summary>
    /// Gets whether a ".gitignore" is written in the "ck-gen" folder (true by default).
    /// </summary>
    public bool GitIgnoreCKGenFolder { get; }

    /// <summary>
    /// Gets whether the TypeScript project references are enabled (false by default).
    /// </summary>
    public bool EnableTSProjectReferences { get; }

    /// <summary>
    /// Gets the folders of the "ck-gen" folder that have a barrel ("index.ts"): normalized with a trailing '/'
    /// ("" is the root).
    /// </summary>
    public IReadOnlySet<string> Barrels { get; }

    /// <summary>
    /// Gets the version bounds of the external libraries (case insensitive names).
    /// </summary>
    public ImmutableDictionary<string, SVersionBound> LibraryVersions { get; }

    /// <summary>
    /// Gets whether incompatible version bounds of a library are ignored (false by default).
    /// </summary>
    public bool IgnoreVersionsBound { get; }

    /// <summary>
    /// Gets whether the documentation of the generated code is generated (true by default).
    /// </summary>
    public bool GenerateDocumentation { get; }

    /// <inheritdoc />
    public override string ToString() => $"TypeScript client '{Name}' (in '{TargetProjectPath}')";

    /// <summary>
    /// Reads the configuration of a client that has the "TypeScript" client feature: null on error (errors are logged).
    /// </summary>
    /// <param name="monitor">The monitor.</param>
    /// <param name="name">The client name.</param>
    /// <param name="client">The section of the client.</param>
    /// <param name="section">The "TypeScript" section of the client (null for a bare true: the defaults).</param>
    /// <param name="binPath">The BinPath of the App.</param>
    /// <returns>The configuration or null on error.</returns>
    internal static TypeScriptTargetConfiguration? Read( IActivityMonitor monitor,
                                                         string name,
                                                         ImmutableConfigurationSection client,
                                                         ImmutableConfigurationSection? section,
                                                         BinPathConfiguration binPath )
    {
        TypeScriptClientConfiguration? m = null;
        if( section != null )
        {
            var collector = new UserMessageCollector( new CurrentCultureInfo( new TranslationService(), NormalizedCultureInfo.CodeDefault ) );
            ConfigurationModelReader.TryRead( section, section.Path, collector, out m );
            collector.DumpLogs( monitor );
            if( m == null ) return null;
        }
        m ??= new TypeScriptClientConfiguration();
        bool success = true;
        var basePath = binPath.Owner?.BasePath ?? default;
        if( !basePath.IsRooted )
        {
            monitor.Error( $"The base path '{basePath}' of the engine configuration must be rooted." );
            return null;
        }
        // The target project: "{ProjectPath}/Clients/{Name}" by default. Absolute or relative to the base path, without
        // a final "ck-gen".
        NormalizedPath targetProjectPath = string.IsNullOrWhiteSpace( m.TargetProjectPath )
                                            ? binPath.ProjectPath.AppendPart( "Clients" ).AppendPart( name )
                                            : m.TargetProjectPath;
        if( targetProjectPath.LastPart.Equals( "ck-gen", StringComparison.OrdinalIgnoreCase ) )
        {
            targetProjectPath = targetProjectPath.RemoveLastPart();
        }
        if( !targetProjectPath.IsRooted ) targetProjectPath = basePath.Combine( targetProjectPath );
        targetProjectPath = targetProjectPath.ResolveDots();

        var types = new Dictionary<Type, TypeScriptTypeAttribute?>();
        var globTypes = new List<TypeScriptTypeGlobConfiguration>();
        if( m.Types != null )
        {
            foreach( var t in m.Types )
            {
                success &= AddType( monitor, section!, t, types, globTypes );
            }
        }
        var defaultCulture = NormalizedCultureInfo.CodeDefault;
        var activeCultures = new HashSet<NormalizedCultureInfo>();
        try
        {
            if( m.DefaultCulture != null ) defaultCulture = NormalizedCultureInfo.EnsureNormalizedCultureInfo( m.DefaultCulture );
            if( m.ActiveCultures != null )
            {
                foreach( var c in m.ActiveCultures.SelectMany( c => c.Split( ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries ) ) )
                {
                    activeCultures.Add( NormalizedCultureInfo.EnsureNormalizedCultureInfo( c ) );
                }
            }
        }
        catch( Exception ex )
        {
            monitor.Error( $"Invalid culture in \"{section?.Path}\".", ex );
            success = false;
        }
        // The DefaultCulture is an active culture.
        activeCultures.Add( defaultCulture );
        var libraryVersions = ImmutableDictionary.Create<string, SVersionBound>( StringComparer.OrdinalIgnoreCase );
        if( m.LibraryVersions != null )
        {
            foreach( var (library, version) in m.LibraryVersions )
            {
                var parseResult = SVersionBound.NpmTryParse( version, includePrerelease: false );
                if( !parseResult.IsValid )
                {
                    monitor.Error( $"Invalid version '{version}' for library '{library}' in \"{section?.Path}:{nameof( TypeScriptClientConfiguration.LibraryVersions )}\": {parseResult.Error}" );
                    success = false;
                }
                else
                {
                    // "*" and "" are not normalized to ">=0.0.0-0" here: the engine does it.
                    libraryVersions = libraryVersions.SetItem( library, parseResult.Result );
                }
            }
        }
        if( !success ) return null;
        return new TypeScriptTargetConfiguration( name,
                                                  client,
                                                  binPath,
                                                  targetProjectPath,
                                                  types,
                                                  globTypes,
                                                  defaultCulture,
                                                  activeCultures,
                                                  m.TypeFilterName ?? "TypeScript" + name,
                                                  m.IntegrationMode ?? CKGenIntegrationMode.Inline,
                                                  m.DefaultTypeScriptVersion,
                                                  m.InstallYarn ?? YarnInstallOption.AutoUpgrade,
                                                  m.AutoInstallJest ?? true,
                                                  m.GitIgnoreCKGenFolder ?? true,
                                                  m.EnableTSProjectReferences ?? false,
                                                  (m.Barrels ?? []).Select( NormalizeFolderPath ).ToHashSet(),
                                                  libraryVersions,
                                                  m.IgnoreVersionsBound ?? false,
                                                  m.GenerateDocumentation ?? true );
    }

    // An entry of the "Types": a type name (its TypeScript settings) or a type name pattern (only a Folder).
    static bool AddType( IActivityMonitor monitor,
                         ImmutableConfigurationSection section,
                         TypeScriptTypeConfiguration t,
                         Dictionary<Type, TypeScriptTypeAttribute?> types,
                         List<TypeScriptTypeGlobConfiguration> globTypes )
    {
        var path = $"{section.Path}:{nameof( TypeScriptClientConfiguration.Types )}";
        try
        {
            TypeScriptTypeAttribute? attr = null;
            if( t.TypeName != null || t.Folder != null || t.FileName != null || t.SameFileAs != null || t.SameFolderAs != null )
            {
                attr = new TypeScriptTypeAttribute
                {
                    TypeName = string.IsNullOrWhiteSpace( t.TypeName ) ? null : t.TypeName,
                    Folder = t.Folder,
                    FileName = string.IsNullOrWhiteSpace( t.FileName ) ? null : t.FileName
                };
                if( !string.IsNullOrWhiteSpace( t.SameFileAs ) ) attr.SameFileAs = SimpleTypeFinder.WeakResolver( t.SameFileAs, throwOnError: true )!;
                if( !string.IsNullOrWhiteSpace( t.SameFolderAs ) ) attr.SameFolderAs = SimpleTypeFinder.WeakResolver( t.SameFolderAs, throwOnError: true )!;
            }
            if( TypeNamePattern.IsPattern( t.Name ) )
            {
                if( !TypeNamePattern.TryParse( t.Name, out var pattern, out var error ) )
                {
                    monitor.Error( $"Invalid type name pattern '{t.Name}' in \"{path}\": {error}" );
                    return false;
                }
                globTypes.Add( new TypeScriptTypeGlobConfiguration( pattern, attr ) );
                return true;
            }
            var type = SimpleTypeFinder.WeakResolver( t.Name, throwOnError: true )!;
            if( !types.TryAdd( type, attr ) )
            {
                monitor.Error( $"Duplicate type '{type:C}' in \"{path}\"." );
                return false;
            }
            return true;
        }
        catch( Exception ex )
        {
            monitor.Error( $"Invalid type '{t.Name}' in \"{path}\".", ex );
            return false;
        }
    }

    static string NormalizeFolderPath( string p )
    {
        if( p.Length > 0 )
        {
            p = p.Replace( '\\', '/' );
            if( p[0] == '/' )
            {
                if( p.Length == 1 ) return string.Empty;
                p = p.Substring( 1, p.Length - 1 );
            }
            if( p[^1] == '/' ) return p;
            return p + '/';
        }
        return p;
    }
}
