namespace FairyBread;

/// <summary>
/// Resolves validators at query execution time.
/// </summary>
public interface IValidatorProvider
{
    /// <summary>
    /// Resolves the validators to run for the given argument.
    /// </summary>
    /// <remarks>
    /// A returned <see cref="ResolvedValidator"/> may own an <see cref="IServiceScope"/>, and
    /// implementations are free to create those lazily while the sequence is enumerated. Callers
    /// therefore own disposal of every scope they pull out, including when enumeration throws
    /// part way through.
    /// </remarks>
    IEnumerable<ResolvedValidator> GetValidators(IMiddlewareContext context, IInputValueDefinition argument);
}
