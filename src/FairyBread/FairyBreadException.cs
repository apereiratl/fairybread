namespace FairyBread;

/// <summary>
/// Thrown when FairyBread is misconfigured, so that these can be caught separately from
/// exceptions raised by HotChocolate, FluentValidation or your own validators.
/// </summary>
public class FairyBreadException : Exception
{
    /// <summary>
    /// Instantiates a new <see cref="FairyBreadException"/>.
    /// </summary>
    public FairyBreadException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Instantiates a new <see cref="FairyBreadException"/> wrapping an underlying cause.
    /// </summary>
    public FairyBreadException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
