using CK.Core;
using CK.TypeScript;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

[assembly: CK.Setup.AppBuilderContributor( typeof( CK.Setup.TypeScriptAppBuilderContributor ) )]

namespace CK.Setup;

/// <summary>
/// Configures the TypeScript aspect from the clients declared by the parties of the Apps ("ckonf.json") that have the
/// "TypeScript" client feature (<see cref="TypeScriptClientFeature"/>): such a client is a
/// <see cref="TypeScriptBinPathAspectConfiguration"/> of its App, named after the client.
/// <list type="bullet">
///   <item>The App builder reads the Compile view of its model (<see cref="TypeScriptClientConfiguration"/>, see
///   <see cref="AppIdentityAppBuilderContributor.DeclaredClient.GetCompileView{TModel}(string)"/>): this contributor
///   never reads the section. The values that the engine writes (<see cref="TypeScriptClientConfiguration.ProjectPath"/>,
///   <see cref="TypeScriptClientConfiguration.Facts"/>) can't be configured.</item>
///   <item>The "Types" and "ExcludedTypes" of the client are its type set: the TypeScript engine reads the computed set
///   (its TypeScript packages, the Pocos it lists). The TypeScript settings of its types are the
///   <see cref="TypeScriptClientConfiguration.Types"/> of the model.</item>
///   <item>The <see cref="TypeScriptBinPathAspectConfiguration.ConfigurationPath"/> of the client is the path of its
///   "TypeScript" section in the host's configuration: the engine burns its computed values there.</item>
///   <item>The presence of a client gives the <see cref="TypeScriptAspectConfiguration"/>.</item>
/// </list>
/// A package that brings a TypeScript framework ("NgApp") completes the configuration of its clients (its web build:
/// see <see cref="FindConfiguration(AppIdentityAppBuilderContributor.DeclaredClient)"/>).
/// </summary>
public sealed class TypeScriptAppBuilderContributor : IAppBuilderContributor
{
    /// <summary>
    /// The name of the client feature: "TypeScript".
    /// </summary>
    public const string FeatureName = "TypeScript";

    readonly AppIdentityAppBuilderContributor _appIdentity;

    /// <summary>
    /// Initializes a new contributor.
    /// </summary>
    /// <param name="appIdentity">The parties and their declared clients.</param>
    public TypeScriptAppBuilderContributor( AppIdentityAppBuilderContributor appIdentity )
    {
        _appIdentity = appIdentity;
    }

    /// <summary>
    /// Finds the TypeScript configuration of a client (once this contributor has contributed).
    /// </summary>
    /// <param name="client">The client.</param>
    /// <returns>The configuration or null when the client has no "TypeScript" feature.</returns>
    public TypeScriptBinPathAspectConfiguration? FindConfiguration( AppIdentityAppBuilderContributor.DeclaredClient client )
    {
        return client.App.BinPathConfiguration.FindAspect<TypeScriptBinPathAspectConfiguration>()?
                     .AllConfigurations
                     .Cast<TypeScriptBinPathAspectConfiguration>()
                     .FirstOrDefault( c => c.Name == client.Name );
    }

    /// <inheritdoc />
    public bool Contribute( IActivityMonitor monitor, AppBuilderContext context )
    {
        bool success = true;
        // A feature turned off ("TypeScript": false) is not there.
        foreach( var app in _appIdentity.Clients.Where( c => c.Features.TryGetValue( FeatureName, out var f ) && !string.Equals( f.Value, "false", StringComparison.OrdinalIgnoreCase ) )
                                                .GroupBy( c => c.App ) )
        {
            var multiple = new XElement( EngineConfiguration.xMultiple );
            foreach( var c in app )
            {
                if( !c.SetHandled( FeatureName ) )
                {
                    monitor.Error( $"The {c} has two build features: '{c.BuildFeature}' and '{FeatureName}'." );
                    success = false;
                    continue;
                }
                var x = ToXml( monitor, c );
                if( x == null )
                {
                    success = false;
                    continue;
                }
                multiple.Add( x );
            }
            if( !success ) continue;
            context.EngineConfiguration.EnsureAspect<TypeScriptAspectConfiguration>();
            var aspect = app.Key.BinPathConfiguration.EnsureAspect<TypeScriptBinPathAspectConfiguration>();
            try
            {
                aspect.InitializeFrom( new XElement( "TypeScript", multiple ) );
            }
            catch( Exception ex )
            {
                monitor.Error( $"Invalid TypeScript client configuration in {app.Key}.", ex );
                success = false;
            }
        }
        return success;
    }

