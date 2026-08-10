namespace FairyBread;

internal class ValidationMiddleware
{
    private readonly FieldDelegate _next;
    private readonly IValidatorProvider _validatorProvider;
    private readonly IValidationErrorsHandler _validationErrorsHandler;

    public ValidationMiddleware(
        FieldDelegate next,
        IValidatorProvider validatorProvider,
        IValidationErrorsHandler validationErrorsHandler)
    {
        _next = next;
        _validatorProvider = validatorProvider;
        _validationErrorsHandler = validationErrorsHandler;
    }

    public async Task InvokeAsync(IMiddlewareContext context)
    {
        var arguments = context.Selection.Field.Arguments.AsEnumerable();

        var invalidResults = new List<ArgumentValidationResult>();

        foreach (var argument in arguments)
        {
            if (argument == null)
            {
                continue;
            }

            // Collected inside the try: resolving a validator can create a scope and then throw
            // on a later one, and those already-created scopes still need disposing.
            var resolvedValidators = new List<ResolvedValidator>();
            try
            {
                foreach (var resolvedValidator in _validatorProvider.GetValidators(context, argument))
                {
                    resolvedValidators.Add(resolvedValidator);
                }

                var value = resolvedValidators.Count > 0
                    ? context.ArgumentValue<object?>(argument.Name)
                    : null;

                // FluentValidation refuses a null root model outright, so a null argument can
                // only be skipped. Use a non-null GraphQL type to require an argument.
                if (value is not null)
                {
                    foreach (var resolvedValidator in resolvedValidators)
                    {
                        var validationContext = new ValidationContext<object?>(value);
                        var validationResult = await resolvedValidator.Validator.ValidateAsync(
                            validationContext,
                            context.RequestAborted);
                        if (validationResult != null &&
                            !validationResult.IsValid)
                        {
                            invalidResults.Add(
                                new ArgumentValidationResult(
                                    argument.Name,
                                    resolvedValidator.Validator,
                                    validationResult));
                        }
                    }
                }
            }
            finally
            {
                foreach (var resolvedValidator in resolvedValidators)
                {
                    resolvedValidator.Scope?.Dispose();
                }
            }
        }

        if (invalidResults.Any())
        {
            _validationErrorsHandler.Handle(context, invalidResults);
            return;
        }

        await _next(context);
    }
}
