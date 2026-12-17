using CK.Core;
using CK.EmbeddedResources;
using System.Collections.Generic;

namespace CK.Setup;

/// <summary>
/// The TypeScript targets of an App while the engines of the client features complete them: a ReaDI builder of the
/// App, returned by the engine of the "TypeScript" client feature (<see cref="TypeScriptClientsAttributeImpl"/>).
/// Once closed, the checked targets are the <see cref="TypeScriptClients"/>.
/// </summary>
public sealed class TypeScriptTargets
{
    readonly List<TypeScriptTargetConfiguration> _targets;
    bool _closed;

    internal TypeScriptTargets( List<TypeScriptTargetConfiguration> targets )
    {
        _targets = targets;
    }

    /// <summary>
    /// Gets the targets: the clients of the root party of the App that have the "TypeScript" client feature.
    /// </summary>
    public IReadOnlyList<TypeScriptTargetConfiguration> Targets => _targets;

    /// <summary>
    /// Makes a target a client application served by its host (the engine of a web build, "NgApp").
    /// </summary>
    /// <param name="target">One of the <see cref="Targets"/>.</param>
    /// <param name="requestPath">The request path ("/" for the default client application).</param>
    /// <param name="devServerPort">The port of its dev server.</param>
    public void SetClientApplication( TypeScriptTargetConfiguration target, string requestPath, int? devServerPort )
    {
        Throw.CheckState( "The targets are closed.", !_closed );
        Throw.CheckArgument( _targets.Contains( target ) );
        Throw.CheckArgument( requestPath != null && requestPath.StartsWith( '/' ) );
        target.SetClientApplication( requestPath, devServerPort );
    }

    internal IReadOnlyList<TypeScriptTargetConfiguration> Close()
    {
        _closed = true;
        return _targets;
    }
}

/// <summary>
/// The checked TypeScript targets of an App (the closed <see cref="TypeScriptTargets"/>, with the type set of each
/// client), a product of the App.
/// </summary>
public sealed class TypeScriptClients
{
    internal TypeScriptClients( IReadOnlyList<TypeScriptGenContext> targets )
    {
        Targets = targets;
    }

    /// <summary>
    /// Gets the targets.
    /// </summary>
    public IReadOnlyList<TypeScriptGenContext> Targets { get; }
}

/// <summary>
/// The generated TypeScript code of a target, a product of the target: the container of the generated files, the
/// "&lt;Code&gt;" package of its resource space.
/// </summary>
public sealed class TypeScriptCode
{
    internal TypeScriptCode( IResourceContainer container )
    {
        Container = container;
    }

    /// <summary>
    /// Gets the container of the generated files.
    /// </summary>
    public IResourceContainer Container { get; }
}

/// <summary>
/// The TypeScript targets whose files are saved at the end of the run (the <c>Ending&lt;GenContext&gt;</c>, when nothing
/// failed): their "package.json", their yarn settings, their integration. A product of the <see cref="GenContext"/> that
/// the targets fill.
/// </summary>
public sealed class TypeScriptSaves
{
    internal readonly List<TypeScriptContext> _contexts = new List<TypeScriptContext>();
}
