using CK.Core;

namespace CK.TypeScript;

/// <summary>
/// The space kind of the TypeScript client feature (<see cref="TypeScriptClientFeature"/>): the types that a TypeScript
/// client chooses. The TypeScript packages and groups are in it (<see cref="ITypeScriptGroupOrPackageAttribute"/> extends
/// it). A space kind that extends it (the Angular one) is in it too: its types are TypeScript types.
/// <para>
/// A type of this space that strongly includes a type of another space must be in that space too (see
/// <see cref="ISpaceKindAttribute"/>): a TypeScript package that requires an Angular package is an Angular package.
/// </para>
/// </summary>
public interface ITypeScriptSpaceKindAttribute : ISpaceKindAttribute
{
}
