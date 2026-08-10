namespace FairyBread;

/// <summary>
/// Settings for FairyBread, configured via the callback on
/// <c>AddFairyBread</c>.
/// </summary>
public interface IFairyBreadOptions
{
    /// <summary>
    /// If true, FairyBread will throw on startup if no validators are found.
    /// This is <c>true</c> by default to avoid an accidental release with no validators
    /// that continues to function silently but would obviously be very dangerous.
    /// </summary>
    bool ThrowIfNoValidatorsFound { get; set; }

    /// <summary>
    /// A function that evaluates an argument during schema building.
    /// If it returns true, validation will occur on this argument at runtime, else it won't.
    /// The default implementation always returns <c>true</c>.
    /// </summary>
    Func<ObjectTypeConfiguration, ObjectFieldConfiguration, ArgumentConfiguration, bool> ShouldValidateArgument { get; set; }

    /// <summary>
    /// If true, the rejected input value is reported back to the client in the
    /// <c>attemptedValue</c> error extension. Set this to <c>false</c> if arguments can carry
    /// credentials or personal data that shouldn't be echoed into responses or error logs.
    /// This is <c>true</c> by default to preserve the existing error shape.
    /// </summary>
    bool IncludeAttemptedValueInErrors { get; set; }
}
