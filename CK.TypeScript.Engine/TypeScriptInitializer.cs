using CK.Core;
using CK.TypeCache;
using CK.TypeScript;
using CK.TypeScript.Engine;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CK.Setup;

/// <summary>
/// The initialization of a TypeScript target, a ReaDI builder of the target (<see cref="TypeScriptGenContext"/>): the
/// types to generate and the global TypeScript generators. The engines of the target add their generators to it (see
/// <see cref="AddGlobalGenerator(ITSCodeGenerator)"/>), then it is closed and the <see cref="TypeScriptContext"/> of the
/// target is created.
/// </summary>
public sealed class TypeScriptInitializer : ITypeScriptContextInitializer
{
    readonly TypeScriptGenContext _target;
    readonly Dictionary<Type, RegisteredType> _regTypes;
    readonly List<ITSCodeGenerator> _globals;
    readonly IPocoTypeSet _allExchangeableSet;
    readonly PocoSerializationLayer? _serializationLayer;
    readonly TypeScriptIntegrationContext? _integrationContext;
    readonly IReadOnlyList<TypeScriptGroupOrPackageAttributeImpl> _packages;
    readonly IReadOnlyList<TypeScriptGroupOrPackageAttributeImpl> _unselectedPackages;
    readonly IReadOnlySet<ICachedType> _space;
    bool _closed;

    TypeScriptInitializer( TypeScriptGenContext target,
                           Dictionary<Type, RegisteredType> regTypes,
                           IPocoTypeSet allExchangeableSet,
                           PocoSerializationLayer? serializationLayer,
                           TypeScriptIntegrationContext? integrationContext,
                           IReadOnlyList<TypeScriptGroupOrPackageAttributeImpl> packages,
                           IReadOnlyList<TypeScriptGroupOrPackageAttributeImpl> unselectedPackages,
                           IReadOnlySet<ICachedType> space )
    {
        _target = target;
        _regTypes = regTypes;
        _globals = new List<ITSCodeGenerator>();
        _allExchangeableSet = allExchangeableSet;
        _serializationLayer = serializationLayer;
        _integrationContext = integrationContext;
        _packages = packages;
        _unselectedPackages = unselectedPackages;
        _space = space;
    }

    /// <summary>
    /// Gets the target.
    /// </summary>
    public TypeScriptGenContext Target => _target;

    /// <inheritdoc />
    public TypeScriptTargetConfiguration Configuration => _target.Configuration;

    /// <inheritdoc />
    public IReadOnlyDictionary<Type, RegisteredType> RegisteredTypes => _regTypes;

    /// <inheritdoc />
    public IPocoTypeSystem PocoTypeSystem => _allExchangeableSet.TypeSystem;

    /// <inheritdoc />
    public IPocoTypeSet AllExchangeableSet => _allExchangeableSet;

    /// <inheritdoc />
    public PocoSerializationLayer? SerializationLayer => _serializationLayer;

    /// <inheritdoc />
    public TypeScriptIntegrationContext? IntegrationContext => _integrationContext;

    /// <inheritdoc />
    public IReadOnlyList<TypeScriptGroupOrPackageAttributeImpl> Packages => _packages;

    /// <summary>
    /// Gets the packages that are not selected and have a ResPackage: they are registered as optional packages in the
    /// resource space, without their specific handling.
    /// </summary>
    public IReadOnlyList<TypeScriptGroupOrPackageAttributeImpl> UnselectedPackages => _unselectedPackages;

    /// <summary>
    /// Gets the TypeScript space of the App (see <see cref="TypeScriptPackageSelection.Target.Space"/>).
    /// </summary>
    internal IReadOnlySet<ICachedType> Space => _space;

    /// <summary>
    /// Gets the global TypeScript generators.
    /// </summary>
    public IReadOnlyList<ITSCodeGenerator> GlobalCodeGenerators => _globals;

