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

    public async ValueTask InvokeAsync(IMiddlewareContext context)
    {
        var arguments = context.Selection.Field.Arguments;
        List<ArgumentValidationResult>? invalidResults = null;

        for (var i = 0; i < arguments.Count; i++)
        {
            var argument = arguments[i];

            // FluentValidation refuses a null root model outright, so a null argument can
            // only be skipped. Check before resolving validators so omitted or null optional
            // arguments don't instantiate validators or service scopes unnecessarily.
            var value = context.ArgumentValue<object?>(argument.Name);
            if (value is null)
            {
                continue;
            }

            // Collected inside the try: resolving a validator can create a scope and then throw
            // on a later one, and those already-created scopes still need disposing.
            List<ResolvedValidator>? resolvedValidators = null;
            try
            {
                foreach (var resolvedValidator in _validatorProvider.GetValidators(context, argument))
                {
                    resolvedValidators ??= new List<ResolvedValidator>();
                    resolvedValidators.Add(resolvedValidator);
                }

                if (resolvedValidators is not null)
                {
                    foreach (var resolvedValidator in resolvedValidators)
                    {
                        var validationContext = new ValidationContext<object?>(value);
                        var validationResult = await resolvedValidator.Validator.ValidateAsync(
                            validationContext,
                            context.RequestAborted);
                        if (validationResult is not null &&
                            !validationResult.IsValid)
                        {
                            invalidResults ??= new List<ArgumentValidationResult>();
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
                if (resolvedValidators is not null)
                {
                    foreach (var resolvedValidator in resolvedValidators)
                    {
                        if (resolvedValidator.Scope is IAsyncDisposable asyncScope)
                        {
                            await asyncScope.DisposeAsync();
                        }
                        else
                        {
                            resolvedValidator.Scope?.Dispose();
                        }
                    }
                }
            }
        }

        if (invalidResults is not null)
        {
            _validationErrorsHandler.Handle(context, invalidResults);
            return;
        }

        await _next(context);
    }
}
