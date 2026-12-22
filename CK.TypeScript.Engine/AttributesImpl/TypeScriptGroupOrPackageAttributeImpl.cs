using CK.Core;
using CK.Setup;
using CK.TypeCache;
using CK.TypeScript.CodeGen;
using System;
using System.Linq;

namespace CK.TypeScript.Engine;

/// <summary>
/// Implementation class of the <see cref="TypeScriptPackageAttribute"/> and <see cref="TypeScriptGroupAttribute"/>: the
/// engine handler of a TypeScript package, called in the TypeScript targets (<see cref="TypeScriptGenContext"/>) that
/// contain it.
/// <list type="bullet">
///   <item><see cref="RegisterPackage"/> registers a selected package in the resource space of the target.</item>
///   <item><see cref="GenerateCode"/> is called in the order of the resource space, once it is sorted.</item>
/// </list>
/// <para>
/// This must be used as the base class of specialized TypeScriptGroup/PackageAttribute implementations: they override
/// <see cref="OnCreateResPackageDescriptor"/> and <see cref="OnResPackageAvailable"/>, and their class carries
/// <c>[ReaDI]</c> (it is not inherited). The attributes that extend a package are child implementations
/// (see <see cref="TypeScriptGroupOrPackageAttributeImplExtension{TAttr}"/>).
/// </para>
/// </summary>
[ReaDI]
public class TypeScriptGroupOrPackageAttributeImpl : EngineAttributeImpl<ICachedType, ITypeScriptGroupOrPackageAttribute>
{
    NormalizedPath _typeScriptFolder;

    /// <summary>
    /// Gets the folder of this package. Defaults to the namespace of the decorated type unless
    /// specified by <see cref="ITypeScriptGroupOrPackageAttribute.TypeScriptFolder"/>.
    /// </summary>
    public NormalizedPath TypeScriptFolder => _typeScriptFolder;

    /// <summary>
    /// Enables specializations to specify the <see cref="TypeScriptFolder"/> (from their <see cref="OnInitialized(IActivityMonitor)"/>).
    /// </summary>
    /// <param name="folder">The new folder.</param>
    protected void SetTypeScriptFolder( NormalizedPath folder ) => _typeScriptFolder = folder;

    /// <summary>
    /// Gets whether this is <see cref="IResourceGroup"/> rather than a <see cref="IResourcePackage"/>.
    /// </summary>
    public bool IsGroup => Attribute is TypeScriptGroupAttribute;

    /// <summary>
    /// Gets the decorated type.
    /// </summary>
    public Type DecoratedType => DecoratedItem.Type;

    /// <summary>
    /// Gets whether this group or package has a ResPackage in the resource space. Defaults to true.
    /// <para>
    /// When false, <see cref="RegisterPackage"/> does nothing and this is not a candidate of the package selection: it is
    /// always handled by the <see cref="TypeScriptContext"/>.
    /// </para>
    /// </summary>
    public virtual bool HasResPackage => true;

    /// <summary>
    /// Initializes the <see cref="TypeScriptFolder"/> and checks the decorated type. Specializations call this base
    /// implementation first.
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <returns>True on success, false on error.</returns>
    protected override bool OnInitialized( IActivityMonitor monitor )
    {
        bool success = true;
        var type = DecoratedType;
        // [ReaDI] is not inherited: a specialization without it would never be called.
        if( !GetType().IsDefined( typeof( ReaDIAttribute ), inherit: false ) )
        {
            monitor.Error( $"The TypeScript package implementation '{GetType():N}' must carry [ReaDI] (it is not inherited): its package would never be registered." );
            success = false;
        }
        string attrTypeName = IsGroup ? "Group" : "Package";
        if( !(IsGroup ? typeof( TypeScriptGroup ) : typeof( TypeScriptPackage )).IsAssignableFrom( type ) )
        {
            monitor.Error( $"[TypeScript{attrTypeName}] can only decorate a TypeScript{attrTypeName}: '{type:N}' is not a TypeScript{attrTypeName}." );
            success = false;
        }
        // Initializes TypeScriptFolder.
        Throw.DebugAssert( type.Namespace != null );
        var folder = Attribute.TypeScriptFolder;
        if( string.IsNullOrWhiteSpace( folder ) )
        {
            _typeScriptFolder = type.Namespace.Replace( '.', '/' );
        }
        else
        {
            _typeScriptFolder = new NormalizedPath( folder );
            if( _typeScriptFolder.IsRooted )
            {
                monitor.Warn( $"[TypeScript{attrTypeName}] on '{type:C}': TypeScriptFolder is rooted, this is useless and removed." );
                _typeScriptFolder = _typeScriptFolder.With( NormalizedPathRootKind.None );
            }
        }
        return success;
    }

