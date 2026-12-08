namespace FairyBread;

/// <summary>
/// Resolves each validator the injector associated with an argument from the request's
/// service provider, giving those marked <see cref="IRequiresOwnScopeValidator"/> their own scope.
/// </summary>
public class DefaultValidatorProvider : IValidatorProvider
{
    /// <summary>
    /// The registry of implicit validators, keyed by validated runtime type.
    /// </summary>
    protected readonly IValidatorRegistry ValidatorRegistry;

    /// <summary>
    /// Instantiates a new <see cref="DefaultValidatorProvider"/>.
    /// </summary>
    public DefaultValidatorProvider(
        IValidatorRegistry validatorRegistry)
    {
        ValidatorRegistry = validatorRegistry;
    }

    /// <inheritdoc/>
    public virtual IEnumerable<ResolvedValidator> GetValidators(IMiddlewareContext context, IInputValueDefinition argument)
    {
        var feature = argument.Features.Get<FairyBreadFieldFeature>();
        if (feature?.ValidatorDescriptors is null)
        {
            yield break;
        }

        foreach (var validatorDescriptor in feature.ValidatorDescriptors)
        {
            if (validatorDescriptor.ValidatorType is null)
            {
                throw new FairyBreadException(
                    $"FairyBread can't resolve a validator for argument '{argument.Name}' because it " +
                    $"was registered with a factory, which hides its concrete type. Register it as " +
                    $"services.AddTransient<IValidator<T>, TValidator>() (and services.AddTransient<TValidator>()), " +
                    $"or register a built instance, so the concrete type is discoverable.");
            }

            if (validatorDescriptor.RequiresOwnScope)
            {
                var scope = context.Services.CreateScope(); // disposed by middleware
                IValidator validator;
                try
                {
                    validator = (IValidator)scope.ServiceProvider.GetRequiredService(validatorDescriptor.ValidatorType);
                }
                catch
                {
                    scope.Dispose();
                    throw;
                }

                yield return new ResolvedValidator(validator, scope);
            }
            else
            {
                var validator = (IValidator)context.Services.GetRequiredService(validatorDescriptor.ValidatorType);
                yield return new ResolvedValidator(validator);
            }
        }
    }
}
