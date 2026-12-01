using CK.Core;
using CK.Setup;
using System.Collections.Generic;

namespace CK.TypeScript;

/// <summary>
/// The configuration model of the "TypeScript" client feature (<see cref="TypeScriptClientFeature"/>): what every
/// TypeScript client needs to be built, whatever its framework ("NgApp" adds its web build). Its values are
/// <see cref="ConfigurationLevel.Compile"/>: the App builder reads them from the feature's section of the client
/// ("Local:PartyClient:{Name}:TypeScript"), the TypeScript contributor makes them the <see cref="TypeScriptBinPathAspectConfiguration"/>
/// of the client, and the run time gets them from the generated code.
/// <para>
/// Two values are written by the engine, never by the configuration: <see cref="ProjectPath"/> and <see cref="Facts"/>.
/// </para>
/// </summary>
public sealed class TypeScriptClientConfiguration : IConfigurationModel
{
    /// <summary>
    /// Gets the TypeScript target project path that contains the "ck-gen" folder: "{ProjectPath}/Clients/{Name}" by default
    /// (see <see cref="TypeScriptBinPathAspectConfiguration.TargetProjectPath"/>).
    /// </summary>
    [Compile]
    public string? TargetProjectPath { get; init; }

    /// <summary>
    /// Gets the TypeScript version to use when it is not known by the target project.
    /// </summary>
    [Compile]
    public string? DefaultTypeScriptVersion { get; init; }

    /// <summary>
    /// Gets how the "ck-gen" folder is integrated in the target project.
    /// </summary>
    [Compile]
    public CKGenIntegrationMode? IntegrationMode { get; init; }

    /// <summary>
    /// Gets whether yarn is installed in the target project.
    /// </summary>
    [Compile]
    public YarnInstallOption? InstallYarn { get; init; }

    /// <summary>
    /// Gets whether the "ck-gen" folder is ignored by git (defaults to true).
    /// </summary>
    [Compile]
    public bool? GitIgnoreCKGenFolder { get; init; }

    /// <summary>
    /// Gets whether jest is installed in the target project.
    /// </summary>
    [Compile]
    public bool? AutoInstallJest { get; init; }

    /// <summary>
    /// Gets whether the TypeScript project references are enabled.
    /// </summary>
    [Compile]
    public bool? EnableTSProjectReferences { get; init; }

    /// <summary>
    /// Gets the default culture of the client ("en" by default).
    /// </summary>
    [Compile]
    public string? DefaultCulture { get; init; }

    /// <summary>
    /// Gets the active cultures of the client (a list, or a comma separated string).
    /// </summary>
    [Compile]
    public IReadOnlyList<string>? ActiveCultures { get; init; }

    /// <summary>
    /// Gets the name of the type filter of the client: "TypeScript{Name}" by default.
    /// </summary>
    [Compile]
    public string? TypeFilterName { get; init; }

    /// <summary>
    /// Gets the paths of the barrels (the "index.ts" files) to generate, relative to the "ck-gen" folder.
    /// </summary>
    [Compile]
    public IReadOnlyList<string>? Barrels { get; init; }

    /// <summary>
    /// Gets the TypeScript settings of types of the client (the type set of the client says which types it has: these
    /// settings only configure their TypeScript).
    /// </summary>
    [Compile]
    public IReadOnlyList<TypeScriptTypeConfiguration>? Types { get; init; }

    /// <summary>
    /// Gets the path of the target project: relative to the host's project when it is under it, absolute otherwise.
    /// Written by the engine (the resolved <see cref="TargetProjectPath"/>), never by the configuration.
    /// </summary>
    [Compile]
    public string? ProjectPath { get; init; }

    /// <summary>
    /// Gets the facts of the client: the union of the <c>[PartyClientFact]</c> of its selected TypeScript packages (a fact
    /// without value has an empty value). Written by the engine, never by the configuration.
    /// </summary>
    [Compile]
    public IReadOnlyDictionary<string, string> Facts { get; init; } = new Dictionary<string, string>();
}

/// <summary>
/// The TypeScript settings of a type (or of the types that match a pattern) of a client: see <see cref="TypeScriptClientConfiguration.Types"/>.
/// The same settings as the ones of <see cref="TypeScriptTypeAttribute"/>.
/// </summary>
public sealed class TypeScriptTypeConfiguration : IConfigurationModel
{
    /// <summary>
    /// Gets the assembly qualified name of the type, or a pattern of type names.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the TypeScript name of the type.
    /// </summary>
    public string? TypeName { get; init; }

    /// <summary>
    /// Gets the folder of the TypeScript file of the type, relative to the "ck-gen" folder.
    /// </summary>
    public string? Folder { get; init; }

    /// <summary>
    /// Gets the name of the TypeScript file of the type.
    /// </summary>
    public string? FileName { get; init; }

    /// <summary>
    /// Gets the assembly qualified name of a type whose TypeScript file holds this one.
    /// </summary>
    public string? SameFileAs { get; init; }

    /// <summary>
    /// Gets the assembly qualified name of a type whose TypeScript folder holds this one.
    /// </summary>
    public string? SameFolderAs { get; init; }
}
