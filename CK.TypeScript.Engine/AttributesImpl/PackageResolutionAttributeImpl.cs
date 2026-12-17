using CK.Core;
using CK.Setup;
using System;

namespace CK.TypeScript.Engine;

/// <summary>
/// Implements <see cref="PackageResolutionAttribute"/>: checks the declaration and registers it in the <see cref="TypeScriptContext"/>.
/// </summary>
[ReaDI]
public sealed class PackageResolutionAttributeImpl : TypeScriptGroupOrPackageAttributeImplExtension<PackageResolutionAttribute>
{
    /// <inheritdoc/>
    protected override bool OnResPackageAvailable( IActivityMonitor monitor,
                                                   TypeScriptContext context,
                                                   TypeScriptGroupOrPackageAttributeImpl tsPackage,
                                                   ResSpaceData spaceData,
                                                   ResPackage package )
    {
        var a = Attribute;
        if( string.IsNullOrWhiteSpace( a.Pattern ) || string.IsNullOrWhiteSpace( a.Version ) )
        {
            monitor.Error( $"[PackageResolution( \"{a.Pattern}\", \"{a.Version}\" )] on '{Type:N}': the pattern and the version must not be empty." );
            return false;
        }
        context.AddPackageResolution( package.Resources.Index, a, Type.ToCSharpName() );
        return true;
    }
}