    /// <summary>
    /// Adds a global generator: the engine of a target adds its own one (it can register types with
    /// <see cref="EnsureRegister(IActivityMonitor, Type, bool, Func{TypeScriptTypeAttribute?, TypeScriptTypeAttribute?}?)"/>).
    /// </summary>
    /// <param name="generator">The generator to add.</param>
    public void AddGlobalGenerator( ITSCodeGenerator generator )
    {
        Throw.CheckNotNullArgument( generator );
        Throw.CheckState( "The initializer is closed.", !_closed );
        _globals.Add( generator );
    }

    /// <inheritdoc />
    public bool EnsureRegister( IActivityMonitor monitor,
                                Type t,
                                bool mustBePocoType,
                                Func<TypeScriptTypeAttribute?, TypeScriptTypeAttribute?>? attributeConfigurator = null )
    {
        Throw.CheckState( "The initializer is closed.", !_closed );
        // If the type is already registered, applies the attributeConfigurator and updates the registration.
        if( _regTypes.TryGetValue( t, out RegisteredType regType ) )
        {
            if( attributeConfigurator != null )
            {
                var a = attributeConfigurator?.Invoke( regType.Attribute );
                if( a != regType.Attribute )
                {
                    _regTypes[t] = new RegisteredType( regType.Generators, regType.PocoType, a );
                }
            }
            return true;
        }
        // Not yet registered: checks its IPoco status.
        var pocoType = CheckPocoType( monitor, _allExchangeableSet, t, out bool isPocoType );
        if( mustBePocoType && pocoType == null )
        {
            if( isPocoType )
            {
                monitor.Error( $"Type '{t:C}' is a Poco but is not exchangeable. It cannot be registered in TypeScript." );
            }
            else
            {
                monitor.Error( $"Type '{t:C}' is not a registered Poco. It cannot be registered in TypeScript." );
            }
            return false;
        }
        var attr = attributeConfigurator?.Invoke( null );
        _regTypes.Add( t, new RegisteredType( Array.Empty<ITSCodeGeneratorType>(), pocoType, attr ) );
        return true;
    }

    /// <summary>
    /// Closes this initializer: computes the set of the Poco compliant types that must be handled in TypeScript from
    /// <see cref="IPocoTypeSetManager.EmptyExchangeable"/> and the registered types (an allow list).
    /// </summary>
    /// <param name="monitor">The monitor.</param>
    /// <returns>The TypeScript exchangeable set.</returns>
    internal IPocoTypeSet Close( IActivityMonitor monitor )
    {
        _closed = true;
        IPocoTypeSystem typeSystem = _allExchangeableSet.TypeSystem;
        var emptyExchangeableSet = typeSystem.SetManager.EmptyExchangeable;
        // We exclude the FormattedString structs and the MCString and CodeString reference types
        // because there are no TypeScript implementation for them (at least for now), only the SimpleUserMessage
        // (that will be handled as any other named record) is TypeScript compliant.
        //
        // The UserMessage is accepted: we map it to the SimpleUserMessage type.
        if( Configuration.TypeFilterName != "None" )
        {
            var include = _regTypes.Values.Select( r => r.PocoType ).Where( p => p != null );
            var exclude = (new[] { typeSystem.FindByType( typeof( FormattedString ) ),
                                   typeSystem.FindByType( typeof( MCString ) ),
                                   typeSystem.FindByType( typeof( CodeString ) ),
                                }).Where( t => t != null );
            var tsExchangeable = emptyExchangeableSet.IncludeAndExclude( include!, exclude! );
            monitor.Info( $"Registered {tsExchangeable.NonNullableTypes.Count} exchangeable Poco types (out of {_regTypes.Count} types to register)." );
            return tsExchangeable;
        }
        monitor.Info( $"No exchangeable Poco types will be considered because TypeFilterName is \"None\"." );
        return emptyExchangeableSet;
    }

