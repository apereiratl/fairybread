namespace FairyBread;

/// <summary>
/// Thrown when FairyBread is misconfigured, so that these can be caught separately from
/// exceptions raised by HotChocolate, FluentValidation or your own validators.
/// </summary>
public class FairyBreadException : Exception
{
    public FairyBreadException(string message)
        : base(message)
    {
    }

    public FairyBreadException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