    internal bool HandleRegisterTypeScriptTypeAttributes( IActivityMonitor monitor, ITypeScriptContextInitializer initializer )
    {
        bool success = true;
        // Handle the [RegisterTypeScriptType<T>] (its Poco side is handled by the Poco engine: it is an [AlsoRegisterType<T>]).
        bool overrideError = false;
        foreach( var a in DecoratedItem.RawAttributes )
        {
            if( a is not ITypeScriptTypeDecorationAttribute r
                || a.GetType() is not { IsGenericType: true } aType
                || aType.GetGenericTypeDefinition() != typeof( RegisterTypeScriptTypeAttribute<> ) )
            {
                continue;
            }
            var registered = aType.GetGenericArguments()[0];
            success &= initializer.EnsureRegister( monitor, registered, mustBePocoType: false, attr =>
            {
                // A Register cannot override: a setting that it sets must be the current one (without settings, it keeps
                // the current configuration).
                if( attr != null )
                {
                    if( (r.TypeName != null && r.TypeName != attr.TypeName)
                        || (r.FileName != null && r.FileName != attr.FileName)
                        || (r.Folder != null && r.Folder != attr.Folder)
                        || (r.SameFileAs != null && r.SameFileAs != attr.SameFileAs)
                        || (r.SameFolderAs != null && r.SameFolderAs != attr.SameFolderAs) )
                    {
                        monitor.Error( $"[RegisterTypeScriptType] on '{DecoratedType:N}' overrides current '{registered:C}' configuration." );
                        overrideError = true;
                    }
                    return attr;
                }
                return new TypeScriptTypeAttribute( r );
            } );
        }
        return success && !overrideError;
    }

    /// <summary>
    /// Registers this package in the resource space of the target when it is selected (the packages that are not
    /// selected are registered as optional ones by the <see cref="TypeScriptContext"/>), then calls
    /// <see cref="OnCreateResPackageDescriptor"/>.
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="target">The TypeScript target.</param>
    /// <param name="context">The context of the target.</param>
    /// <param name="space">The configuration of the resource space of the target.</param>
    [ReaDI]
    public void RegisterPackage( IActivityMonitor monitor,
                                 TypeScriptGenContext target,
                                 TypeScriptContext context,
                                 ResSpaceConfiguration space )
    {
        if( !HasResPackage || !context.IsSelected( this ) ) return;
        // This package is selected by the configuration: it is registered as a required one.
        var d = space.RegisterPackage( monitor, DecoratedItem, _typeScriptFolder, isOptional: false );
        if( d == null ) return;
        d.IsGroup = IsGroup;
        OnCreateResPackageDescriptor( monitor, context, space, d );
    }

    /// <summary>
    /// Called by <see cref="RegisterPackage"/> once the package is registered. Does nothing by default.
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="context">The context.</param>
    /// <param name="spaceBuilder">The resource space builder.</param>
    /// <param name="d">The package descriptor for this package.</param>
    /// <returns>True on success, false on error.</returns>
    protected virtual bool OnCreateResPackageDescriptor( IActivityMonitor monitor,
                                                         TypeScriptContext context,
                                                         ResSpaceConfiguration spaceBuilder,
                                                         ResPackageDescriptor d )
    {
        return true;
    }

    /// <summary>
    /// Generates the code of this package once the resource space is sorted, in the order of the space: calls
    /// <see cref="OnResPackageAvailable"/>. Nothing is done for a package that is not in the space (not selected, or
    /// without ResPackage). The extensions of this package are called after it.
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="target">The TypeScript target.</param>
    /// <param name="context">The context of the target.</param>
    /// <param name="code">The TypeScript code of the target (this contributes to it).</param>
    /// <param name="spaceData">The sorted resource space.</param>
    /// <param name="package">The ResPackage of this package.</param>
    [ReaDI]
    public void GenerateCode( IActivityMonitor monitor,
                              TypeScriptGenContext target,
                              TypeScriptContext context,
                              TypeScriptRoot code,
                              ResSpaceData spaceData,
                              ResPackage? package = null )
    {
        if( package == null || !context.IsSelected( this ) ) return;
        OnResPackageAvailable( monitor, context, spaceData, package );
    }

    /// <summary>
    /// Handles the "index.ts" barrel file if it exists. Specializations call this base implementation.
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="context">The context.</param>
    /// <param name="spaceData">The sorted resource space.</param>
    /// <param name="package">The associated ResPackage.</param>
    /// <returns>True on success, false on error. Errors must be logged.</returns>
    protected virtual bool OnResPackageAvailable( IActivityMonitor monitor,
                                                  TypeScriptContext context,
                                                  ResSpaceData spaceData,
                                                  ResPackage package )
    {
        // Handles barrel.
        if( spaceData.RemoveCodeHandledResource( package, "index.ts", out var barrel ) )
        {
            var targetPath = _typeScriptFolder.AppendPart( "index.ts" );
            context.Root.Root.FindOrCreateResourceFile( barrel, targetPath );
            monitor.Trace( $"Manual barrel '{targetPath}' is moved to the <Code> container." );
        }
        return true;
    }
}