    /// <summary>
    /// Creates the initializer of a target: the registered types (from the configuration, the client's type set and the
    /// attributes), the selected packages, the integration context and the legacy global generators (the
    /// <see cref="ITSCodeGeneratorFactory"/> of the types). Null on error.
    /// </summary>
    internal static TypeScriptInitializer? Create( IActivityMonitor monitor,
                                                   TypeScriptGenContext target,
                                                   IPocoTypeSet allExchangeableSet,
                                                   PocoSerializationLayer? serializationLayer,
                                                   IEnumerable<ITypeAttributesCache> attributes,
                                                   TypeScriptPackageSelection.Target selection )
    {
        var configuration = target.Configuration;
        var typeCache = target.App.Group.TypeCache;
        if( BuildRegTypesFromConfiguration( monitor, configuration, target.ClientSet, allExchangeableSet, out var regTypes )
            && BuildRegTypesFromAttributesAndDiscoverGenerators( monitor,
                                                                 regTypes,
                                                                 // The types that the client's set excludes are ignored. The generated
                                                                 // (dynamic) types implement the members: they are kept.
                                                                 attributes.Where( a => a.Type.Assembly.IsDynamic || target.Contains( typeCache.Get( a.Type ) ) ),
                                                                 allExchangeableSet,
                                                                 out var globalFactories )
            && ApplySelection( monitor, target, allExchangeableSet, regTypes, selection, globalFactories )
            && InitializeIntegrationContext( monitor, configuration, out var integrationContext ) )
        {
            var i = new TypeScriptInitializer( target,
                                               regTypes,
                                               allExchangeableSet,
                                               serializationLayer,
                                               integrationContext,
                                               selection.Packages,
                                               selection.UnselectedPackages,
                                               selection.Space );
            return i.InitializeGlobalGeneratorsAndPackages( monitor, globalFactories ) ? i : null;
        }
        return null;
    }

    // Step 1.
    static bool BuildRegTypesFromConfiguration( IActivityMonitor monitor,
                                                TypeScriptTargetConfiguration configuration,
                                                TypeSetConfiguration clientSet,
                                                IPocoTypeSet allExchangeableSet,
                                                out Dictionary<Type, RegisteredType> registeredTypes )
    {
        registeredTypes = new Dictionary<Type, RegisteredType>();
        using( monitor.OpenInfo( $"Building TypeScriptAttribute for {configuration.Types.Count + configuration.GlobTypes.Count} Type configurations." ) )
        {
            bool success = true;
            foreach( var (type, attr) in configuration.Types )
            {
                // If the configured type is a PocoType, then it MUST belong to the exchangeable set of types.
                // If the configured type is a not a PocoType, we consider it as a simple C# type (that must
                // eventually be handled by a TypeScript code generator).
                var pocoType = allExchangeableSet.TypeSystem.FindByType( type );
                if( pocoType != null )
                {
                    pocoType = pocoType.NonNullable;
                    if( !allExchangeableSet.Contains( pocoType ) )
                    {
                        // If it is a IPocoType, then it must be exchangeable.
                        // This is an error since it appears in the configuration.
                        monitor.Error( $"Registered Poco type '{pocoType}' is not exchangeable." );
                        success = false;
                    }
                }
                if( success )
                {
                    registeredTypes.Add( type, new RegisteredType( null, pocoType, attr ) );
                }
            }
            // The exchangeable Pocos listed by the type set of the client are registered (the Types of the TypeScript
            // configuration are the ones that override their TypeScript configuration).
            foreach( var type in clientSet.Types )
            {
                if( registeredTypes.ContainsKey( type ) ) continue;
                var pocoType = allExchangeableSet.TypeSystem.FindByType( type )?.NonNullable;
                if( pocoType == null ) continue;
                if( !allExchangeableSet.Contains( pocoType ) )
                {
                    monitor.Error( $"The Poco type '{pocoType}' listed by the type set of the client '{clientSet.Name}' is not exchangeable." );
                    success = false;
                    continue;
                }
                registeredTypes.Add( type, new RegisteredType( null, pocoType, null ) );
            }
            return success;
        }
    }

