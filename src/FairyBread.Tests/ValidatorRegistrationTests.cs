namespace FairyBread.Tests;

public class ValidatorRegistrationTests
{
    private const string Query = @"query { read(foo: { someInteger: 1 }) }";

    private static async Task<IRequestExecutor> GetRequestExecutorAsync(
        Action<IServiceCollection> registerValidator)
    {
        var services = new ServiceCollection();
        registerValidator(services);

        return await services
            .AddGraphQL()
            .AddQueryType<QueryType>()
            .AddFairyBread()
            .ModifyRequestOptions(o => o.IncludeExceptionDetails = true)
            .BuildRequestExecutorAsync();
    }

    [Fact]
    public async Task Type_Registered_Validators_Are_Used()
    {
        // Arrange
        var executor = await GetRequestExecutorAsync(services => services
            .AddTransient<IValidator<FooInputDto>, FooValidator>()
            .AddTransient<FooValidator>());

        // Act
        var result = await executor.ExecuteAsync(Query);

        // Assert
        var errors = result.ExpectOperationResult().Errors;
        Assert.NotNull(errors);
        Assert.Contains(errors!, e => e.Message == FooValidator.Message);
    }

    // A validator registered as a built instance has no ImplementationType, but its concrete
    // type is still recoverable from the instance itself.
    [Fact]
    public async Task Instance_Registered_Validators_Are_Used()
    {
        var validator = new FooValidator();

        // Arrange
        var executor = await GetRequestExecutorAsync(services => services
            .AddSingleton<IValidator<FooInputDto>>(validator)
            .AddSingleton(validator));

        // Act
        var result = await executor.ExecuteAsync(Query);

        // Assert
        var errors = result.ExpectOperationResult().Errors;
        Assert.NotNull(errors);
        Assert.Contains(errors!, e => e.Message == FooValidator.Message);
    }

    // Factory registrations hide the concrete type and aren't supported yet. What matters is that
    // the failure says so, rather than surfacing as an opaque ArgumentNullException.
    [Fact]
    public async Task Factory_Registered_Validators_Fail_With_An_Explanatory_Error()
    {
        // Arrange
        var executor = await GetRequestExecutorAsync(services => services
            .AddTransient<IValidator<FooInputDto>>(_ => new FooValidator())
            .AddTransient(_ => new FooValidator()));

        // Act
        var result = await executor.ExecuteAsync(Query);

        // Assert
        var errors = result.ExpectOperationResult().Errors;
        Assert.NotNull(errors);

        var exception = errors!.Select(e => e.Exception).OfType<FairyBreadException>().FirstOrDefault();
        Assert.NotNull(exception);
        Assert.Contains("registered with a factory", exception!.Message);
    }

    // Registering the same validator twice (e.g. from multiple assembly scans) must not run
    // it twice per request.
    [Fact]
    public async Task Duplicate_Validator_Registrations_Are_Run_Once()
    {
        // Arrange
        var executor = await GetRequestExecutorAsync(services => services
            .AddTransient<IValidator<FooInputDto>, FooValidator>()
            .AddTransient<IValidator<FooInputDto>, FooValidator>()
            .AddTransient<FooValidator>());

        // Act
        var result = await executor.ExecuteAsync(Query);

        // Assert
        var errors = result.ExpectOperationResult().Errors;
        Assert.NotNull(errors);
        Assert.Equal(1, errors!.Count(e => e.Message == FooValidator.Message));
    }

#pragma warning disable CA1822 // Mark members as static
    public class QueryType
    {
        public string Read(FooInputDto foo) => $"{foo};";
    }

    public class FooInputDto
    {
        public int SomeInteger { get; set; }

        public override string ToString() => $"SomeInteger: {SomeInteger}";
    }

    public class FooValidator : AbstractValidator<FooInputDto>
    {
        public const string Message = "someInteger was too small";

        public FooValidator()
        {
            RuleFor(x => x.SomeInteger)
                .GreaterThanOrEqualTo(999)
                .WithMessage(Message);
        }
    }
}
