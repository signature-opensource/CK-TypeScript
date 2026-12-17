using CK.Core;
using CK.CrisLike;

namespace CK.TypeScript.Tests.CrisLike;

/// <summary>
/// Declares a non nullable string result.
/// </summary>
public partial interface IStringResultCommand : ICommand<string> { }

/// <summary>
/// Declares a nullable string result.
/// </summary>
public partial interface INullableStringResultCommand : ICommand<string?> { }

/// <summary>
/// Declares a value tuple result with named elements.
/// </summary>
public partial interface INamedTupleResultCommand : ICommand<(int A, string B)> { }

/// <summary>
/// Declares a value tuple result with named elements, one of them nullable.
/// </summary>
public partial interface INamedNullableTupleResultCommand : ICommand<(int A, string? B)> { }

/// <summary>
/// Declares a value tuple result without names.
/// </summary>
public partial interface ITupleResultCommand : ICommand<(int, string)> { }

/// <summary>
/// An abstract base that declares the result of its commands.
/// </summary>
[CKTypeDefiner]
public partial interface IBaseQuery : ICommand<string> { }

/// <summary>
/// A command that takes its result from <see cref="IBaseQuery"/>.
/// </summary>
public partial interface IMyQuery : IBaseQuery { }

/// <summary>
/// An abstract base that declares a nullable result.
/// </summary>
[CKTypeDefiner]
public partial interface IBaseItemQuery : ICommand<IResult?> { }

/// <summary>
/// A command that takes its result from <see cref="IBaseItemQuery"/>...
/// </summary>
public partial interface IItemQuery : IBaseItemQuery { }

/// <summary>
/// ...and narrows it to a non nullable one.
/// </summary>
public partial interface IItemQueryExt : IItemQuery, ICommand<IResult> { }