    // Step 2.
    static bool BuildRegTypesFromAttributesAndDiscoverGenerators( IActivityMonitor monitor,
                                                                  Dictionary<Type, RegisteredType> registeredTypes,
                                                                  IEnumerable<ITypeAttributesCache> attributes,
                                                                  IPocoTypeSet allExchangeableSet,
                                                                  out List<(Type Type, ITSCodeGeneratorFactory Factory)> globals )
    {
        globals = new List<(Type, ITSCodeGeneratorFactory)>();
        using( monitor.OpenInfo( "Analyzing types with [TypeScript], [TypeScriptGroup/Package] and/or ITSCodeGeneratorType or ITSCodeGeneratorFactory attributes." ) )
        {
            // These variables are reused per type.
            TypeScriptTypeAttributeImpl? tsAttrImpl;
            var generators = new List<ITSCodeGeneratorType>();

            bool success = true;
            foreach( ITypeAttributesCache attributeCache in attributes )
            {
                tsAttrImpl = null;
                generators.Clear();

                foreach( var m in attributeCache.GetTypeCustomAttributes<ITSCodeGeneratorAutoDiscovery>() )
                {
                    if( m is TypeScriptTypeAttributeImpl a )
                    {
                        if( tsAttrImpl != null )
                        {
                            monitor.Error( $"Multiple TypeScriptAttribute decorate '{attributeCache.Type:N}'." );
                            success = false;
                        }
                        tsAttrImpl = a;
                    }
                    if( m is ITSCodeGeneratorFactory g )
                    {
                        globals.Add( (attributeCache.Type, g) );
                    }
                    if( m is ITSCodeGeneratorType tG )
                    {
                        generators.Add( tG );
                    }
                }
                // If the attribute is only a ITSCodeGeneratorType, we let the RegType.Attribute be null.
                if( tsAttrImpl != null || generators.Count > 0 )
                {
                    // Did this type appear in the configuration?
                    // If yes, the configuration must override the values from the code.
                    RegisteredType reg = registeredTypes.GetValueOrDefault( attributeCache.Type );
                    TypeScriptTypeAttribute? configuredAttr = reg.Attribute;
                    TypeScriptTypeAttribute? a = tsAttrImpl?.Attribute.ApplyOverride( configuredAttr ) ?? configuredAttr;
                    IPocoType? pocoType = reg.PocoType;
                    // If the type is configured then its configuredAttr is not null: the work on whether it is
                    // a IPocoType has been done by step 1.
                    // But if the type was not in the configuration (it has only a [TypeScript] or has a ITSGeneratorType attribute),
                    // then we check whether it is a IPocoType or not.
                    // If it is, we associate its IPocoType only it it belongs to the exchangeable set.
                    // If it doesn't belong to the exchangeable set, we don't assign the RegType.PocoType and let the type
                    // be a simple C# type: if a TSCodeGenerator can handle it, then everything is fine but the
                    // PocoCodeGenerator will simply ignore it. If no code generator handle it, this will be an error.
                    // This keeps the TypeScript Poco set a subset of the Poco exchangeable set.
                    if( configuredAttr == null && pocoType == null )
                    {
                        pocoType = CheckPocoType( monitor, allExchangeableSet, attributeCache.Type, out _ );
                    }
                    registeredTypes[attributeCache.Type] = new RegisteredType( generators.Count > 0 ? generators.ToArray() : null, pocoType, a );
                }
            }
            if( success ) monitor.CloseGroup( $"Found {globals.Count} global generators and {registeredTypes.Count} types to consider." );
            return success;
        }
    }

