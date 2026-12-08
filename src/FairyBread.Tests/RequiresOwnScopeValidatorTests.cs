namespace FairyBread.Tests;

public class RequiresOwnScopeValidatorTests
{
    private const string Query = @"query { read(foo: { someInteger: 1, someString: ""hello"" }) }";

    private static async Task<IRequestExecutor> GetRequestExecutorAsync(Action<IServiceCollection> preBuildProviderAction)
    {
        var services = new ServiceCollection();

        services.AddValidator<StandardValidator, FooInputDto>();
        services.AddValidator<AnotherStandardValidator, FooInputDto>();
        services.AddValidator<RequiresOwnScopeValidator, FooInputDto>();
        services.AddValidator<AnotherRequiresOwnScopeValidator, FooInputDto>();

        preBuildProviderAction?.Invoke(services);

        return await services
            .AddGraphQL()
            .AddQueryType<QueryType>()
            .AddMutationType<MutationType>()
            .AddFairyBread()
            .BuildRequestExecutorAsync();
    }

    [Fact]
    public async Task OwnScopes_Work()
    {
        // Arrange
        var executor = await GetRequestExecutorAsync(services =>
        {
            services.AddScoped<IValidatorProvider, AssertingScopageValidatorProvider>();
        });

        // Act
        var result = await executor.ExecuteAsync(Query);

        // Assert
        await Verifier.Verify(result);
    }

    [Fact]
    public async Task OwnScopes_Are_Disposed()
    {
        // Arrange
        var scopeMock = new Mock<IServiceScope>();
        scopeMock.Setup(x => x.Dispose());

        var executor = await GetRequestExecutorAsync(services =>
        {
            services.AddScoped<IValidatorProvider>(sp =>
                new ScopeMockingValidatorProvider(sp.GetRequiredService<IValidatorRegistry>(), scopeMock.Object));
        });

        // Act
        var result = await executor.ExecuteAsync(Query);

        // Assert
        scopeMock.Verify(x => x.Dispose(), Times.Once);
        await Verifier.Verify(result);
    }

    // Scopes are created as the provider's iterator is enumerated, so a throw partway through
    // still has to dispose the ones already created.
    [Fact]
    public async Task OwnScopes_Are_Disposed_When_Resolution_Throws()
    {
        // Arrange
        var scopeMock = new Mock<IServiceScope>();
        scopeMock.Setup(x => x.Dispose());

        var executor = await GetRequestExecutorAsync(services =>
        {
            services.AddScoped<IValidatorProvider>(sp =>
                new ThrowingAfterScopeValidatorProvider(
                    sp.GetRequiredService<IValidatorRegistry>(),
                    scopeMock.Object));
        });

        // Act
        var result = await executor.ExecuteAsync(Query);

        // Assert
        scopeMock.Verify(x => x.Dispose(), Times.Once);
        Assert.NotEmpty(result.ExpectOperationResult().Errors!);
    }

    // If resolving an own-scope validator throws inside DefaultValidatorProvider (e.g. its
    // constructor throws), the scope created for it must still be disposed immediately.
    [Fact]
    public async Task OwnScope_Is_Disposed_When_Validator_Constructor_Throws()
    {
        // Arrange
        var tracker = new DisposalTracker();
        var services = new ServiceCollection();
        services.AddSingleton(tracker);
        services.AddScoped<TrackedDisposable>();
        services.AddValidator<ThrowingConstructorOwnScopeValidator, FooInputDto>();

        var executor = await services
            .AddGraphQL()
            .AddQueryType<QueryType>()
            .AddFairyBread()
            .BuildRequestExecutorAsync();

        // Act
        var result = await executor.ExecuteAsync(Query);

        // Assert
        Assert.NotEmpty(result.ExpectOperationResult().Errors!);
        Assert.Equal(1, tracker.SyncDisposals);
    }

