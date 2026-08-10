namespace FairyBread;

public class DefaultValidatorProvider : IValidatorProvider
{
    protected readonly IValidatorRegistry ValidatorRegistry;

    public DefaultValidatorProvider(
        IValidatorRegistry validatorRegistry)
    {
        ValidatorRegistry = validatorRegistry;
    }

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
                throw new InvalidOperationException(
                    $"FairyBread can't resolve a validator for argument '{argument.Name}' because it " +
                    $"was registered with a factory, which hides its concrete type. Register it as " +
                    $"services.AddTransient<IValidator<T>, TValidator>() (and services.AddTransient<TValidator>()), " +
                    $"or register a built instance, so the concrete type is discoverable.");
            }

            if (validatorDescriptor.RequiresOwnScope)
            {
                var scope = context.Services.CreateScope(); // disposed by middleware
                var validator = (IValidator)scope.ServiceProvider.GetRequiredService(validatorDescriptor.ValidatorType);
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
