using CK.Core;
using CK.Setup;
using CK.TypeCache;
using CK.TypeScript.CodeGen;
using System;

namespace CK.TypeScript.Engine;

/// <summary>
/// Base class of the implementations of the attributes that extend a TypeScript package (a child of its
/// <see cref="TypeScriptGroupOrPackageAttributeImpl"/>, declared after it on the package type): an engine handler called
/// once the resource space of the target is sorted, after its package (see <see cref="OnResPackageAvailable"/>).
/// <para>
/// The attribute is a <see cref="ChildEngineAttribute{T}"/> of <see cref="ITypeScriptGroupOrPackageAttribute"/>, and the
/// class of a specialization carries <c>[ReaDI]</c> (it is not inherited).
/// </para>
/// </summary>
/// <typeparam name="TAttr">The type of the attribute.</typeparam>
public abstract class TypeScriptGroupOrPackageAttributeImplExtension<TAttr> : ChildEngineAttributeImpl<ICachedType, TAttr, TypeScriptGroupOrPackageAttributeImpl>
    where TAttr : class, IEngineAttribute
{
    /// <summary>
    /// Gets the decorated type.
    /// </summary>
    public Type Type => DecoratedItem.Type;

    /// <summary>
    /// Checks that the class of this implementation carries <c>[ReaDI]</c>. Specializations call this base implementation
    /// first.
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <returns>True on success, false on error.</returns>
    protected override bool OnInitialized( IActivityMonitor monitor )
    {
        if( !GetType().IsDefined( typeof( ReaDIAttribute ), inherit: false ) )
        {
            monitor.Error( $"The TypeScript package extension '{GetType():N}' must carry [ReaDI] (it is not inherited): it would never be called." );
            return false;
        }
        return true;
    }

    /// <summary>
    /// Calls <see cref="OnResPackageAvailable"/> once the resource space of the target is sorted, after the package
    /// (nothing is done when the package is not in the space).
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="target">The TypeScript target.</param>
    /// <param name="context">The context of the target.</param>
    /// <param name="code">The TypeScript code of the target (this contributes to it).</param>
    /// <param name="spaceData">The sorted resource space.</param>
    /// <param name="package">The ResPackage of the package.</param>
    [ReaDI]
    public void GenerateCode( IActivityMonitor monitor,
                              TypeScriptGenContext target,
                              TypeScriptContext context,
                              TypeScriptRoot code,
                              ResSpaceData spaceData,
                              ResPackage? package = null )
    {
        if( package == null || !context.IsSelected( ParentImpl ) ) return;
        OnResPackageAvailable( monitor, context, ParentImpl, spaceData, package );
    }

    /// <summary>
    /// Called once the resource space of the target is sorted, after the package.
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="context">The TypeScript context.</param>
    /// <param name="tsPackage">The package implementation.</param>
    /// <param name="spaceData">The sorted resource space.</param>
    /// <param name="package">The ResPackage of the package.</param>
    /// <returns>Must return true on success, false on error (errors must be logged).</returns>
    protected abstract bool OnResPackageAvailable( IActivityMonitor monitor,
                                                   TypeScriptContext context,
                                                   TypeScriptGroupOrPackageAttributeImpl tsPackage,
                                                   ResSpaceData spaceData,
                                                   ResPackage package );
}
