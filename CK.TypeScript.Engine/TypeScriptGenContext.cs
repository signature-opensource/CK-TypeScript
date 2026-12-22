using CK.Engine.ReaDI;
using CK.TypeCache;
using System.Collections.Generic;

namespace CK.Setup;

/// <summary>
/// A TypeScript target of an App, a ReaDI scope: a client of the root party of the App that has the "TypeScript" client
/// feature. It contains the members of the type set of the client and the types of the App that are not packages: the
/// set of a client has its packages (and its written types), it uses the services of its App, whose engines run for it.
/// </summary>
public sealed class TypeScriptGenContext : IReaDIScope<AppGenContext>
{
    readonly IReadOnlySet<ICachedType> _members;

    internal TypeScriptGenContext( AppGenContext app, TypeScriptTargetConfiguration configuration, TypeSetConfiguration clientSet, IReadOnlySet<ICachedType> members )
    {
        App = app;
        Configuration = configuration;
        ClientSet = clientSet;
        _members = members;
    }

    /// <summary>
    /// Gets the App.
    /// </summary>
    public AppGenContext App { get; }

    /// <summary>
    /// Gets the configuration of this target.
    /// </summary>
    public TypeScriptTargetConfiguration Configuration { get; }

    /// <summary>
    /// Gets the configuration of the type set of the client (its listed types are the roots of the client).
    /// </summary>
    public TypeSetConfiguration ClientSet { get; }

    /// <summary>
    /// Gets the members of the type set of the client.
    /// </summary>
    public IReadOnlySet<ICachedType> Members => _members;

    /// <inheritdoc />
    public bool Contains( ICachedType type ) => _members.Contains( type )
                                                || (!IsPackage( type.Type ) && App.Group.ConfiguredTypes.AllTypes.Contains( type ));

    // A package (a concrete IResourceGroup) is in the scope only when it is a member of the client's set.
    static bool IsPackage( System.Type t ) => t.IsClass && !t.IsAbstract && typeof( CK.Core.IResourceGroup ).IsAssignableFrom( t );

    /// <inheritdoc />
    public override string ToString() => $"TypeScript client '{Configuration.Name}' of {App}";
}
