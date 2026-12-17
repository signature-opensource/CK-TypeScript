using CK.Core;
using CK.TypeScript;
using System;
using System.Linq;

[assembly: CK.Setup.AppBuilderContributor( typeof( CK.Setup.TypeScriptAppBuilderContributor ) )]

namespace CK.Setup;

/// <summary>
/// Checks the clients declared by the parties of the Apps ("ckonf.jsonc") that have the "TypeScript" client feature
/// (<see cref="TypeScriptClientFeature"/>): the TypeScript engine reads them (each one is a TypeScript target of its App,
/// see <see cref="TypeScriptClientsAttributeImpl"/>).
/// <list type="bullet">
///   <item>"TypeScript" is the build feature of the client: a client has one build feature.</item>
///   <item>The values that the engine writes (<see cref="TypeScriptClientConfiguration.ProjectPath"/>,
///   <see cref="TypeScriptClientConfiguration.Facts"/>) can't be configured.</item>
///   <item>The "Types" and "ExcludedTypes" of the client are its type set: the TypeScript engine reads the computed set
///   (its TypeScript packages, the Pocos it lists). The TypeScript settings of its types are the
///   <see cref="TypeScriptClientConfiguration.Types"/> of the model.</item>
/// </list>
/// A package that brings a TypeScript framework ("NgApp") requires the "TypeScript" feature (see
/// <see cref="HasTypeScript(PartyClientAppBuilderContributor.DeclaredClient)"/>).
/// </summary>
public sealed class TypeScriptAppBuilderContributor : IAppBuilderContributor
{
    /// <summary>
    /// The name of the client feature: "TypeScript".
    /// </summary>
    public const string FeatureName = "TypeScript";

    readonly PartyClientAppBuilderContributor _clients;

    /// <summary>
    /// Initializes a new contributor.
    /// </summary>
    /// <param name="clients">The declared clients of the parties.</param>
    public TypeScriptAppBuilderContributor( PartyClientAppBuilderContributor clients )
    {
        _clients = clients;
    }

    /// <summary>
    /// Gets whether a client has the "TypeScript" feature (true or its section; false turns it off).
    /// </summary>
    /// <param name="client">The client.</param>
    /// <returns>True when the client has the "TypeScript" feature.</returns>
    public static bool HasTypeScript( PartyClientAppBuilderContributor.DeclaredClient client )
    {
        return client.Features.TryGetValue( FeatureName, out var f ) && !string.Equals( f.Value, "false", StringComparison.OrdinalIgnoreCase );
    }

    /// <inheritdoc />
    public bool Contribute( IActivityMonitor monitor, AppBuilderContext context )
    {
        bool success = true;
        foreach( var c in _clients.Clients.Where( HasTypeScript ) )
        {
            if( !c.SetHandled( FeatureName ) )
            {
                monitor.Error( $"The {c} has two build features: '{c.BuildFeature}' and '{FeatureName}'." );
                success = false;
                continue;
            }
            var section = c.Features[FeatureName];
            // What the engine writes can't be configured.
            foreach( var engineKey in new[] { nameof( TypeScriptClientConfiguration.ProjectPath ), nameof( TypeScriptClientConfiguration.Facts ) } )
            {
                if( section.TryGetSection( engineKey ) is { } k )
                {
                    monitor.Error( $"\"{k.Path}\" can't be configured: the engine computes it." );
                    success = false;
                }
            }
        }
        return success;
    }

    /// <inheritdoc />
    public bool OnContributed( IActivityMonitor monitor, AppBuilderContext context ) => true;
}
