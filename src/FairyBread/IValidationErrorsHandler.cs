namespace FairyBread;

/// <summary>
/// Turns failed validations into errors on the GraphQL execution result.
/// Implement this to change how validation failures are reported.
/// </summary>
public interface IValidationErrorsHandler
{
    /// <summary>
    /// Reports the given failed validations. Called once per field, only when at least one
    /// validator failed; the field resolver is not called afterwards.
    /// </summary>
    void Handle(
        IMiddlewareContext context,
        IEnumerable<ArgumentValidationResult> invalidResults);
}
