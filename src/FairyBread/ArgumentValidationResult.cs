namespace FairyBread;

/// <summary>
/// A failed validation of a single argument by a single validator.
/// </summary>
public record ArgumentValidationResult
{
    /// <summary>
    /// Name of the argument this result is for.
    /// </summary>
    public string ArgumentName { get; }

    /// <summary>
    /// The validator that caused this result.
    /// </summary>
    public IValidator Validator { get; }

    /// <summary>
    /// The validation result.
    /// </summary>
    public ValidationResult Result { get; }

    /// <summary>
    /// Instantiates a new <see cref="ArgumentValidationResult"/>.
    /// </summary>
    public ArgumentValidationResult(
        string argumentName,
        IValidator validator,
        ValidationResult result)
    {
        ArgumentName = argumentName;
        Validator = validator;
        Result = result ?? throw new ArgumentNullException(nameof(result));
    }
}
