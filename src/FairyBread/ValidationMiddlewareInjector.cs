namespace FairyBread;

internal class ValidationMiddlewareInjector : TypeInterceptor
{
    private FieldMiddlewareConfiguration? _validationFieldMiddlewareConfig;

    public override void OnBeforeCompleteType(
        ITypeCompletionContext completionContext,
        TypeSystemConfiguration configuration)
    {
        if (configuration is not ObjectTypeConfiguration objTypeConfig)
        {
            return;
        }

        var options = completionContext.Services
            .GetRequiredService<IFairyBreadOptions>();
        var validatorRegistry = completionContext.Services
            .GetRequiredService<IValidatorRegistry>();

        foreach (var fieldConfig in objTypeConfig.Fields)
        {
            // Don't add validation middleware unless:
            // 1. we have args
            var needsValidationMiddleware = false;

            foreach (var argConfig in fieldConfig.Arguments)
            {
                // 2. the argument should be validated according to options func
                if (!options.ShouldValidateArgument(objTypeConfig, fieldConfig, argConfig))
                {
                    continue;
                }

                // 3. there's validators for it
                List<ValidatorDescriptor> validatorDescs;
                try
                {
                    validatorDescs = DetermineValidatorsForArg(completionContext, validatorRegistry, argConfig);
                    if (validatorDescs.Count < 1)
                    {
                        continue;
                    }
                }
                catch (Exception ex)
                {
                    throw new FairyBreadException(
                        $"Problem getting runtime type for argument '{argConfig.Name}' " +
                        $"in field '{fieldConfig.Name}' on object type '{objTypeConfig.Name}'.",
                        ex);
                }

                validatorDescs.TrimExcess();
                needsValidationMiddleware = true;

                var feature = argConfig.Features.GetOrSet<FairyBreadFieldFeature>();
                feature.ValidatorDescriptors = validatorDescs.AsReadOnly();
                // Cleanup transient build-time state now that we're done with it
                feature.ExplicitValidatorTypes = null;
            }

            if (needsValidationMiddleware)
            {
                if (_validationFieldMiddlewareConfig is null)
                {
                    _validationFieldMiddlewareConfig = new FieldMiddlewareConfiguration(
                        FieldClassMiddlewareFactory.Create<ValidationMiddleware>());
                }

                fieldConfig.MiddlewareConfigurations.Insert(0, _validationFieldMiddlewareConfig);
            }
        }
    }

    private static List<ValidatorDescriptor> DetermineValidatorsForArg(
        ITypeCompletionContext completionContext,
        IValidatorRegistry validatorRegistry,
        ArgumentConfiguration argConfig)
    {
        var feature = argConfig.Features.Get<FairyBreadFieldFeature>();

        // If validation is explicitly disabled, return none so validation middleware won't be added
        if (feature?.DontValidate == true)
        {
            return new List<ValidatorDescriptor>(0);
        }

        var validators = new List<ValidatorDescriptor>();

        // Include implicit validator/s first (if allowed)
        if (feature?.DontValidateImplicitly != true)
        {
            // And if we can figure out the arg's runtime type
            var argRuntimeType = TryGetArgRuntimeType(completionContext, argConfig);
            if (argRuntimeType is not null)
            {
                if (validatorRegistry.Cache.TryGetValue(argRuntimeType, out var implicitValidators) &&
                    implicitValidators is not null)
                {
                    validators.AddRange(implicitValidators);
                }
            }
        }

        // Include explicit validator/s (that aren't already added implicitly)
        if (feature?.ExplicitValidatorTypes is { } explicitValidatorTypes)
        {
            // TODO: Potentially check and throw if there's a validator being explicitly applied for the wrong runtime type

            foreach (var validatorType in explicitValidatorTypes)
            {
                if (validators.Any(v => v.ValidatorType == validatorType))
                {
                    continue;
                }

                validators.Add(new ValidatorDescriptor(validatorType));
            }
        }

        return validators;
    }

    private static Type? TryGetArgRuntimeType(
        ITypeCompletionContext completionContext,
        ArgumentConfiguration argConfig)
    {
        if (argConfig.Parameter?.ParameterType is { } argRuntimeType)
        {
            return argRuntimeType;
        }

        if (argConfig.Type is null ||
            !completionContext.TryGetType<IInputType>(argConfig.Type, out var inputType))
        {
            return null;
        }

        return TryGetRuntimeType(inputType);
    }

    // Walks the GraphQL type structure and asks each named type for its own runtime type.
    // ITypeDefinition.RuntimeType is public API on Types.Abstractions, so a scalar can't be
    // missed the way reflecting over ScalarType<> base types missed the two-arity ones.
    private static Type? TryGetRuntimeType(IType type)
    {
        var isNonNull = type.IsNonNullType();
        var nullableType = type.NullableType();

        if (nullableType.IsListType())
        {
            // GraphQL lists don't distinguish List<T> from T[]; arguments bound to a CLR
            // parameter never reach here, so List<T> is the only shape this can produce.
            var elementRuntimeType = TryGetRuntimeType(nullableType.ElementType());

            return elementRuntimeType is null
                ? null
                : typeof(List<>).MakeGenericType(elementRuntimeType);
        }

        if (nullableType is not ITypeDefinition namedType)
        {
            return null;
        }

        var runtimeType = namedType.RuntimeType;

        if (!isNonNull &&
            runtimeType.IsValueType &&
            Nullable.GetUnderlyingType(runtimeType) is null)
        {
            return typeof(Nullable<>).MakeGenericType(runtimeType);
        }

        return runtimeType;
    }
}
