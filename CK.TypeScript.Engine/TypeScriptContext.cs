using CK.Core;
using CK.TypeScript.Engine;
using CK.TypeScript.CodeGen;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using CK.Transform.Core;
using CK.TypeScript.Transform;
using CK.Html.Transform;
using CK.Less.Transform;
using CK.TypeCache;

namespace CK.Setup;

/// <summary>
/// Central class that handles TypeScript generation in a <see cref="TypeScriptRoot"/> (the <see cref="Root"/>).
/// <para>
/// This context is provided to the <see cref="ITSCodeGenerator"/> and <see cref="ITSCodeGeneratorType"/>.
/// </para>
/// </summary>
public sealed partial class TypeScriptContext
{
    readonly TypeScriptGenContext _target;
    readonly TypeScriptIntegrationContext? _integrationContext;
    readonly TypeScriptTargetConfiguration _configuration;
    readonly ActiveCultureSet _activeCultures;
    readonly TypeScriptInitializer _initializer;
    readonly TypeScriptRoot _tsRoot;
    readonly PocoCodeGenerator _pocoGenerator;

    // Dirty trick used to expose the SpaceData when available. 
    ResCoreData? _spaceData;

    internal TypeScriptContext( TypeScriptInitializer initializer,
                                IPocoTypeSet typeScriptExchangeableSet,
                                IPocoTypeNameMap? jsonExchangeableNames )
    {
        _target = initializer.Target;
        _integrationContext = initializer.IntegrationContext;
        _configuration = initializer.Configuration;
        _initializer = initializer;
        _tsRoot = new TypeScriptRoot( _configuration.LibraryVersions,
                                      _configuration.GenerateDocumentation,
                                      _configuration.IgnoreVersionsBound );
        _activeCultures = new ActiveCultureSet( _configuration.ActiveCultures );
        _tsRoot.FolderCreated += OnFolderCreated;
        _tsRoot.TSTypes.TSFromTypeRequired += OnTSFromTypeRequired;
        _tsRoot.TSTypes.TSFromObjectRequired += OnTSFromObjectRequired;
        _tsRoot.BeforeCodeGeneration += OnBeforeCodeGeneration;
        _tsRoot.AfterDeferredCodeGeneration += OnAfterDeferredCodeGeneration;
        _tsRoot.AfterCodeGeneration += OnAfterCodeGeneration;
        // We want a root barrel for the ck-gen/ module.
        Root.Root.EnsureBarrel();
        _pocoGenerator = new PocoCodeGenerator( this, typeScriptExchangeableSet, jsonExchangeableNames );
    }

    void OnFolderCreated( TypeScriptFolder f )
    {
        if( _configuration.Barrels.Contains( f.Path ) )
        {
            f.EnsureBarrel();
        }
    }

    /// <summary>
    /// When an object must be resolved, we simply dispatch the event to all the global ITSCodeGenerator
    /// available. It's up to them to handle it if they recognize the object.
    /// </summary>
    /// <param name="sender">The TSTypeManager.</param>
    /// <param name="e">The event with the key and the final <see cref="RequireTSFromObjectEventArgs.ResolvedType"/> to be set.</param>
    void OnTSFromObjectRequired( object? sender, RequireTSFromObjectEventArgs e )
    {
        var success = true;
        foreach( var g in _initializer.GlobalCodeGenerators )
        {
            success &= g.OnResolveObjectKey( e.Monitor, this, e );
        }
        if( success )
        {
            _pocoGenerator.OnResolveObjectKey( e.Monitor, e );
        }
    }

    /// <summary>
    /// To resolve a C# type, we first see if a configuration must be applied to it. If it's the case, the
    /// configuration is applied to the event (FolderType, TypeName, etc.).
    /// Then we call all the global ITSCodeGenerator with the event and then all the ITSCodeGeneratorType associated
    /// to the type.
    /// </summary>
    /// <param name="sender">The TSTypeManager.</param>
    /// <param name="e">The event that acts as a TSType builder.</param>
    void OnTSFromTypeRequired( object? sender, RequireTSFromTypeEventArgs e )
    {
        bool success = true;
        _initializer.RegisteredTypes.TryGetValue( e.Type, out RegisteredType regType );
        var a = regType.Attribute;
        if( a != null )
        {
            success &= e.TryInitialize( e.Monitor, a.Folder, a.FileName, a.TypeName, a.SameFolderAs, a.SameFileAs );
        }
        // Applies type generators.
        var typeGenerators = regType.Generators;
        if( typeGenerators != null )
        {
            foreach( var g in typeGenerators )
            {
                success &= g.ConfigureBuilder( e.Monitor, this, e );
            }
        }
        // Applies global generators.
        foreach( var g in _initializer.GlobalCodeGenerators )
        {
            success &= g.OnResolveType( e.Monitor, this, e );
        }
        if( success )
        {
            _pocoGenerator.OnResolveType( e.Monitor, e );
        }
        // Consider any initialization error as an error that condems the type (and will eventually
        // condemn the whole process).
        if( !success ) e.SetError();
    }

