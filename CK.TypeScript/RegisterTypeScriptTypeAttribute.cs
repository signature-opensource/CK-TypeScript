using CK.Core;
using System;

namespace CK.TypeScript;

/// <summary>
/// Registers a type that the code of a TypeScript package needs (a command that it sends, an enum that it displays...)
/// as a TypeScript type of the targets that select the package, with its TypeScript settings.
/// <para>
/// This is an <see cref="AlsoRegisterTypeAttribute{T}"/>: <typeparamref name="T"/> comes with the decorated type in
/// every type set, and a Poco compliant <typeparamref name="T"/> is a Poco type of the App. Its TypeScript settings
/// apply on a TypeScript package only: elsewhere, it is a plain [AlsoRegisterType].
/// </para>
/// </summary>
/// <typeparam name="T">The type to register.</typeparam>
public sealed class RegisterTypeScriptTypeAttribute<T> : AlsoRegisterTypeAttribute<T>, ITypeScriptTypeDecorationAttribute
{
    TypeScriptTypeDecorationImpl _impl;

    /// <summary>
    /// Gets the type to register (<typeparamref name="T"/>).
    /// </summary>
    public Type Type => typeof( T );

    /// <inheritdoc />
    public string? Folder
    {
        get => _impl.Folder;
        set => _impl.Folder = value;
    }

    /// <inheritdoc />
    public string? FileName
    {
        get => _impl.FileName;
        set => _impl.FileName = value;
    }

    /// <inheritdoc />
    public string? TypeName
    {
        get => _impl.TypeName;
        set => _impl.TypeName = value;
    }

    /// <inheritdoc />
    public Type? SameFolderAs
    {
        get => _impl.SameFolderAs;
        set => _impl.SameFolderAs = value;
    }

    /// <inheritdoc />
    public Type? SameFileAs
    {
        get => _impl.SameFileAs;
        set => _impl.SameFileAs = value;
    }

}
