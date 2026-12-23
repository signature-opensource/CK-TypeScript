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
    readonly HashSet<TypeScriptGroupOrPackageAttributeImpl> _selected;
    readonly HashSet<ICachedType> _unselected;
    readonly IReadOnlySet<ICachedType> _space;
    // The registered types that must be generated, with what registers them: the packages and the generators
    // (EnsureRegister). The other ones are only configured ([TypeScriptType]).
    readonly Dictionary<Type, string> _required;
    string? _currentOrigin;
    IPocoTypeSet? _restriction;
    string? _restrictionDescription;
    Func<IPocoType, string>? _restrictionFix;
    bool _closed;

    TypeScriptInitializer( TypeScriptGenContext target,
                           Dictionary<Type, RegisteredType> regTypes,
                           Dictionary<Type, string> required,
                           IPocoTypeSet allExchangeableSet,
                           PocoSerializationLayer? serializationLayer,
                           TypeScriptIntegrationContext? integrationContext,
                           IReadOnlyList<TypeScriptGroupOrPackageAttributeImpl> packages,
                           IReadOnlyList<TypeScriptGroupOrPackageAttributeImpl> unselectedPackages,
                           IReadOnlySet<ICachedType> space )
    {
        _target = target;
        _regTypes = regTypes;
        _required = required;
        _globals = new List<ITSCodeGenerator>();
        _allExchangeableSet = allExchangeableSet;
        _serializationLayer = serializationLayer;
        _integrationContext = integrationContext;
        _packages = packages;
        _unselectedPackages = unselectedPackages;
        _selected = new HashSet<TypeScriptGroupOrPackageAttributeImpl>( packages );
        _unselected = new HashSet<ICachedType>( unselectedPackages.Select( p => p.DecoratedItem ) );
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
    /// Gets whether a package is selected by this target (it is one of the <see cref="Packages"/>).
    /// </summary>
    /// <param name="package">The package implementation.</param>
    /// <returns>True when the package is selected.</returns>
    public bool IsSelected( TypeScriptGroupOrPackageAttributeImpl package ) => _selected.Contains( package );

    /// <summary>
    /// Gets whether a type is a package that this target doesn't select (it is one of the <see cref="UnselectedPackages"/>).
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>True when the type is an unselected package.</returns>
    public bool IsUnselectedPackage( ICachedType type ) => _unselected.Contains( type );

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

    /// <summary>
    /// Restricts the Poco types of this target to a set: another engine defines it (the Cris frontier of the client). The
    /// Poco types of the target are then exactly this set (without a restriction, they are the closure of the registered
    /// ones):
    /// <list type="bullet">
    ///   <item>a Poco type that a package or a generator registers must be in it (an error otherwise);</item>
    ///   <item>a Poco type that only a <see cref="TypeScriptTypeAttribute"/> configures is generated only when it is in it
    ///   (its settings apply).</item>
    /// </list>
    /// </summary>
    /// <param name="pocoTypes">The Poco types of the target.</param>
    /// <param name="description">What the set is, for the messages ("the Cris frontier of the client 'App'").</param>
    /// <param name="fix">Optional fix of a registered Poco type that is not in the set, appended to its error.</param>
    public void RestrictPocoTypes( IPocoTypeSet pocoTypes, string description, Func<IPocoType, string>? fix = null )
    {
        Throw.CheckNotNullArgument( pocoTypes );
        Throw.CheckNotNullOrWhiteSpaceArgument( description );
        Throw.CheckState( "The initializer is closed.", !_closed );
        Throw.CheckState( "The Poco types of the target are already restricted.", _restriction == null );
        Throw.CheckArgument( "The set must belong to the Poco type system of the target.", pocoTypes.TypeSystem == PocoTypeSystem );
        _restriction = pocoTypes;
        _restrictionDescription = description;
        _restrictionFix = fix;
    }

    /// <summary>
    /// Gets the set to which the Poco types of this target are restricted (see <see cref="RestrictPocoTypes"/>).
    /// </summary>
    public IPocoTypeSet? PocoTypesRestriction => _restriction;

    /// <inheritdoc />
    public bool EnsureRegister( IActivityMonitor monitor,
                                Type t,
                                bool mustBePocoType,
                                Func<TypeScriptTypeAttribute?, TypeScriptTypeAttribute?>? attributeConfigurator = null )
    {
        Throw.CheckState( "The initializer is closed.", !_closed );
        // The type must be generated: a package or a generator needs it.
        _required.TryAdd( t, _currentOrigin ?? "a TypeScript code generator" );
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
    /// Gets the types that TypeScript can't generate: the FormattedString struct and the MCString and CodeString reference
    /// types have no TypeScript implementation (at least for now), only the SimpleUserMessage (that is handled as any other
    /// named record) is TypeScript compliant. The UserMessage is accepted: it is mapped to the SimpleUserMessage type.
    /// <para>
    /// A set of Poco types for TypeScript excludes them (with the types that require them): see <see cref="RestrictPocoTypes"/>.
    /// </para>
    /// </summary>
    public static IReadOnlyList<Type> NotGeneratedTypes { get; } = [typeof( FormattedString ), typeof( MCString ), typeof( CodeString )];

    /// <summary>
    /// Closes this initializer: computes the set of the Poco compliant types that must be handled in TypeScript. Without a
    /// restriction (see <see cref="RestrictPocoTypes"/>), it is the closure of the registered types from
    /// <see cref="IPocoTypeSetManager.EmptyExchangeable"/> (an allow list), minus the <see cref="NotGeneratedTypes"/>.
    /// </summary>
    /// <param name="monitor">The monitor.</param>
    /// <returns>The TypeScript exchangeable set, null on error.</returns>
    internal IPocoTypeSet? Close( IActivityMonitor monitor )
    {
        _closed = true;
        if( _restriction != null ) return CloseRestricted( monitor, _restriction );
        IPocoTypeSystem typeSystem = _allExchangeableSet.TypeSystem;
        var include = _regTypes.Values.Select( r => r.PocoType ).Where( p => p != null );
        var exclude = NotGeneratedTypes.Select( typeSystem.FindByType ).Where( t => t != null );
        var tsExchangeable = typeSystem.SetManager.EmptyExchangeable.IncludeAndExclude( include!, exclude! );
        monitor.Info( $"Registered {tsExchangeable.NonNullableTypes.Count} exchangeable Poco types (out of {_regTypes.Count} types to register)." );
        return tsExchangeable;
    }

    IPocoTypeSet? CloseRestricted( IActivityMonitor monitor, IPocoTypeSet restriction )
    {
        bool success = true;
        List<Type>? notInSet = null;
        foreach( var (type, reg) in _regTypes )
        {
            if( reg.PocoType == null ) continue;
            bool isInSet = restriction.Contains( reg.PocoType );
            if( _required.TryGetValue( type, out var origin ) )
            {
                if( !isInSet )
                {
                    // A package or a generator registers the nullable type: the messages name the Poco type.
                    var poco = reg.PocoType.NonNullable;
                    var fix = _restrictionFix?.Invoke( poco );
                    monitor.Error( $"The Poco type '{poco.CSharpName}' is registered by {origin} but it is not in {_restrictionDescription}.{(fix != null ? " " + fix : null)}" );
                    success = false;
                }
            }
            else if( !isInSet )
            {
                // Only configured (a [TypeScriptType]): it is generated only when it is in the set.
                (notInSet ??= new List<Type>()).Add( type );
            }
        }
        if( !success ) return null;
        if( notInSet != null )
        {
            foreach( var t in notInSet ) _regTypes.Remove( t );
            monitor.Trace( $"Ignored {notInSet.Count} configured Poco types that are not in {_restrictionDescription}: '{notInSet.Select( t => t.ToCSharpName() ).Concatenate( "', '" )}'." );
        }
        monitor.Info( $"The {restriction.NonNullableTypes.Count} exchangeable Poco types are {_restrictionDescription}." );
        return restriction;
    }

    /// <summary>
    /// Creates the initializer of a target: the registered types (from the attributes of the types of the App) and the
    /// selected packages, and the integration context.
    /// Null on error.
    /// </summary>
    internal static TypeScriptInitializer? Create( IActivityMonitor monitor,
                                                   TypeScriptGenContext target,
                                                   IPocoTypeSet allExchangeableSet,
                                                   PocoSerializationLayer? serializationLayer,
                                                   TypeScriptPackageSelection.Target selection )
    {
        var configuration = target.Configuration;
        var required = new Dictionary<Type, string>();
        var regTypes = new Dictionary<Type, RegisteredType>();
        // The [TypeScriptType] of the App's types: a client's set has its packages and what they include, the Poco types
        // travel by its frontier (a frontier Poco outside its set keeps its TypeScript settings).
        if( BuildRegTypesFromAttributes( monitor, regTypes, OrderByName( target.App.Group.ConfiguredTypes.AllTypes ), allExchangeableSet )
            && ApplySelection( monitor, regTypes, selection )
            && InitializeIntegrationContext( monitor, configuration, out var integrationContext ) )
        {
            var i = new TypeScriptInitializer( target,
                                               regTypes,
                                               required,
                                               allExchangeableSet,
                                               serializationLayer,
                                               integrationContext,
                                               selection.Packages,
                                               selection.UnselectedPackages,
                                               selection.Space );
            return i.RegisterPackageTypes( monitor ) ? i : null;
        }
        return null;
    }

    // Step 1: the [TypeScriptType] and the ITSCodeGeneratorType of the App's types (their engine attribute implementations,
    // read from the type cache).
    static bool BuildRegTypesFromAttributes( IActivityMonitor monitor,
                                             Dictionary<Type, RegisteredType> registeredTypes,
                                             IEnumerable<ICachedType> members,
                                             IPocoTypeSet allExchangeableSet )
    {
        using( monitor.OpenInfo( "Analyzing types with [TypeScriptType] and/or ITSCodeGeneratorType attributes." ) )
        {
            // These variables are reused per type.
            TypeScriptTypeAttributeImpl? tsAttrImpl;
            var generators = new List<ITSCodeGeneratorType>();

            bool success = true;
            foreach( var member in members )
            {
                if( !member.TryGetAllAttributes( monitor, out var attributes ) )
                {
                    success = false;
                    continue;
                }
                tsAttrImpl = null;
                generators.Clear();
                foreach( var m in attributes )
                {
                    if( m is TypeScriptTypeAttributeImpl a )
                    {
                        if( tsAttrImpl != null )
                        {
                            monitor.Error( $"Multiple TypeScriptAttribute decorate '{member.Type:N}'." );
                            success = false;
                        }
                        tsAttrImpl = a;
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
                    RegisteredType reg = registeredTypes.GetValueOrDefault( member.Type );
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
                        pocoType = CheckPocoType( monitor, allExchangeableSet, member.Type, out _ );
                    }
                    registeredTypes[member.Type] = new RegisteredType( generators.Count > 0 ? generators.ToArray() : null, pocoType, a );
                }
            }
            if( success ) monitor.CloseGroup( $"Found {registeredTypes.Count} types to consider." );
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

    // Step 2: the package selection (a product of the App, see TypeScriptClientsAttributeImpl.SelectPackages) applied to
    // the target. A package is not a TypeScript type: the packages are never registered types (a package with a
    // [TypeScriptType] is an error).
    static bool ApplySelection( IActivityMonitor monitor,
                                Dictionary<Type, RegisteredType> regTypes,
                                TypeScriptPackageSelection.Target selection )
    {
        bool success = true;
        foreach( var p in selection.Packages.Concat( selection.UnselectedPackages ) )
        {
            if( regTypes.Remove( p.DecoratedType, out var reg ) && reg.Attribute != null )
            {
                monitor.Error( $"TypeScript package '{p.DecoratedType:C}' has a [TypeScriptType]: a package is not a TypeScript type." );
                success = false;
            }
        }
        return success;
    }

    // Step 3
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

    // Step 4: the [RegisterTypeScriptType] of the selected packages.
    bool RegisterPackageTypes( IActivityMonitor monitor )
    {
        using( monitor.OpenInfo( $"Initializing {_packages.Count} TypeScript packages." ) )
        {
            bool success = true;
            foreach( var p in _packages )
            {
                _currentOrigin = $"the TypeScript package '{p.DecoratedType:C}'";
                success &= p.HandleRegisterTypeScriptTypeAttributes( monitor, this );
            }
            _currentOrigin = null;
            return success;
        }
    }

    // The deterministic order of the types (the order of the engine handlers: by name, then by assembly).
    internal static IEnumerable<ICachedType> OrderByName( IEnumerable<ICachedType> types )
    {
        return types.OrderBy( t => t.CSharpName, StringComparer.Ordinal ).ThenBy( t => t.Type.Assembly.FullName, StringComparer.Ordinal );
    }

    /// <summary>
    /// Computes the selection of the packages of a target (a product of the App: it doesn't need the Poco type system).
    /// <para>
    /// The packages listed by the type set of the client are the roots (the ones that have resources). When no package is
    /// listed, the roots are the packages that are not optional. The candidates are the members of the client's type set.
    /// The selected packages are the closure of the roots among the candidates, computed from the types' attributes (and
    /// mappings), plus the packages that have no ResPackage (the AppComponent). The other ones are registered as optional
    /// packages in the resource space (that drops them but knows their resources: a transformer that targets one of them
    /// is ignored).
    /// </para>
    /// </summary>
    internal static TypeScriptPackageSelection.Target? SelectPackages( IActivityMonitor monitor,
                                                                       GlobalTypeCache typeCache,
                                                                       string clientName,
                                                                       TypeSetConfiguration clientSet,
                                                                       IReadOnlySet<ICachedType> members,
                                                                       IReadOnlyList<TypeScriptGroupOrPackageAttributeImpl> allPackages,
                                                                       IReadOnlySet<ICachedType> space )
    {
        var listed = new HashSet<Type>();
        // The TypeScript packages listed by the type set of the client are the roots (one without resources is always
        // handled: it is not a root).
        foreach( var p in allPackages )
        {
            if( p.HasResPackage && clientSet.Types.Contains( p.DecoratedType ) ) listed.Add( p.DecoratedType );
        }
        // The candidates are the members of the client's set.
        var candidates = allPackages.Where( p => p.HasResPackage && members.Contains( typeCache.Get( p.DecoratedType ) ) ).ToList();
        var roots = listed.Count > 0
                        ? listed
                        : candidates.Where( p => !IsOptional( typeCache.Get( p.DecoratedType ) ) ).Select( p => p.DecoratedType ).ToHashSet();
        using( monitor.OpenInfo( listed.Count > 0
                                    ? $"Selecting the TypeScript packages of the client '{clientName}' from {listed.Count} listed packages (out of {candidates.Count} candidates)."
                                    : $"Selecting the TypeScript packages of the client '{clientName}' from {roots.Count} non optional packages (out of {candidates.Count} candidates)." ) )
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
    /// Computes the selection of the TypeScript packages of a client outside an engine run (the configurator's plugins), as
    /// the build does (see <see cref="TypeScriptClientsAttributeImpl.SelectPackages"/>): the TypeScript packages of the
    /// types of the App, the roots listed by the type set of the client (or its non optional packages), their closure
    /// among the members of the client's type set.
    /// </summary>
    /// <param name="monitor">The monitor.</param>
    /// <param name="typeCache">The type cache of the App.</param>
    /// <param name="appTypes">The types of the App.</param>
    /// <param name="clientName">The name of the client (its type set is named after it).</param>
    /// <param name="clientSet">The configuration of the client's type set.</param>
    /// <param name="members">The members of the client's type set.</param>
    /// <returns>The selection, null on error.</returns>
    public static TypeScriptPackageSelection.Target? SelectClientPackages( IActivityMonitor monitor,
                                                                          GlobalTypeCache typeCache,
                                                                          IEnumerable<ICachedType> appTypes,
                                                                          string clientName,
                                                                          TypeSetConfiguration clientSet,
                                                                          IReadOnlySet<ICachedType> members )
    {
        Throw.CheckNotNullArgument( monitor );
        Throw.CheckNotNullArgument( typeCache );
        Throw.CheckNotNullArgument( appTypes );
        Throw.CheckNotNullOrWhiteSpaceArgument( clientName );
        Throw.CheckNotNullArgument( clientSet );
        Throw.CheckNotNullArgument( members );
        var allPackages = GetAllPackages( monitor, appTypes );
        if( allPackages == null ) return null;
        return SelectPackages( monitor, typeCache, clientName, clientSet, members, allPackages, GetSpace( monitor, typeCache, allPackages ) );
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
    /// Gets the TypeScript packages of the types (the engine attribute implementations, read from the type cache: the
    /// objects that ReaDI calls), in the order of the names of the types.
    /// A type decorated with more than one [TypeScriptPackage] or specialized attribute is an error.
    /// </summary>
    internal static List<TypeScriptGroupOrPackageAttributeImpl>? GetAllPackages( IActivityMonitor monitor, IEnumerable<ICachedType> types )
    {
        var result = new List<TypeScriptGroupOrPackageAttributeImpl>();
        bool success = true;
        foreach( var t in OrderByName( types ) )
        {
            if( !t.TryGetAllAttributes( monitor, out var attributes ) )
            {
                success = false;
                continue;
            }
            int count = 0;
            foreach( var p in attributes.OfType<TypeScriptGroupOrPackageAttributeImpl>() )
            {
                if( ++count == 2 )
                {
                    monitor.Error( $"""
                            TypeScript package '{t.Type:N}' is decorated with more than one [TypeScriptPackage] or specialized attribute:
                            [{attributes.OfType<TypeScriptGroupOrPackageAttributeImpl>().Select( a => a.Attribute.GetType().Name ).Concatenate( "], [" )}]
                            """ );
                    success = false;
                }
                result.Add( p );
            }
        }
        return success ? result : null;
    }
}
