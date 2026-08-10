namespace FairyBread;

/// <summary>
/// The default <see cref="IFairyBreadOptions"/>. Every member is virtual, so you can subclass
/// this rather than implement the interface from scratch.
/// </summary>
public class DefaultFairyBreadOptions : IFairyBreadOptions
{
    /// <inheritdoc/>
    public virtual bool ThrowIfNoValidatorsFound { get; set; } = true;

    /// <inheritdoc/>
    public Func<ObjectTypeConfiguration, ObjectFieldConfiguration, ArgumentConfiguration, bool> ShouldValidateArgument { get; set; }
        = (o, f, a) => true;

    /// <inheritdoc/>
    public virtual bool IncludeAttemptedValueInErrors { get; set; } = true;
}
