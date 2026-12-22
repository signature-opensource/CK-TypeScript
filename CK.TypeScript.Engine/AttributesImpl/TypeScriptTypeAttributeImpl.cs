using CK.Setup;
using CK.TypeCache;
using System;

namespace CK.TypeScript.Engine;

/// <summary>
/// Implementation class of the <see cref="TypeScriptTypeAttribute"/>: a declaration, not an engine handler.
/// This is not a <see cref="ITSCodeGeneratorType"/>: it just captures the
/// optional configuration of TypeScript code generation (<see cref="TypeScriptTypeAttribute.FileName"/>,
/// <see cref="TypeScriptTypeAttribute.Folder"/>, etc.). The <see cref="TypeScriptInitializer"/> reads it from the type
/// cache for the types of the App (a Poco type travels by the frontier of a client, not by its type set).
/// </summary>
/// <remarks>
/// This class can be specialized, typically to implement a ITSCodeGeneratorType.
/// </remarks>
public class TypeScriptTypeAttributeImpl : EngineAttributeImpl<ICachedType, TypeScriptTypeAttribute>
{
    /// <summary>
    /// Gets the decorated type.
    /// </summary>
    public Type Type => DecoratedItem.Type;
}
