using CK.TypeScript;
using System.Collections.Generic;

namespace CK.Setup;

/// <summary>
/// Captures the optional TypeScriptAttribute, type generators and/or IPocoType for a configured type.
/// </summary>
public readonly struct RegisteredType
{
    internal RegisteredType( IReadOnlyList<ITSCodeGeneratorType>? generators,
                             IPocoType? pocoType,
                             TypeScriptTypeAttribute? attr )
    {
        Generators = generators;
        PocoType = pocoType;
        Attribute = attr;
    }

    /// <summary>
    /// Gets the attribute that configures the TSType: its <see cref="TypeScriptTypeAttribute"/>, or the settings of the
    /// <see cref="RegisterTypeScriptTypeAttribute{T}"/> that registers it. This is null if the type has neither (only
    /// attributes that implement <see cref="ITSCodeGeneratorType"/> type specific generators, or a registration without
    /// settings).
    /// </summary>
    public readonly TypeScriptTypeAttribute? Attribute;

    /// <summary>
    /// Optional list of <see cref="ITSCodeGeneratorType"/> type specific generators.
    /// </summary>
    public readonly IReadOnlyList<ITSCodeGeneratorType>? Generators;

    /// <summary>
    /// Gets the IPocoType if the type is an exchangeable Poco type.
    /// </summary>
    public readonly IPocoType? PocoType;
}
