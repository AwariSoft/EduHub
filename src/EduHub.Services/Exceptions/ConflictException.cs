namespace EduHub.Services.Exceptions;

/// <summary>The resource changed since the caller loaded it (optimistic concurrency).</summary>
public class ConflictException : Exception
{
    public ConflictException(string message = "The resource was changed by someone else. Reload and try again.") : base(message) { }
}
