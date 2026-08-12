namespace FairyBread.Tests;

public class InjectorFailureTests
{
    // Anything thrown while working out an argument's validators is wrapped so the message
    // names the argument, field and type. Nothing else in the build reports which one broke.
    [Fact]
    public async Task Validator_Lookup_Failure_Is_Wrapped_In_FairyBreadException()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddSingleton<IValidatorRegistry, ThrowingValidatorRegistry>();

        // Act
        var thrown = await Assert.ThrowsAnyAsync<Exception>(async () =>
            await services
                .AddGraphQL()
                .AddQueryType<QueryType>()
                // Introspection runs through the injector too, including the __type and
                // __schema fields grafted onto Query, so narrow it to the field under test.
                .AddFairyBread(options =>
                    options.ShouldValidateArgument = (_, fieldDef, _) => fieldDef.Name == "read")
                .BuildRequestExecutorAsync());

        // Assert
        var fairyBreadException = Flatten(thrown).OfType<FairyBreadException>().FirstOrDefault();
        Assert.NotNull(fairyBreadException);
        Assert.Contains("'number'", fairyBreadException!.Message);
        Assert.Contains("'read'", fairyBreadException.Message);
        Assert.Contains("'Query'", fairyBreadException.Message);
        Assert.IsType<ThrowingValidatorRegistry.BoomException>(fairyBreadException.InnerException);
    }

    // HotChocolate re-wraps build failures, so the FairyBreadException can sit behind a
    // SchemaException's error list or an AggregateException rather than a plain inner chain.
    private static IEnumerable<Exception> Flatten(Exception? exception)
    {
        while (exception is not null)
        {
            yield return exception;

            if (exception is AggregateException aggregate)
            {
                foreach (var inner in aggregate.InnerExceptions.SelectMany(Flatten))
                {
                    yield return inner;
                }

                yield break;
            }

            if (exception is SchemaException schema)
            {
                foreach (var inner in schema.Errors.Select(error => error.Exception).SelectMany(Flatten))
                {
                    yield return inner;
                }

                yield break;
            }

            exception = exception.InnerException;
        }
    }

    public class ThrowingValidatorRegistry : IValidatorRegistry
    {
        public Dictionary<Type, List<ValidatorDescriptor>> Cache => throw new BoomException();

        public class BoomException : Exception
        {
        }
    }

    public class QueryType : ObjectType
    {
        protected override void Configure(IObjectTypeDescriptor descriptor)
        {
            descriptor.Name("Query");

            descriptor
                .Field("read")
                .Argument("number", arg => arg.Type<NonNullType<IntType>>())
                .Type<StringType>()
                .Resolve("ok");
        }
    }
}
