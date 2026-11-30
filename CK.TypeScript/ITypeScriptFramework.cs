using CK.AppIdentity;
using CK.Core;

namespace CK.TypeScript;

/// <summary>
/// The TypeScript framework of a client: the client feature of a framework into which the TypeScript code of the client
/// is generated ("NgApp" for an Angular application, CK.TS.Angular). A client has at most one, and it requires the
/// "TypeScript" feature of the client (<see cref="TypeScriptClientFeature"/>).
/// </summary>
[IsSingle]
public interface ITypeScriptFramework : IPartyComponentAbstraction
{
}