    /// <inheritdoc />
    public bool OnContributed( IActivityMonitor monitor, AppBuilderContext context ) => true;

    // The XML that a "CKSetup.xml" gives to the aspect, from the Compile view of the client's feature.
    XElement? ToXml( IActivityMonitor monitor, AppIdentityAppBuilderContributor.DeclaredClient c )
    {
        var section = c.Features[FeatureName];
        // What the engine writes can't be configured.
        foreach( var engineKey in new[] { nameof( TypeScriptClientConfiguration.ProjectPath ), nameof( TypeScriptClientConfiguration.Facts ) } )
        {
            if( section.TryGetSection( engineKey ) is { } k )
            {
                monitor.Error( $"\"{k.Path}\" can't be configured: the engine computes it." );
                return null;
            }
        }
        // A bare true has no section: the defaults of the model.
        var m = c.GetCompileView<TypeScriptClientConfiguration>( FeatureName ) ?? new TypeScriptClientConfiguration();
        var x = new XElement( "TypeScript",
                              new XAttribute( "Name", c.Name ),
                              new XAttribute( TypeScriptAspectConfiguration.xConfigurationPath, c.App.ToHostPath( $"{c.RelativePath}:{FeatureName}" ) ) );
        Add( "TargetProjectPath", m.TargetProjectPath );
        Add( "DefaultTypeScriptVersion", m.DefaultTypeScriptVersion );
        Add( "IntegrationMode", m.IntegrationMode?.ToString() );
        Add( "InstallYarn", m.InstallYarn?.ToString() );
        Add( "GitIgnoreCKGenFolder", m.GitIgnoreCKGenFolder?.ToString() );
        Add( "AutoInstallJest", m.AutoInstallJest?.ToString() );
        Add( "EnableTSProjectReferences", m.EnableTSProjectReferences?.ToString() );
        Add( "DefaultCulture", m.DefaultCulture );
        Add( "ActiveCultures", m.ActiveCultures != null ? string.Join( ',', m.ActiveCultures ) : null );
        Add( "TypeFilterName", m.TypeFilterName );
        if( m.Barrels != null )
        {
            x.Add( new XElement( "Barrels", m.Barrels.Select( b => new XElement( "Barrel", new XAttribute( EngineConfiguration.xPath, b ) ) ) ) );
        }
        if( m.Types != null && m.Types.Count > 0 )
        {
            x.Add( new XElement( EngineConfiguration.xTypes,
                                 m.Types.Select( t => new XElement( EngineConfiguration.xType,
                                                                    new XAttribute( EngineConfiguration.xName, t.Name ),
                                                                    Attr( "TypeName", t.TypeName ),
                                                                    Attr( "Folder", t.Folder ),
                                                                    Attr( "FileName", t.FileName ),
                                                                    Attr( "SameFileAs", t.SameFileAs ),
                                                                    Attr( "SameFolderAs", t.SameFolderAs ) ) ) ) );
        }
        return x;

        void Add( string name, string? value )
        {
            if( value != null ) x.Add( new XAttribute( name, value ) );
        }

        static XAttribute? Attr( string name, string? value ) => value != null ? new XAttribute( name, value ) : null;
    }
}
