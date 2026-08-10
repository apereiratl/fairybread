namespace FairyBread;

/// <summary>
/// A validator resolved for an argument, together with the scope it was resolved from, if any.
/// </summary>
public struct ResolvedValidator
{
    /// <summary>
    /// The resolved validator.
    /// </summary>
    public IValidator Validator { get; }

    /// <summary>
    /// The scope the validator was resolved from, when it is marked
    /// <see cref="IRequiresOwnScopeValidator"/>, otherwise <c>null</c>.
    /// Whoever enumerates the validator is responsible for disposing this.
    /// </summary>
    public IServiceScope? Scope { get; }

    /// <summary>
    /// Instantiates a <see cref="ResolvedValidator"/> that shares the surrounding scope.
    /// </summary>
    public ResolvedValidator(IValidator validator)
    {
        Validator = validator;
        Scope = null;
    }

    /// <summary>
    /// Instantiates a <see cref="ResolvedValidator"/> that owns its own scope.
    /// </summary>
    public ResolvedValidator(IValidator validator, IServiceScope scope)
    {
        Validator = validator;
        Scope = scope;
    }
}
