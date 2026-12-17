using CK.Core;
using CK.TypeScript;
using CK.TypeScript.Engine;
using CK.TypeScript.CodeGen;

namespace CK.Setup;

/// <summary>
/// Type Script code generator for a type. This interface is implemented by the engine implementation of an attribute
/// of the type (that could specialize <see cref="TypeScriptTypeAttributeImpl"/>): the <see cref="TypeScriptInitializer"/>
/// reads it from the type cache for the members of the type set of the client.
/// <para>
/// Note that nothing forbids more than one ITSCodeGeneratorType to exist on a type: if it happens, it is up
/// to the multiple implementations to synchronize their works on the final file along with any global <see cref="ITSCodeGenerator"/>
/// work.
/// </para>
/// </summary>
public interface ITSCodeGeneratorType
{
    /// <summary>
    /// Configures the <see cref="RequireTSFromTypeEventArgs"/>.
    /// If a <see cref="TypeScriptTypeAttribute"/> decorates the type, its properties have been applied to the builder.
    /// <para>
    /// This can be called multiple times, once for each <see cref="TypeScriptContext"/>: implementations must be stateless.
    /// If the <see cref="RequireTSFromTypeEventArgs.Type"/> must not (or cannot) be handled (for any reason) by this generator,
    /// implementation can simply let the <paramref name="builder"/> as-is. 
    /// </para>
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="context">The global TypeScript context.</param>
    /// <param name="builder">The <see cref="ITSFileCSharpType"/> builder to configure.</param>
    /// <returns>True on success, false on error (errors must be logged).</returns>
    bool ConfigureBuilder( IActivityMonitor monitor, TypeScriptContext context, RequireTSFromTypeEventArgs builder );
}
