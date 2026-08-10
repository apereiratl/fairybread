namespace FairyBread;

/// <summary>
/// Maintains a registry of implicit validators
/// keyed by the target runtime type for validation.
/// </summary>
public interface IValidatorRegistry
{
    /// <summary>
    /// Implicit validators keyed by the runtime type they validate. Populated once during
    /// startup from the registered <see cref="IValidator{T}"/> services.
    /// </summary>
    Dictionary<Type, List<ValidatorDescriptor>> Cache { get; }
}
