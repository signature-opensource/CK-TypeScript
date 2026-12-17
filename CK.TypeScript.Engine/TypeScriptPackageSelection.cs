using CK.TypeCache;
using CK.TypeScript.Engine;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CK.Setup;

/// <summary>
/// The TypeScript packages selected for each TypeScript target of an App, a product of the App: the closure of the roots
/// of the client among the members of its type set (see <see cref="TypeScriptClientsAttributeImpl"/>).
/// </summary>
public sealed class TypeScriptPackageSelection
{
    readonly Dictionary<string, Target> _targets;

    /// <summary>
    /// The selection of a target.
    /// </summary>
    /// <param name="Packages">
    /// The selected packages, plus the packages that have no resources (they are always handled).
    /// </param>
    /// <param name="UnselectedPackages">
    /// The packages that have resources and are not selected: they are registered as optional packages in the resource
    /// space (that drops them but knows their resources).
    /// </param>
    /// <param name="Space">
    /// The TypeScript space of the App: its TypeScript packages and groups and the abstractions that they implement. This is
    /// the compatibility rule of the selection and of the resource space: a reference to another resource group (like an
    /// option or a party component) concerns another space, it is ignored.
    /// </param>
    public sealed record Target( IReadOnlyList<TypeScriptGroupOrPackageAttributeImpl> Packages,
                                 IReadOnlyList<TypeScriptGroupOrPackageAttributeImpl> UnselectedPackages,
                                 IReadOnlySet<ICachedType> Space );

    internal TypeScriptPackageSelection( Dictionary<string, Target> targets )
    {
        _targets = targets;
    }

    /// <summary>
    /// Gets the selection of a target.
    /// </summary>
    /// <param name="targetName">The target (client) name.</param>
    /// <returns>The selection of the target.</returns>
    public Target Get( string targetName ) => _targets[targetName];

    /// <summary>
    /// Gets the types of the selected TypeScript packages (and groups) of a target. Empty when it is unknown.
    /// </summary>
    /// <param name="targetName">The target (client) name.</param>
    /// <returns>The selected package types.</returns>
    public IReadOnlyList<Type> GetPackages( string targetName ) => _targets.TryGetValue( targetName, out var t )
                                                                    ? t.Packages.Select( p => p.DecoratedType ).ToArray()
                                                                    : [];
}