    static IPocoType? CheckPocoType( IActivityMonitor monitor, IPocoTypeSet allExchangeableSet, Type type, out bool isPocoType )
    {
        IPocoType? pocoType = allExchangeableSet.TypeSystem.FindByType( type );
        if( pocoType == null )
        {
            isPocoType = false;
            monitor.Trace( $"Type '{type:N}' is a regular C# type (not registered in the PocoTypeSystem)." );
        }
        else
        {
            isPocoType = true;
            if( !allExchangeableSet.Contains( pocoType ) )
            {
                // The Type is [TypeScript] or has a TSGeneratorType and is a IPocoType but is not exchangeable.
                monitor.Warn( $"Poco type '{pocoType}' is not exchangeable. Considering it as a regular C# type." );
                pocoType = null;
            }
        }
        return pocoType;
    }

    // Step 3: the package selection (a product of the App, see TypeScriptClientsAttributeImpl.SelectPackages) applied to
    // the target.
    //
    // A package is not a TypeScript type: the packages are never registered types (a package with a TypeScript type
    // configuration is an error).
    // The type name patterns (the GlobTypes) register the exchangeable Poco compliant types of the client's type set that
    // they match (the packages that they match are roots of the selection).
    // The global code generators declared by the unselected packages are removed: an unselected package doesn't import
    // its libraries.
    static bool ApplySelection( IActivityMonitor monitor,
                                TypeScriptGenContext target,
                                IPocoTypeSet allExchangeableSet,
                                Dictionary<Type, RegisteredType> regTypes,
                                TypeScriptPackageSelection.Target selection,
                                List<(Type Type, ITSCodeGeneratorFactory Factory)> globalFactories )
    {
        bool success = true;
        var allPackages = selection.Packages.Concat( selection.UnselectedPackages ).ToList();
        foreach( var p in allPackages )
        {
            if( regTypes.Remove( p.DecoratedType, out var reg ) && reg.Attribute != null )
            {
                monitor.Error( $"TypeScript package '{p.DecoratedType:C}' is listed in the Types with a TypeScript type configuration: a package is not a TypeScript type." );
                success = false;
            }
        }
        if( !success ) return false;
        var configuration = target.Configuration;
        if( configuration.GlobTypes.Count > 0 )
        {
            var packageTypes = allPackages.Where( p => p.HasResPackage ).Select( p => p.DecoratedType ).ToHashSet();
            foreach( var g in configuration.GlobTypes )
            {
                int pocoCount = 0;
                int packageCount = 0;
                foreach( var t in target.Members )
                {
                    var type = t.Type;
                    if( !g.Pattern.Matches( type ) ) continue;
                    if( packageTypes.Contains( type ) )
                    {
                        ++packageCount;
                    }
                    else if( !regTypes.ContainsKey( type ) )
                    {
                        var pocoType = allExchangeableSet.TypeSystem.FindByType( type )?.NonNullable;
                        if( pocoType != null && allExchangeableSet.Contains( pocoType ) )
                        {
                            regTypes.Add( type, new RegisteredType( null, pocoType, g.Configuration ) );
                            ++pocoCount;
                        }
                    }
                }
                if( pocoCount == 0 && packageCount == 0 )
                {
                    monitor.Warn( $"The type name pattern '{g.Pattern}' selects no Poco compliant type nor package." );
                }
                else
                {
                    monitor.Info( $"The type name pattern '{g.Pattern}' selects {pocoCount} Poco compliant types and {packageCount} packages." );
                }
            }
        }
        var unselected = selection.UnselectedPackages.Select( p => p.DecoratedType ).ToHashSet();
        int removed = globalFactories.RemoveAll( f => unselected.Contains( f.Type ) );
        if( removed > 0 )
        {
            monitor.Info( $"Removed {removed} global generators of the unselected packages." );
        }
        return true;
    }

