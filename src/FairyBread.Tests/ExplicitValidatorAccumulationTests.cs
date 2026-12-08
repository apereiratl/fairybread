namespace FairyBread.Tests;

public class ExplicitValidatorAccumulationTests
{
    private static async Task<IRequestExecutor> GetRequestExecutorAsync<TQuery>()
        where TQuery : ObjectType, new()
    {
        var services = new ServiceCollection();
        services.AddValidator<EvenValidator, int>();
        services.AddValidator<PositiveValidator, int>();

        return await services
            .AddGraphQL()
            .AddQueryType<TQuery>()
            .AddFairyBread()
            .BuildRequestExecutorAsync();
    }

    // A second ValidateWith has to append to what the argument already carries. If it replaced,
    // only the validator named last would run.
    [Fact]
    public async Task ValidateWith_Called_Twice_Accumulates()
    {
        // Arrange
        var executor = await GetRequestExecutorAsync<AccumulateQueryType>();

        // Act
        var result = await executor.ExecuteAsync("query { read(number: -3) }");

        // Assert
        var errors = result.ExpectOperationResult().Errors;
        Assert.NotNull(errors);
        Assert.Equal(1, errors!.Count(e => e.Message == EvenValidator.Message));
        Assert.Equal(1, errors!.Count(e => e.Message == PositiveValidator.Message));
    }

    // Naming the same validator twice must not report the failure twice. Both ValidateWith and
    // the injector drop repeats, so this holds even if one of them stops doing it.
    [Fact]
    public async Task ValidateWith_Repeating_A_Validator_Reports_It_Once()
    {
        // Arrange
        var executor = await GetRequestExecutorAsync<RepeatQueryType>();

        // Act
        var result = await executor.ExecuteAsync("query { read(number: -3) }");

        // Assert
        var errors = result.ExpectOperationResult().Errors;
        Assert.NotNull(errors);
        Assert.Equal(1, errors!.Count(e => e.Message == EvenValidator.Message));
    }

    [Fact]
    public async Task Multiple_ValidateAttributes_Accumulate()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddValidator<EvenValidator, int>();
        services.AddValidator<PositiveValidator, int>();

        var executor = await services
            .AddGraphQL()
            .AddQueryType<MultipleAttributesQuery>()
            .AddFairyBread()
            .BuildRequestExecutorAsync();

        // Act
        var result = await executor.ExecuteAsync("query { read(number: -3) }");

        // Assert
        var errors = result.ExpectOperationResult().Errors;
        Assert.NotNull(errors);
        Assert.Equal(1, errors!.Count(e => e.Message == EvenValidator.Message));
        Assert.Equal(1, errors!.Count(e => e.Message == PositiveValidator.Message));
    }

    public class AccumulateQueryType : ObjectType
    {
        protected override void Configure(IObjectTypeDescriptor descriptor)
        {
            descriptor.Name("Query");

            descriptor
                .Field("read")
                .Argument("number", arg => arg
                    .Type<NonNullType<IntType>>()
                    .ValidateWith<EvenValidator>()
                    .ValidateWith<PositiveValidator>())
                .Type<StringType>()
                .Resolve("ok");
        }
    }

    public class RepeatQueryType : ObjectType
    {
        protected override void Configure(IObjectTypeDescriptor descriptor)
        {
            descriptor.Name("Query");

            descriptor
                .Field("read")
                .Argument("number", arg => arg
                    .Type<NonNullType<IntType>>()
                    .ValidateWith<EvenValidator>()
                    .ValidateWith(typeof(EvenValidator), typeof(EvenValidator)))
                .Type<StringType>()
                .Resolve("ok");
        }
    }

    public class EvenValidator : AbstractValidator<int>, IExplicitUsageOnlyValidator
    {
        public const string Message = "must be even";

        public EvenValidator()
        {
            RuleFor(x => x).Must(number => number % 2 == 0).WithMessage(Message);
        }
    }

    public class PositiveValidator : AbstractValidator<int>, IExplicitUsageOnlyValidator
    {
        public const string Message = "must be positive";

        public PositiveValidator()
        {
            RuleFor(x => x).GreaterThan(0).WithMessage(Message);
        }
    }

#pragma warning disable CA1822 // Mark members as static
    public class MultipleAttributesQuery
    {
        public string Read(
            [Validate(typeof(EvenValidator))]
            [Validate(typeof(PositiveValidator))]
            int number) => number.ToString();
    }
#pragma warning restore CA1822
}
