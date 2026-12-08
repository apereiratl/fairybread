using HotChocolate.CostAnalysis;
using HotChocolate.CostAnalysis.Types;

namespace FairyBread.Tests;

public class CostAnalyzerTests
{
    private static async Task<IRequestExecutor> GetRequestExecutorAsync(
        bool addCostAnalyzerFirst = true,
        Action<CostOptions>? configureCost = null)
    {
        var services = new ServiceCollection();
        services.AddValidator<PayloadValidator, PayloadInput>();

        var builder = services
            .AddGraphQL()
            .AddQueryType<Query>();

        if (addCostAnalyzerFirst)
        {
            builder
                .AddCostAnalyzer()
                .AddFairyBread();
        }
        else
        {
            builder
                .AddFairyBread()
                .AddCostAnalyzer();
        }

        if (configureCost is not null)
        {
            builder.ModifyCostOptions(configureCost);
        }

        return await builder.BuildRequestExecutorAsync();
    }

    // In HC 16.8, CostTypeInterceptor runs after every other type interceptor. Attaching
    // validation middleware to an existing field must not affect its resolver cost classification.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Validation_Middleware_Does_Not_Alter_Field_Costs(bool addCostAnalyzerFirst)
    {
        // Arrange
        var executor = await GetRequestExecutorAsync(addCostAnalyzerFirst);
        var query = executor.Schema.Types.GetType<ObjectType>("Query");

        // Act
        var pureCost = query.Fields["pureValidated"].Directives
            .FirstOrDefault(d => d.Type.Name == "cost")
            ?.ToValue<CostDirective>()
            ?.Weight;
        var asyncCost = query.Fields["asyncValidated"].Directives
            .FirstOrDefault(d => d.Type.Name == "cost")
            ?.ToValue<CostDirective>()
            ?.Weight;
        var explicitCost = query.Fields["explicitCostValidated"].Directives
            .FirstOrDefault(d => d.Type.Name == "cost")
            ?.ToValue<CostDirective>()
            ?.Weight;

        // Assert
        Assert.Null(pureCost);
        Assert.Equal(10.0, asyncCost);
        Assert.Equal(5.0, explicitCost);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Validation_Still_Runs_With_CostAnalyzer_Enabled(bool addCostAnalyzerFirst)
    {
        // Arrange
        var executor = await GetRequestExecutorAsync(addCostAnalyzerFirst);

        // Act
        var invalidResult = await executor.ExecuteAsync(
            """query { pureValidated(input: { name: "" }) }""");
        var validResult = await executor.ExecuteAsync(
            """query { asyncValidated(input: { name: "ok" }) }""");

        // Assert
        var errors = invalidResult.ExpectOperationResult().Errors;
        Assert.NotNull(errors);
        Assert.Contains(errors!, e => e.Message == PayloadValidator.Message);

        var validErrors = validResult.ExpectOperationResult().Errors;
        Assert.True(validErrors is null || validErrors.Count == 0);
    }

    [Fact]
    public async Task CostAnalyzer_Rejects_Over_Budget_Query_Before_Validation()
    {
        // Arrange
        var executor = await GetRequestExecutorAsync(configureCost: options =>
        {
            options.MaxFieldCost = 5;
        });

        // Act
        var result = await executor.ExecuteAsync(
            """query { asyncValidated(input: { name: "" }) }""");

        // Assert
        var errors = result.ExpectOperationResult().Errors;
        Assert.NotNull(errors);
        Assert.Contains(errors!, e => e.Code == "HC0047");
        Assert.DoesNotContain(errors!, e => e.Message == PayloadValidator.Message);
    }

#pragma warning disable CA1822 // Mark members as static
    public class Query
    {
        public string PureValidated(PayloadInput input) => input.Name;

        public Task<string> AsyncValidated(PayloadInput input) => Task.FromResult(input.Name);

        [Cost(5)]
        public Task<string> ExplicitCostValidated(PayloadInput input) => Task.FromResult(input.Name);
    }
#pragma warning restore CA1822

    public class PayloadInput
    {
        public string Name { get; set; } = "";
    }

    public class PayloadValidator : AbstractValidator<PayloadInput>
    {
        public const string Message = "name is required";

        public PayloadValidator()
        {
            RuleFor(x => x.Name)
                .NotEmpty()
                .WithMessage(Message);
        }
    }
}