    void OnBeforeCodeGeneration( object? sender, EventMonitoredArgs e ) => BeforeCodeGeneration?.Invoke( this, e );

    void OnAfterCodeGeneration( object? sender, EventMonitoredArgs e ) => AfterCodeGeneration?.Invoke( this, e );

    void OnAfterDeferredCodeGeneration( object? sender, EventMonitoredArgs e ) => AfterDeferredCodeGeneration?.Invoke( this, e );

    /// <summary>
    /// Gets the non null <see cref="TypeScriptIntegrationContext"/> if <see cref="TypeScriptTargetConfiguration.IntegrationMode"/>
    /// is not <see cref="CKGenIntegrationMode.None"/>.
    /// </summary>
    public TypeScriptIntegrationContext? IntegrationContext => _integrationContext;

    /// <summary>
    /// Gets the active cultures.
    /// </summary>
    public ActiveCultureSet ActiveCultures => _activeCultures;

    /// <summary>
    /// Gets the <see cref="TypeScriptRoot"/>.
    /// </summary>
    public TypeScriptRoot Root => _tsRoot;

    /// <summary>
    /// Gets the target: the client and its App.
    /// </summary>
    public TypeScriptGenContext Target => _target;

    /// <summary>
    /// Gets the <see cref="ITSPocoCodeGenerator "/>.
    /// </summary>
    public ITSPocoCodeGenerator PocoCodeGenerator => _pocoGenerator;

    /// <summary>
    /// Gets the configuration of the target.
    /// </summary>
    public TypeScriptTargetConfiguration Configuration => _configuration;

    /// <summary>
    /// Gets all the global generators.
    /// </summary>
    public IReadOnlyList<ITSCodeGenerator> GlobalGenerators => _initializer.GlobalCodeGenerators;


    /// <summary>
    /// Relays the <see cref="TypeScriptRoot.BeforeCodeGeneration"/> but with this <see cref="TypeScriptContext"/>
    /// as the sender.
    /// <para>
    /// Any error or fatal emitted into <see cref="EventMonitoredArgs.Monitor"/> will be detected
    /// and will fail the code generation.
    /// </para>
    /// </summary>
    public event EventHandler<EventMonitoredArgs>? BeforeCodeGeneration;

    /// <summary>
    /// Relays the <see cref="TypeScriptRoot.AfterDeferredCodeGeneration"/> but with this <see cref="TypeScriptContext"/>
    /// as the sender.
    /// <para>
    /// Any error or fatal emitted into <see cref="EventMonitoredArgs.Monitor"/> will be detected
    /// and will fail the code generation.
    /// </para>
    /// </summary>
    public event EventHandler<EventMonitoredArgs>? AfterDeferredCodeGeneration;

    /// <summary>
    /// Relays the <see cref="TypeScriptRoot.AfterCodeGeneration"/> but with this <see cref="TypeScriptContext"/>
    /// as the sender.
    /// <para>
    /// Any error or fatal emitted into <see cref="EventMonitoredArgs.Monitor"/> will be detected
    /// and will fail the code generation.
    /// </para>
    /// </summary>
    public event EventHandler<EventMonitoredArgs>? AfterCodeGeneration;

    /// <summary>
    /// Exposes the space data computed by Run. Ugly.
    /// </summary>
    public ResCoreData? ResSpaceData => _spaceData;