    // Step 4
    static bool InitializeIntegrationContext( IActivityMonitor monitor,
                                              TypeScriptTargetConfiguration configuration,
                                              out TypeScriptIntegrationContext? integrationContext )
    {
        integrationContext = null;
        if( configuration.IntegrationMode != CKGenIntegrationMode.None )
        {
            integrationContext = TypeScriptIntegrationContext.Create( monitor, configuration );
            if( integrationContext == null ) return false;
        }
        return true;
    }

    // Step 5: the legacy global generators and the [RegisterTypeScriptType] of the packages.
    bool InitializeGlobalGeneratorsAndPackages( IActivityMonitor monitor, List<(Type Type, ITSCodeGeneratorFactory Factory)> globalFactories )
    {
        using( monitor.OpenInfo( $"Creating the {globalFactories.Count} global {nameof( ITSCodeGenerator )} TypeScript generators, initializing {_packages.Count} TypeScript packages." ) )
        {
            bool success = true;
            foreach( var (_, f) in globalFactories )
            {
                var g = f.CreateTypeScriptGenerator( monitor, this );
                if( g == null )
                {
                    success = false;
                }
                else
                {
                    _globals.Add( g );
                }
            }
            if( success )
            {
                foreach( var p in _packages )
                {
                    success &= p.HandleRegisterTypeScriptTypeAttributes( monitor, this );
                }
            }
            return success;
        }
    }

    /// <summary>
    /// Computes the selection of the packages of a target (a product of the App: it doesn't need the Poco type system).
    /// <para>
    /// The packages listed in the configuration's Types, the ones listed by the type set of the client and the ones that
    /// a type name pattern of the Types matches are the roots (the listed ones must have resources). When no package is
    /// listed, the roots are the packages that are not optional. The candidates are the members of the client's type set.
    /// The selected packages are the closure of the roots among the candidates, computed from the types' attributes (and
    /// mappings), plus the packages that have no ResPackage (the AppComponent). The other ones are registered as optional
    /// packages in the resource space (that drops them but knows their resources: a transformer that targets one of them
    /// is ignored).
    /// </para>
    /// </summary>
    internal static TypeScriptPackageSelection.Target? SelectPackages( IActivityMonitor monitor,
                                                                       GlobalTypeCache typeCache,
                                                                       TypeScriptTargetConfiguration configuration,
                                                                       TypeSetConfiguration clientSet,
                                                                       IReadOnlySet<ICachedType> members,
                                                                       IReadOnlyList<TypeScriptGroupOrPackageAttributeImpl> allPackages,
                                                                       IReadOnlySet<ICachedType> space )
    {
        bool success = true;
        var listed = new HashSet<Type>();
        foreach( var p in allPackages )
        {
            if( configuration.Types.ContainsKey( p.DecoratedType ) )
            {
                if( !p.HasResPackage )
                {
                    monitor.Error( $"TypeScript package '{p.DecoratedType:C}' cannot be listed in the Types: it has no resources and is always handled." );
                    success = false;
                }
                listed.Add( p.DecoratedType );
            }
            // The TypeScript packages listed by the type set of the client are the roots (one without resources is always
            // handled: it is not a root).
            else if( p.HasResPackage && clientSet.Types.Contains( p.DecoratedType ) )
            {
                listed.Add( p.DecoratedType );
            }
        }
        if( !success ) return null;
        // The type name patterns select the packages.
        if( configuration.GlobTypes.Count > 0 )
        {
            var packageTypes = allPackages.Where( p => p.HasResPackage ).Select( p => p.DecoratedType ).ToHashSet();
            foreach( var g in configuration.GlobTypes )
            {
                foreach( var t in members )
                {
                    if( packageTypes.Contains( t.Type ) && g.Pattern.Matches( t.Type ) ) listed.Add( t.Type );
                }
            }
        }
        // The candidates are the members of the client's set.
        var candidates = allPackages.Where( p => p.HasResPackage && members.Contains( typeCache.Get( p.DecoratedType ) ) ).ToList();
        var roots = listed.Count > 0
                        ? listed
                        : candidates.Where( p => !IsOptional( typeCache.Get( p.DecoratedType ) ) ).Select( p => p.DecoratedType ).ToHashSet();
        using( monitor.OpenInfo( listed.Count > 0
                                    ? $"Selecting the TypeScript packages of the client '{configuration.Name}' from {listed.Count} listed packages (out of {candidates.Count} candidates)."
                                    : $"Selecting the TypeScript packages of the client '{configuration.Name}' from {roots.Count} non optional packages (out of {candidates.Count} candidates)." ) )
        {
            // A reference to a resource group of another space (an option, a party component...) is ignored.
            var closure = ResPackageClosure.Compute( monitor,
                                                     typeCache,
                                                     candidates.Select( p => typeCache.Get( p.DecoratedType ) ),
                                                     t => roots.Contains( t.Type ),
                                                     isCompatible: space.Contains );
            if( closure == null ) return null;
            var packages = allPackages.Where( p => !p.HasResPackage || closure.Contains( typeCache.Get( p.DecoratedType ) ) ).ToList();
            var unselectedPackages = allPackages.Where( p => p.HasResPackage && !closure.Contains( typeCache.Get( p.DecoratedType ) ) ).ToList();
            monitor.CloseGroup( $"Selected {closure.Count} packages." );
            return new TypeScriptPackageSelection.Target( packages, unselectedPackages, space );
        }

        // Same as the resource space: optional if a IOptionalResourceGroupAttribute says so.
        static bool IsOptional( ICachedType t ) => t.RawAttributes.OfType<IOptionalResourceGroupAttribute>().Any( a => a.IsOptional );
    }

