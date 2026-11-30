using CK.AppIdentity;
using CK.Core;

namespace CK.TypeScript;

/// <summary>
/// The "TypeScript" client feature: the "ck-gen" folder of the client is generated (its <see cref="TypeScriptClientConfiguration"/>).
/// A TypeScript framework ("NgApp", see <see cref="ITypeScriptFramework"/>) requires it; it requires no framework (a plain
/// TypeScript project).
/// <para>
/// At run time it carries what the engine computed for the client: its <see cref="ProjectPath"/>, its <see cref="TypeFilterName"/>
/// and its <see cref="Facts"/> (the facts of its TypeScript packages, contributed to the description of the client).
/// </para>
/// </summary>
[PartyClientFeature( "TypeScript", TypeActivation.Optional )]
public sealed class TypeScriptClientFeature : ClientFeature
{
    /// <summary>
    /// Initializes a new feature.
    /// </summary>
    /// <param name="client">The client.</param>
    /// <param name="configuration">The "Local:PartyClient:{Name}:TypeScript" configuration section.</param>
    /// <param name="model">The configuration model.</param>
    public TypeScriptClientFeature( PartyClient client, ImmutableConfigurationSection configuration, TypeScriptClientConfiguration model )
        : base( client, configuration )
    {
        Model = model;
        Facts = ClientApplicationFacts.Create( model.Facts );
    }

    /// <summary>
    /// Gets the configuration model of the feature.
    /// </summary>
    public TypeScriptClientConfiguration Model { get; }

    /// <summary>
    /// Gets the path of the target project of the client: relative to the host's project when it is under it, absolute
    /// otherwise (the engine writes it, "Clients/{Name}" when it is unknown).
    /// </summary>
    public NormalizedPath ProjectPath => Model.ProjectPath ?? $"Clients/{Client.Name}";

    /// <summary>
    /// Gets the name of the type set that the client exchanges with its host: "TypeScript{Name}" by default.
    /// </summary>
    public string TypeFilterName => Model.TypeFilterName ?? "TypeScript" + Client.Name;

    /// <summary>
    /// Gets the facts of the client: the union of the <c>[PartyClientFact]</c> of its selected TypeScript packages,
    /// computed by the engine.
    /// </summary>
    public ClientApplicationFacts Facts { get; }

    /// <summary>
    /// Contributes the <see cref="Facts"/> of the client.
    /// </summary>
    /// <param name="builder">The description of the client.</param>
    protected override void ContributeDescription( ClientDescriptionBuilder builder ) => builder.AddFacts( Facts );
}

/// <summary>
/// Creates the "TypeScript" feature of the clients that declare it. Its engine (<see cref="TypeScriptClientsAttribute"/>)
/// writes the values that the build computes for each client.
/// </summary>
[TypeScriptClients]
public sealed class TypeScriptClientFeatureDriver : ClientFeatureDriver<TypeScriptClientFeature, TypeScriptClientConfiguration>
{
    /// <inheritdoc />
    protected override TypeScriptClientFeature? Create( IActivityMonitor monitor, PartyClient client, ImmutableConfigurationSection configuration, TypeScriptClientConfiguration model )
    {
        return new TypeScriptClientFeature( client, configuration, model );
    }
}

/// <summary>
/// The engine of the TypeScript clients (CK.TypeScript.Engine): it burns the values that the build computes for each
/// client in the generated code (its <see cref="TypeScriptClientConfiguration.ProjectPath"/>, its
/// <see cref="TypeScriptClientConfiguration.Facts"/>) and writes the "$StObjGen/Clients.props" of the host (the client
/// applications that its publication builds).
/// </summary>
[System.AttributeUsage( System.AttributeTargets.Class, AllowMultiple = false, Inherited = false )]
public sealed class TypeScriptClientsAttribute : EngineAttribute
{
    /// <summary>
    /// Initializes a new <see cref="TypeScriptClientsAttribute"/>.
    /// </summary>
    public TypeScriptClientsAttribute()
        : base( "CK.Setup.TypeScriptClientsAttributeImpl, CK.TypeScript.Engine" )
    {
    }
}