    // Scoped dependencies that only implement IAsyncDisposable (such as EF Core's DbContext)
    // should be disposed asynchronously when the validation scope completes.
    [Fact]
    public async Task OwnScope_Disposes_AsyncDisposable_Dependencies_Asynchronously()
    {
        // Arrange
        var tracker = new DisposalTracker();
        var services = new ServiceCollection();
        services.AddSingleton(tracker);
        services.AddScoped<TrackedAsyncDisposable>();
        services.AddValidator<AsyncResourceOwnScopeValidator, FooInputDto>();

        var executor = await services
            .AddGraphQL()
            .AddQueryType<QueryType>()
            .AddFairyBread()
            .BuildRequestExecutorAsync();

        // Act
        var result = await executor.ExecuteAsync(Query);

        // Assert
        var errors = result.ExpectOperationResult().Errors;
        Assert.True(errors is null || errors.Count == 0);
        Assert.Equal(1, tracker.AsyncDisposals);
    }

    // An omitted or null optional argument cannot be validated, so FairyBread should skip it
    // without creating a scope or instantiating its validators.
    [Fact]
    public async Task Null_Argument_Does_Not_Resolve_OwnScope_Validator()
    {
        // Arrange
        var tracker = new DisposalTracker();
        var services = new ServiceCollection();
        services.AddSingleton(tracker);
        services.AddScoped<TrackedAsyncDisposable>();
        services.AddValidator<AsyncResourceOwnScopeValidator, FooInputDto>();

        var executor = await services
            .AddGraphQL()
            .AddQueryType<OptionalQueryType>()
            .AddFairyBread()
            .BuildRequestExecutorAsync();

        // Act
        var result = await executor.ExecuteAsync("query { readOptional }");

        // Assert
        var errors = result.ExpectOperationResult().Errors;
        Assert.True(errors is null || errors.Count == 0);
        Assert.Equal(0, tracker.Constructions);
        Assert.Equal(0, tracker.AsyncDisposals);
    }

    public class ThrowingAfterScopeValidatorProvider : DefaultValidatorProvider
    {
        private readonly IServiceScope _mockScope;

        public ThrowingAfterScopeValidatorProvider(
            IValidatorRegistry validatorRegistry,
            IServiceScope mockScope)
            : base(validatorRegistry)
        {
            _mockScope = mockScope;
        }

        public override IEnumerable<ResolvedValidator> GetValidators(
            IMiddlewareContext context, IInputValueDefinition argument)
        {
            yield return new ResolvedValidator(
                new RequiresOwnScopeValidator(),
                _mockScope);

            throw new InvalidOperationException("resolution failed after a scope was created");
        }
    }

    public class AssertingScopageValidatorProvider : DefaultValidatorProvider
    {
        public AssertingScopageValidatorProvider(IValidatorRegistry validatorRegistry)
            : base(validatorRegistry) { }

        public override IEnumerable<ResolvedValidator> GetValidators(IMiddlewareContext context, IInputValueDefinition argument)
        {
            var validators = base.GetValidators(context, argument).ToList();

            var standardValidator = validators.Single(v => v.Validator is StandardValidator);
            var anotherStandardValidator = validators.Single(v => v.Validator is AnotherStandardValidator);
            Assert.Null(standardValidator.Scope);
            Assert.Null(anotherStandardValidator.Scope);
            Assert.Equal(standardValidator.Scope, anotherStandardValidator.Scope);

            var ownScopeValidator = validators.Single(v => v.Validator is RequiresOwnScopeValidator);
            Assert.NotNull(ownScopeValidator.Scope);
            Assert.NotEqual(standardValidator.Scope, ownScopeValidator.Scope);

            var anotherOwnScopeValidator = validators.Single(v => v.Validator is AnotherRequiresOwnScopeValidator);
            Assert.NotNull(anotherOwnScopeValidator.Scope);
            Assert.NotEqual(standardValidator.Scope, anotherOwnScopeValidator.Scope);

            Assert.NotEqual(ownScopeValidator.Scope, anotherOwnScopeValidator.Scope);

            return validators;
        }
    }