    /// <summary>
    /// Gets the TypeScript space of an App: its TypeScript packages and groups (the <paramref name="allPackages"/>) and the
    /// abstractions that they implement (their single and multiple mapping keys), see
    /// <see cref="TypeScriptPackageSelection.Target.Space"/>.
    /// </summary>
    internal static HashSet<ICachedType> GetSpace( IActivityMonitor monitor,
                                                   GlobalTypeCache typeCache,
                                                   IEnumerable<TypeScriptGroupOrPackageAttributeImpl> allPackages )
    {
        var space = new HashSet<ICachedType>();
        foreach( var p in allPackages )
        {
            var t = typeCache.Get( p.DecoratedType );
            space.Add( t );
            // A mapping error is reported by the resource space.
            if( t.TryGetMapping( monitor, out var mapping ) )
            {
                space.UnionWith( mapping.SingleKeys );
                space.UnionWith( mapping.MultipleKeys );
            }
        }
        return space;
    }

    /// <summary>
    /// Gets the TypeScript packages that the attributes declare (the legacy attribute implementations).
    /// A type decorated with more than one [TypeScriptPackage] or specialized attribute is an error.
    /// </summary>
    internal static List<TypeScriptGroupOrPackageAttributeImpl>? GetAllPackages( IActivityMonitor monitor, IEnumerable<ITypeAttributesCache> attributes )
    {
        var result = new List<TypeScriptGroupOrPackageAttributeImpl>();
        bool success = true;
        foreach( var a in attributes )
        {
            int count = 0;
            foreach( var p in a.GetTypeCustomAttributes<TypeScriptGroupOrPackageAttributeImpl>() )
            {
                if( ++count == 2 )
                {
                    monitor.Error( $"""
                            TypeScript package '{a.Type:N}' is decorated with more than one [TypeScriptPackage] or specialized attribute:
                            [{a.GetTypeCustomAttributes<TypeScriptGroupOrPackageAttributeImpl>().Select( a => a.Attribute.GetType().Name ).Concatenate( "], [" )}]
                            """ );
                    success = false;
                }
                result.Add( p );
            }
        }
        return success ? result : null;
    }
}
