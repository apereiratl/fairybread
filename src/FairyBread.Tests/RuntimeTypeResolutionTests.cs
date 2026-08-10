namespace FairyBread.Tests;

public class RuntimeTypeResolutionTests
{
    private static async Task<IRequestExecutor> GetRequestExecutorAsync()
    {
        var services = new ServiceCollection();
        services.AddValidator<ColourValidator, Colour>();

        return await services
            .AddGraphQL()
            .AddQueryType<QueryType>()
            .AddFairyBread()
            .BuildRequestExecutorAsync();
    }

    // Enum arguments declared by schema type have no CLR parameter to fall back on, and the
    // old reflection walk had no branch for enums at all, so they were silently unvalidated.
    [Fact]
    public async Task Should_Validate_Enum_Args_Declared_By_Schema_Type()
    {
        // Arrange
        var executor = await GetRequestExecutorAsync();

        // Act
        var result = await executor.ExecuteAsync("query { enumArg(colour: RED) }");

        // Assert
        var errors = result.ExpectOperationResult().Errors;
        Assert.NotNull(errors);
        Assert.Contains(errors!, e => e.Message == ColourValidator.Message);
    }

    public enum Colour
    {
        Red,
        Green
    }

    public class ColourValidator : AbstractValidator<Colour>
    {
        public const string Message = "red is not allowed";

        public ColourValidator()
        {
            RuleFor(x => x)
                .NotEqual(Colour.Red)
                .WithMessage(Message);
        }
    }

    public class QueryType : ObjectType
    {
        protected override void Configure(IObjectTypeDescriptor descriptor)
        {
            descriptor.Name("Query");

            descriptor
                .Field("enumArg")
                .Argument("colour", arg => arg.Type<NonNullType<EnumType<Colour>>>())
                .Type<StringType>()
                .Resolve("ok");
        }
    }
}
