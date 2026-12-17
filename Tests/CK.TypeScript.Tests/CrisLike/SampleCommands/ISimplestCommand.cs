using CK.CrisLike;

namespace CK.TypeScript.Tests.CrisLike;

/// <summary>
/// Simplest possible command: it is empty.
/// </summary>
[TypeScriptType( Folder = "Cmd/Some" )]
public partial interface ISimplestCommand : ICommand
{
}
