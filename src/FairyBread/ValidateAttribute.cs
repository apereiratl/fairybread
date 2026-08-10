namespace FairyBread;

/// <summary>
/// Instructs FairyBread to add the given validator/s for the annotated argument.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter, AllowMultiple = false)]
public class ValidateAttribute : ArgumentDescriptorAttribute
{
    /// <summary>
    /// The validators to add for the annotated argument.
    /// </summary>
    public Type[] ValidatorTypes;

    /// <summary>
    /// Instantiates a new <see cref="ValidateAttribute"/>.
    /// </summary>
    public ValidateAttribute(params Type[] validatorTypes)
    {
        ValidatorTypes = validatorTypes;
    }

    /// <inheritdoc/>
    protected override void OnConfigure(
        IDescriptorContext context,
        IArgumentDescriptor descriptor,
        ParameterInfo? parameter)
    {
        if (parameter?.GetCustomAttribute<ValidateAttribute>() is not ValidateAttribute attr)
        {
            return;
        }

        descriptor.ValidateWith(attr.ValidatorTypes);
    }
}

/// <summary>
/// Fluent equivalents of <see cref="ValidateAttribute"/>.
/// </summary>
public static class ValidateArgumentDescriptorExtensions
{
    /// <summary>
    /// Instructs FairyBread to add the given validator to the argument.
    /// </summary>
    public static IArgumentDescriptor ValidateWith<TValidator>(
        this IArgumentDescriptor descriptor)
        where TValidator : IValidator
    {
        return descriptor.ValidateWith(typeof(TValidator));
    }

    /// <summary>
    /// Instructs FairyBread to add the given validator/s to the argument.
    /// </summary>
    public static IArgumentDescriptor ValidateWith(
        this IArgumentDescriptor descriptor,
        params Type[] validatorTypes)
    {
        descriptor.Extend().OnBeforeNaming((completionContext, argConfig) =>
        {
            var feature = argConfig.Features.GetOrSet<FairyBreadFieldFeature>();
            if (feature.ExplicitValidatorTypes is null)
            {
                feature.ExplicitValidatorTypes = new List<Type>(validatorTypes.Distinct());
                return;
            }

            foreach (var validatorType in validatorTypes)
            {
                if (!feature.ExplicitValidatorTypes.Contains(validatorType))
                {
                    feature.ExplicitValidatorTypes.Add(validatorType);
                }
            }
        });

        return descriptor;
    }
}
