namespace FairyBread;

/// <summary>
/// Reports one GraphQL error per validation failure. Subclass and override
/// <see cref="CreateErrorBuilder"/> to change the shape of those errors.
/// </summary>
public class DefaultValidationErrorsHandler : IValidationErrorsHandler
{
    private readonly IFairyBreadOptions? _options;

    /// <summary>
    /// Instantiates a new <see cref="DefaultValidationErrorsHandler"/>.
    /// </summary>
    // Optional so that existing subclasses with an implicit parameterless constructor still compile.
    public DefaultValidationErrorsHandler(IFairyBreadOptions? options = null)
    {
        _options = options;
    }

    /// <summary>
    /// Whether the rejected input value is reported back to the client.
    /// Follows <see cref="IFairyBreadOptions.IncludeAttemptedValueInErrors"/>.
    /// </summary>
    protected virtual bool IncludeAttemptedValue
        => _options?.IncludeAttemptedValueInErrors ?? true;

    /// <inheritdoc/>
    public virtual void Handle(
        IMiddlewareContext context,
        IEnumerable<ArgumentValidationResult> invalidResults)
    {
        foreach (var invalidResult in invalidResults)
        {
            foreach (var failure in invalidResult.Result.Errors)
            {
                var errorBuilder = CreateErrorBuilder(context, invalidResult.ArgumentName, invalidResult.Validator, failure);
                var error = errorBuilder.Build();
                context.ReportError(error);
            }
        }
    }

    /// <summary>
    /// Builds the GraphQL error for a single validation failure.
    /// </summary>
    protected virtual ErrorBuilder CreateErrorBuilder(
        IMiddlewareContext context,
        string argumentName,
        IValidator validator,
        ValidationFailure failure)
    {
        var builder = ErrorBuilder.New()
            .SetPath(context.Path)
            .SetMessage(failure.ErrorMessage)
            .SetCode("FairyBread_ValidationError")
            .SetExtension("argumentName", argumentName)
            .SetExtension("validatorName", validator.GetType().Name)
            .SetExtension("errorCode", failure.ErrorCode)
            .SetExtension("errorMessage", failure.ErrorMessage);

        var placeholderValues = failure.FormattedMessagePlaceholderValues;

        if (IncludeAttemptedValue)
        {
            builder = builder.SetExtension("attemptedValue", failure.AttemptedValue);
        }
        else
        {
            // PropertyValue holds the same rejected value as attemptedValue, so suppressing one
            // without the other would leak it anyway. The remaining placeholders describe the
            // rule (MaxLength, ComparisonValue, ...) rather than the input.
            placeholderValues = placeholderValues?
                .Where(placeholder => placeholder.Key != "PropertyValue")
                .ToDictionary(placeholder => placeholder.Key, placeholder => placeholder.Value);
        }

        builder = builder
            .SetExtension("severity", failure.Severity)
            .SetExtension("formattedMessagePlaceholderValues", placeholderValues);

        if (!string.IsNullOrWhiteSpace(failure.PropertyName))
        {
            builder = builder
                .SetExtension("propertyName", failure.PropertyName);
        }

        return builder;
    }
}