    /// <summary>
    /// Starts the code generation: initializes yarn (when integrated), registers the standard types and starts the global
    /// generators.
    /// </summary>
    internal bool StartCode( IActivityMonitor monitor )
    {
        using var _ = monitor.OpenInfo( $"Starting TypeScript code generation for {_configuration}." );
        // Initializes yarn.
        if( _integrationContext != null
            && !_integrationContext.Initialize( monitor ) )
        {
            return false;
        }
        _tsRoot.TSTypes.RegisterStandardTypes( monitor );
        // Some GlobalCodeGenerators may generate TypeScript types that are required by package registrations:
        // this is the case of the Angular engine whose AngularCodeGen generator is the one on which the NgComponent
        // register themselves. So we call StartCodeGeneration now, before the packages are registered.
        using( monitor.OpenInfo( $"Starting global code generation for the {_initializer.GlobalCodeGenerators.Count} {nameof( ITSCodeGenerator )} TypeScript generators." ) )
        {
            var success = true;
            foreach( var global in _initializer.GlobalCodeGenerators )
            {
                try
                {
                    success &= global.StartCodeGeneration( monitor, this );
                }
                catch( Exception ex )
                {
                    monitor.Error( $"Error in '{global.GetType():N}' global TypeScript generator.", ex );
                    success = false;
                }
            }
            if( !success )
            {
                monitor.CloseGroup( "Failed." );
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Creates the configuration of the resource space of the target, with its TypeScript packages.
    /// </summary>
    internal ResSpaceConfiguration? StartSpace( IActivityMonitor monitor )
    {
        var group = _target.App.Group;
        var resSpaceConfiguration = new ResSpaceConfiguration( group.TypeCache, _target.App.Contains );
        // The compatibility rule of the TypeScript space: a reference to a resource group of another space is ignored.
        resSpaceConfiguration.PackageResolver = new SpaceResolver( _initializer.Space );
        resSpaceConfiguration.AppResourcesLocalPath = _configuration.TargetProjectPath.AppendPart( "ck-gen-app" );
        resSpaceConfiguration.RevertOrderingNames = group.Configurations[0].Owner?.RevertOrderingNames ?? false;
        bool success = true;
        // ResPackageDescriptor can be registered on the initial ResSpaceConfiguration (but also on the
        // following ResSpaceCollector). By registering our discovered TypeScriptPackage here, we maximize
        // the possibilities for other participants to use them.
        using( monitor.OpenInfo( $"Configuring {_initializer.Packages.Count} TypeScript resource packages." ) )
        {
            success &= SafePackageCall( monitor, _initializer.Packages, ( monitor, p ) => p.CreateResPackageDescriptor( monitor, this, resSpaceConfiguration ) );
            // The packages that are not selected by this configuration are registered as optional ones, without their
            // specific handling: the resource space drops them but knows their resources (a transformer that targets
            // one of them is ignored).
            foreach( var p in _initializer.UnselectedPackages )
            {
                success &= resSpaceConfiguration.RegisterPackage( monitor,
                                                                  resSpaceConfiguration.TypeCache.Get( p.DecoratedType ),
                                                                  p.TypeScriptFolder,
                                                                  isOptional: true ) != null;
            }
        }
        return success ? resSpaceConfiguration : null;
    }

    /// <summary>
    /// Builds the space data (the packages topologically sorted) once the configuration of the space is closed, resolves
    /// the registered types and calls the packages.
    /// </summary>
    internal ResSpaceData? Sort( IActivityMonitor monitor, ResSpaceConfiguration resSpaceConfiguration )
    {
        var resSpaceCollector = resSpaceConfiguration.Build( monitor );
        if( resSpaceCollector == null ) return null;

        // Resolving registered types:
        // Calls Root.TSTypes.ResolveType for each RegisteredType:
        // - When the RegisteredType is a PocoType, TSTypeManager.ResolveTSType is called with the IPocoType (object resolution).
        // - When the RegisteredType is only a C# type, TSTypeManager.ResolveTSType is called with the type (C# type resolution).
        if( !ResolveRegisteredTypes( monitor ) ) return null;

        // From ResSpaceCollector to ResSpaceData: it exposes all the read only ResPackage including the head "<Code>"
        // and tail "<App>" packages topologically ordered. The "<Code>" may still be empty: setting the
        // GeneratedCodeContainer can be deferred up to the ResourceSpaceBuilder.
        var dataSpaceBuilder = new ResSpaceDataBuilder( resSpaceCollector );
        var spaceData = dataSpaceBuilder.Build( monitor );
        if( spaceData == null ) return null;

        // The selected packages are the closure of the roots computed from the types: the space must keep them,
        // and only them. A difference means a relation that is not declared by an attribute (the closure cannot see it).
        var typeCache = _target.App.Group.TypeCache;
        var dropped = _initializer.Packages.Where( p => p.HasResPackage && !spaceData.CoreData.PackageIndex.ContainsKey( typeCache.Get( p.DecoratedType ) ) )
                                           .Select( p => p.DecoratedType.ToCSharpName() )
                                           .ToList();
        var kept = _initializer.UnselectedPackages.Where( p => spaceData.CoreData.PackageIndex.ContainsKey( typeCache.Get( p.DecoratedType ) ) )
                                                  .Select( p => p.DecoratedType.ToCSharpName() )
                                                  .ToList();
        if( dropped.Count > 0 || kept.Count > 0 )
        {
            monitor.Error( $"""
                The resource space doesn't keep the selected packages (dropped: '{dropped.Concatenate( "', '" )}', kept: '{kept.Concatenate( "', '" )}').
                The package selection reads the relations declared by the attributes: a relation added by code is not seen by it.
                """ );
            return null;
        }
        // The packages are legacy attribute implementations (until they are engine handlers that take their ResPackage):
        // they are called here.
        using( monitor.OpenInfo( $"Calling OnResPackageAvailable on {_initializer.Packages.Count} packages." ) )
        {
            bool success = SafePackageCall( monitor, _initializer.Packages, ( monitor, p ) =>
            {
                // Angular support comes with the AppComponent : NgComponent that is a "fake" component that is used
                // to reference the "root router": it has no ResPackage.
                var cT = typeCache.Get( p.DecoratedType );
                if( !spaceData.CoreData.PackageIndex.TryGetValue( cT, out var package ) )
                {
                    return true;
                }
                return p.OnResPackageAvailable( monitor, this, spaceData, package );
            } );
            if( !success ) return null;
        }
        // During the code generation, some participants require the space data (the type mapping): it is exposed
        // by this TypeScriptContext.
        _spaceData = spaceData.CoreData;
        return spaceData;
    }

    /// <summary>
    /// Generates all the TypeScriptFiles (runs the deferred implementors, raises the events and closes the type
    /// registration) and publishes them.
    /// </summary>
    internal TypeScriptCode? Publish( IActivityMonitor monitor )
    {
        if( !_tsRoot.GenerateCode( monitor ) ) return null;
        var codeTarget = new CodeGenResourceContainerTarget();
        if( !_tsRoot.Publish( monitor, codeTarget ) ) return null;
        Throw.DebugAssert( codeTarget.Result != null );
        return new TypeScriptCode( codeTarget.Result );
    }

    /// <summary>
    /// Creates the builder of the resource space with the generated code and the resource handlers of the target.
    /// </summary>
    internal ResSpaceBuilder? StartInstall( IActivityMonitor monitor, ResSpaceData spaceData, TypeScriptCode code )
    {
        var installer = new InitialFileSystemInstaller( _configuration.TargetCKGenPath );
        var spaceBuilder = new ResSpaceBuilder( spaceData );
        spaceBuilder.GeneratedCodeContainer = code.Container;
        bool success = spaceBuilder.RegisterHandler( monitor, new AssetsResourceHandler( installer,
                                                                                         spaceData.CoreData.SpaceDataCache,
                                                                                         "ts-assets" ) );
        success &= spaceBuilder.RegisterHandler( monitor, new TypeScriptLocalesResourceHandler( installer,
                                                                                                spaceData.CoreData,
                                                                                                _activeCultures,
                                                                                                _configuration.DefaultCulture,
                                                                                                sortKeys: spaceData.CoreData.HasLiveState,
                                                                                                GetLocalesContributors() ) );
        var transformerHost = new TransformerHost( new TypeScriptLanguage(), new HtmlLanguage(), new LessLanguage() );
        var externalItemResolver = _integrationContext != null
                                    ? new ExternalItemResolver( _integrationContext.CKGenFolder, _integrationContext.SrcFolderPath )
                                    : null;
        var transformableFiles = new TransformableFileHandler( installer,
                                                               transformerHost,
                                                               externalItemResolver,
                                                               new LessVariablesFileInstallHook(),
                                                               new LessStylesFileInstallHook( _integrationContext != null
                                                                                                    ? _integrationContext.SrcFolderPath
                                                                                                    : default,
                                                                                              _appStylesImport ),
                                                               new LocalCKGenFileInstallHook( _tsRoot.TSTypes ) );
        success &= spaceBuilder.RegisterHandler( monitor, transformableFiles );
        return success ? spaceBuilder : null;
    }

    /// <summary>
    /// Builds the resource space once its builder is closed, calls the packages and installs the "ck-gen" folder.
    /// </summary>
    internal bool Install( IActivityMonitor monitor, ResSpaceData spaceData, ResSpaceBuilder spaceBuilder )
    {
        var resSpace = spaceBuilder.Build( monitor );
        if( resSpace == null ) return false;
        // The packages are legacy attribute implementations (until they are engine handlers): they are called here,
        // once the final ResSpace is available.
        using( monitor.OpenInfo( $"Calling OnResSpaceAvailable on {_initializer.Packages.Count} packages." ) )
        {
            bool success = SafePackageCall( monitor, _initializer.Packages, ( monitor, p ) =>
            {
                // Angular support comes with the AppComponent : NgComponent that is a "fake" component that is used
                // to reference the "root router": it has no ResPackage.
                if( !spaceData.CoreData.PackageIndex.TryGetValue( p.DecoratedType, out var resPackage ) )
                {
                    return true;
                }
                return p.OnResSpaceAvailable( monitor, this, resPackage, resSpace );
            } );
            if( !success ) return false;
        }
        return resSpace.Install( monitor );
    }

    static bool SafePackageCall( IActivityMonitor monitor,
                                 IReadOnlyList<TypeScriptGroupOrPackageAttributeImpl> packages,
                                 Func<IActivityMonitor, TypeScriptGroupOrPackageAttributeImpl, bool> action )
    {
        var success = true;
        foreach( var p in packages )
        {
            try
            {
                success &= action( monitor, p );
            }
            catch( Exception ex )
            {
                monitor.Error( ex );
                success = false;
            }
        }
        if( !success )
        {
            monitor.CloseGroup( "Failed." );
            return false;
        }
        return true;
    }

    bool ResolveRegisteredTypes( IActivityMonitor monitor )
    {
        bool success = true;
        Type? t = null;
        IPocoType? pT = null;
        try
        {
            using( monitor.OpenInfo( $"Declaring {_initializer.RegisteredTypes.Count} registered types." ) )
            {
                foreach( var (type, reg) in _initializer.RegisteredTypes )
                {
                    if( reg.PocoType != null )
                    {
                        pT = reg.PocoType;
                        _tsRoot.TSTypes.ResolveTSType( monitor, pT );
                    }
                    else
                    {
                        pT = null;
                        t = type;
                        _tsRoot.TSTypes.ResolveTSType( monitor, type );
                    }
                }
            }
            using( monitor.OpenInfo( $"Ensuring that all the Poco of the TypeScriptSet are registered." ) )
            {
                foreach( var p in _pocoGenerator.TypeScriptSet.NonNullableTypes )
                {
                    pT = p;
                    _tsRoot.TSTypes.ResolveTSType( monitor, pT );
                }
            }
        }
        catch( Exception ex )
        {
            success = false;
            if( pT != null )
            {
                monitor.Error( $"Unable to resolve Poco type '{pT}'.", ex );
            }
            else
            {
                monitor.Error( $"Unable to resolve type '{t:C}'.", ex );
            }
        }
        return success;
    }

    // The compatibility rule of the TypeScript space (see TypeScriptPackageSelection.Target.Space). The selection computed the
    // closure of the packages with the same rule: a required package is registered.
    sealed class SpaceResolver : IResPackageDescriptorResolver
    {
        readonly IReadOnlySet<ICachedType> _space;

        public SpaceResolver( IReadOnlySet<ICachedType> space ) => _space = space;

        public bool IsCompatible( ICachedType type ) => _space.Contains( type );

        public bool ResolveRequired( IActivityMonitor monitor, IResPackageDescriptorRegistrar registrar, ResPackageDescriptor.Ref reference )
        {
            monitor.Error( $"The TypeScript package '{reference}' is required but it is not a selected TypeScript package." );
            return false;
        }
    }
}
