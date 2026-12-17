using CK.Core;
using CK.Setup;
using CK.TypeScript.Engine;
using System;
using System.Runtime.CompilerServices;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

namespace CK.TypeScript.Tests;

// A specialized package whose implementation doesn't carry [ReaDI]: an error.
public sealed class WithoutReaDIPackageAttribute : TypeScriptPackageAttribute
{
    public WithoutReaDIPackageAttribute( [CallerFilePath] string? callerFilePath = null )
        : base( "CK.TypeScript.Tests.WithoutReaDIPackageAttributeImpl, CK.TypeScript.Tests", callerFilePath )
    {
    }
}

public class WithoutReaDIPackageAttributeImpl : TypeScriptGroupOrPackageAttributeImpl
{
}

// An extension whose implementation doesn't carry [ReaDI]: an error.
[AttributeUsage( AttributeTargets.Class, AllowMultiple = false, Inherited = false )]
public sealed class WithoutReaDIExtensionAttribute : ChildEngineAttribute<ITypeScriptGroupOrPackageAttribute>
{
    public WithoutReaDIExtensionAttribute()
        : base( "CK.TypeScript.Tests.WithoutReaDIExtensionAttributeImpl, CK.TypeScript.Tests" )
    {
    }
}

public sealed class WithoutReaDIExtensionAttributeImpl : TypeScriptGroupOrPackageAttributeImplExtension<WithoutReaDIExtensionAttribute>
{
    protected override bool OnResPackageAvailable( IActivityMonitor monitor,
                                                   TypeScriptContext context,
                                                   TypeScriptGroupOrPackageAttributeImpl tsPackage,
                                                   ResSpaceData spaceData,
                                                   ResPackage package ) => true;
}
