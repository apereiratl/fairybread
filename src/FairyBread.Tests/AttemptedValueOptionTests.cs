namespace FairyBread.Tests;

public class AttemptedValueOptionTests
{
    private const string Query = @"query { read(foo: { secret: ""hunter2"" }) }";

    private static async Task<IRequestExecutor> GetRequestExecutorAsync(
        Action<IFairyBreadOptions>? configureOptions = null)
    {
        var services = new ServiceCollection();
        services.AddValidator<FooInputDtoValidator, FooInputDto>();

        return await services
            .AddGraphQL()
            .AddQueryType<QueryType>()
            .AddFairyBread(options => configureOptions?.Invoke(options))
            .BuildRequestExecutorAsync();
    }

    private static IReadOnlyDictionary<string, object?> SingleErrorExtensions(IExecutionResult result)
    {
        var errors = result.ExpectOperationResult().Errors;
        Assert.NotNull(errors);
        var error = Assert.Single(errors!);
        Assert.NotNull(error.Extensions);
        return error.Extensions!;
    }

    [Fact]
    public async Task Includes_AttemptedValue_By_Default()
    {
        // Arrange
        var executor = await GetRequestExecutorAsync();

        // Act
        var extensions = SingleErrorExtensions(await executor.ExecuteAsync(Query));

        // Assert
        Assert.Equal("hunter2", extensions["attemptedValue"]);
    }

    [Fact]
    public async Task Omits_AttemptedValue_When_Disabled()
    {
        // Arrange
        var executor = await GetRequestExecutorAsync(o => o.IncludeAttemptedValueInErrors = false);

        // Act
        var extensions = SingleErrorExtensions(await executor.ExecuteAsync(Query));

        // Assert
        Assert.False(extensions.ContainsKey("attemptedValue"));

        // The value also travels in the placeholder values, so it has to be gone from there too.
        var placeholders = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(
            extensions["formattedMessagePlaceholderValues"]);
        Assert.False(placeholders.ContainsKey("PropertyValue"));
        Assert.DoesNotContain("hunter2", string.Join(",", placeholders.Select(p => $"{p.Key}={p.Value}")));
    }

#pragma warning disable CA1822 // Mark members as static
    public class QueryType
    {
        public string Read(FooInputDto foo) => $"{foo};";
    }

    public class FooInputDto
    {
        public string Secret { get; set; } = "";
    }

    public class FooInputDtoValidator : AbstractValidator<FooInputDto>
    {
        public FooInputDtoValidator()
        {
            RuleFor(x => x.Secret).Equal("expected");
        }
    }
}
