using CK.Core;

namespace CK.TypeScript;

/// <summary>
/// The attribute of a TypeScript package or group: <see cref="TypeScriptPackageAttribute"/>, <see cref="TypeScriptGroupAttribute"/>
/// and their specializations. It is the parent of the attributes that extend a package (<see cref="TypeScriptFileAttribute"/>,
/// <see cref="AppStyleImportAttribute"/>, <see cref="PackageResolutionAttribute"/>, <see cref="YarnPackageExtensionAttribute"/>...):
/// such an attribute must be declared after the package's one.
/// <para>
/// A TypeScript package or group is in the TypeScript space (<see cref="ITypeScriptSpaceKindAttribute"/>).
/// </para>
/// </summary>
public interface ITypeScriptGroupOrPackageAttribute : IEngineAttribute, ITypeScriptSpaceKindAttribute
{
    /// <summary>
    /// Gets the target TypeScript folder in the "ck-gen" folder of the target project that overrides the default path
    /// based on the decorated type namespace.
    /// </summary>
    string? TypeScriptFolder { get; }
}
