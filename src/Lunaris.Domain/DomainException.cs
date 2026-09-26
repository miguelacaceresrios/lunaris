namespace Lunaris.Domain;

/// <summary>A business rule was violated. Maps to a 4xx at the API boundary.</summary>
public sealed class DomainException : Exception
{
    public DomainException() { }

    public DomainException(string message) : base(message) { }

    public DomainException(string message, Exception innerException) : base(message, innerException) { }
}
