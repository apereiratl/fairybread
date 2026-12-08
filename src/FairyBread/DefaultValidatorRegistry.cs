namespace FairyBread;

/// <summary>
/// Builds the implicit validator registry by scanning the service collection for registered
/// <see cref="IValidator{T}"/> services.
/// </summary>
public class DefaultValidatorRegistry : IValidatorRegistry
{
    /// <summary>
    /// Scans <paramref name="services"/> for validator registrations and indexes them by
    /// validated runtime type.
    /// </summary>
    /// <exception cref="FairyBreadException">
    /// No validators were found and <see cref="IFairyBreadOptions.ThrowIfNoValidatorsFound"/> is set.
    /// </exception>
    public DefaultValidatorRegistry(IServiceCollection services, IFairyBreadOptions options)
    {
        var objectValidatorInterface = typeof(IValidator<object>);
        var underlyingValidatorType = objectValidatorInterface.GetGenericTypeDefinition().UnderlyingSystemType;
        var foundAny = false;

        foreach (var service in services)
        {
            if (!service.ServiceType.IsGenericType ||
                service.ServiceType.Name != objectValidatorInterface.Name ||
                service.ServiceType.GetGenericTypeDefinition() != underlyingValidatorType)
            {
                continue;
            }

            foundAny = true;

            // Factory registrations have neither, and the concrete type can't be known without
            // invoking the factory, which there's no provider for yet. Those stay unsupported and
            // are reported by DefaultValidatorProvider if one is actually reached.
            var validatorType = service.ImplementationType
                ?? service.ImplementationInstance?.GetType();

            var validatedType = service.ServiceType.GenericTypeArguments.Single();
            if (!Cache.TryGetValue(validatedType, out var validatorsForType))
            {
                Cache[validatedType] = validatorsForType = new List<ValidatorDescriptor>();
            }

            if (validatorsForType.Any(v => v.ValidatorType == validatorType))
            {
                continue;
            }

            var validatorDescriptor = new ValidatorDescriptor(validatorType!);

            if (!validatorDescriptor.ExplicitUsageOnly)
            {
                validatorsForType.Add(validatorDescriptor);
            }
        }

        if (!foundAny && options.ThrowIfNoValidatorsFound)
        {
            throw new FairyBreadException("No validators were found by FairyBread. " +
                                          "Ensure you're registering your FluentValidation validators for DI.");
        }
    }

    /// <inheritdoc/>
    public Dictionary<Type, List<ValidatorDescriptor>> Cache { get; } = new();

}
