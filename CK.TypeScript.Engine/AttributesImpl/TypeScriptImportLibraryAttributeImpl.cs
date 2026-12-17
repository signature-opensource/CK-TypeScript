using CK.Core;
using CK.Setup;
using CK.TypeCache;
using CK.TypeScript.CodeGen;

namespace CK.TypeScript.Engine;

/// <summary>
/// Registers the TypeScript library in the TypeScriptContext's LibraryManager: an engine handler that adds itself as a
/// global generator of the TypeScript targets that contain its decorated type (but not when the decorated type is a
/// package that the target doesn't select: an unselected package doesn't import its libraries).
/// </summary>
[ReaDI]
public sealed class TypeScriptImportLibraryAttributeImpl : EngineAttributeImpl<ICachedType, TypeScriptImportLibraryAttribute>, ITSCodeGenerator
{
    /// <summary>
    /// Adds this generator to the global generators of the target.
    /// </summary>
    /// <param name="target">The TypeScript target.</param>
    /// <param name="initializer">The initializer of the target.</param>
    [ReaDI]
    public void AddGenerator( TypeScriptGenContext target, TypeScriptInitializer initializer )
    {
        if( !initializer.IsUnselectedPackage( DecoratedItem ) )
        {
            initializer.AddGlobalGenerator( this );
        }
    }

    bool ITSCodeGenerator.StartCodeGeneration( IActivityMonitor monitor, TypeScriptContext context )
    {
        var attr = Attribute;
        var lib = context.Root.LibraryManager.RegisterLibrary( monitor,
                                                               attr.Name,
                                                               attr.Version,
                                                               (CK.TypeScript.CodeGen.DependencyKind)attr.DependencyKind,
                                                               definitionSource: DecoratedItem.Type.ToCSharpName() );
        if( lib == null ) return false;
        lib.IsUsed = true;
        lib.EsmInJsFiles = attr.EsmInJsFiles;
        return true;
    }

    bool ITSCodeGenerator.OnResolveObjectKey( IActivityMonitor monitor, TypeScriptContext context, RequireTSFromObjectEventArgs e ) => true;

    bool ITSCodeGenerator.OnResolveType( IActivityMonitor monitor, TypeScriptContext context, RequireTSFromTypeEventArgs builder ) => true;
}