    public class ScopeMockingValidatorProvider : DefaultValidatorProvider
    {
        private readonly IServiceScope _mockScope;

        public ScopeMockingValidatorProvider(
            IValidatorRegistry validatorRegistry,
            IServiceScope mockScope)
            : base(validatorRegistry)
        {
            _mockScope = mockScope;
        }

        public override IEnumerable<ResolvedValidator> GetValidators(
            IMiddlewareContext context, IInputValueDefinition argument)
        {
            yield return new ResolvedValidator(
                new RequiresOwnScopeValidator(),
                _mockScope);
        }
    }

#pragma warning disable CA1822 // Mark members as static
    public class QueryType
    {
        public string Read(FooInputDto foo) => $"{foo};";
    }

    public class MutationType
    {
        public string Write(FooInputDto foo) => $"{foo};";
    }

    public class FooInputDto
    {
        public int SomeInteger { get; set; }

        public string SomeString { get; set; } = "";

        public override string ToString() =>
            $"SomeInteger: {SomeInteger}, " +
            $"SomeString: {SomeString}";
    }

    public class StandardValidator : AbstractValidator<FooInputDto>
    {
        public StandardValidator()
        {
            RuleFor(x => x.SomeInteger)
                .GreaterThanOrEqualTo(50);
        }
    }

    public class AnotherStandardValidator : AbstractValidator<FooInputDto>
    {
        public AnotherStandardValidator()
        {
            RuleFor(x => x.SomeInteger)
                .GreaterThanOrEqualTo(100);
        }
    }

    public class RequiresOwnScopeValidator
        : AbstractValidator<FooInputDto>, IRequiresOwnScopeValidator
    {
        public RequiresOwnScopeValidator()
        {
            RuleFor(x => x.SomeInteger)
                .GreaterThanOrEqualTo(999);
        }
    }

    public class AnotherRequiresOwnScopeValidator
        : AbstractValidator<FooInputDto>, IRequiresOwnScopeValidator
    {
        public AnotherRequiresOwnScopeValidator()
        {
            RuleFor(x => x.SomeInteger)
                .GreaterThanOrEqualTo(9999);
        }
    }

    public class OptionalQueryType
    {
        public string ReadOptional(FooInputDto? foo) => $"{foo};";
    }

    public class DisposalTracker
    {
        public int Constructions { get; set; }
        public int SyncDisposals { get; set; }
        public int AsyncDisposals { get; set; }
    }

    public sealed class TrackedDisposable : IDisposable
    {
        private readonly DisposalTracker _tracker;

        public TrackedDisposable(DisposalTracker tracker)
        {
            _tracker = tracker;
            _tracker.Constructions++;
        }

        public void Dispose() => _tracker.SyncDisposals++;
    }

    public sealed class TrackedAsyncDisposable : IAsyncDisposable
    {
        private readonly DisposalTracker _tracker;

        public TrackedAsyncDisposable(DisposalTracker tracker)
        {
            _tracker = tracker;
            _tracker.Constructions++;
        }

        public ValueTask DisposeAsync()
        {
            _tracker.AsyncDisposals++;
            return ValueTask.CompletedTask;
        }
    }

    public class ThrowingConstructorOwnScopeValidator
        : AbstractValidator<FooInputDto>, IRequiresOwnScopeValidator
    {
        public ThrowingConstructorOwnScopeValidator(TrackedDisposable _)
        {
            throw new InvalidOperationException("validator construction failed");
        }
    }

    public class AsyncResourceOwnScopeValidator
        : AbstractValidator<FooInputDto>, IRequiresOwnScopeValidator
    {
        public AsyncResourceOwnScopeValidator(TrackedAsyncDisposable _)
        {
            RuleFor(x => x.SomeInteger).GreaterThan(0);
        }
    }
}
