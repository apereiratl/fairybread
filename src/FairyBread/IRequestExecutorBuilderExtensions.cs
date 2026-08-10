namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// FairyBread's entry point on the GraphQL request executor builder.
/// </summary>
public static class IRequestExecutorBuilderExtensions
{
    /// <summary>
    /// Adds FairyBread, so that arguments are validated by the FluentValidation validators
    /// registered in DI. Register those separately, for example with
    /// <c>services.AddValidatorsFromAssemblyContaining&lt;TValidator&gt;()</c>.
    /// </summary>
    public static IRequestExecutorBuilder AddFairyBread(
        this IRequestExecutorBuilder requestExecutorBuilder,
        Action<IFairyBreadOptions>? configureOptions = null)
    {
        var services = requestExecutorBuilder.Services;

        var options = new DefaultFairyBreadOptions();
        configureOptions?.Invoke(options);
        services.TryAddSingleton<IFairyBreadOptions>(options);

        services.TryAddSingleton<IValidatorRegistry>(sp =>
            new DefaultValidatorRegistry(services, sp.GetRequiredService<IFairyBreadOptions>()));
        services.TryAddSingleton<IValidatorProvider, DefaultValidatorProvider>();

        services.TryAddSingleton<IValidationErrorsHandler, DefaultValidationErrorsHandler>();

        // HC v16 schema services no longer chain to app services, so the two the type interceptor
        // reads at build time have to be bridged across. IValidatorProvider and
        // IValidationErrorsHandler deliberately aren't: field middleware is built from
        // IResolverContext.Services, so those resolve from request services instead.
        requestExecutorBuilder.ConfigureSchemaServices(schemaServices =>
        {
            schemaServices.AddSingleton<IFairyBreadOptions>(sp =>
                sp.GetRequiredService<IRootServiceProviderAccessor>()
                    .ServiceProvider.GetRequiredService<IFairyBreadOptions>());
            schemaServices.AddSingleton<IValidatorRegistry>(sp =>
                sp.GetRequiredService<IRootServiceProviderAccessor>()
                    .ServiceProvider.GetRequiredService<IValidatorRegistry>());
        });

        requestExecutorBuilder.TryAddTypeInterceptor<ValidationMiddlewareInjector>();

        return requestExecutorBuilder;
    }
}
