using CK.Core;
using CK.Setup;
using System;

namespace CK.TypeScript.Engine;

/// <summary>
/// Implements <see cref="AppStyleImportAttribute"/>.
/// </summary>
[ReaDI]
public partial class AppStyleImportAttributeImpl : TypeScriptGroupOrPackageAttributeImplExtension<AppStyleImportAttribute>
{
    /// <inheritdoc/>
    protected override bool OnResPackageAvailable( IActivityMonitor monitor,
                                                   TypeScriptContext context,
                                                   TypeScriptGroupOrPackageAttributeImpl tsPackage,
                                                   ResSpaceData spaceData,
                                                   ResPackage package )
    {
        context.AddAppStyle( Attribute.AfterContent
                                ? package.AfterResources.Index
                                : package.Resources.Index,
                             Attribute.ImportPath );
        return true;
    }
}



