namespace EduHub.Services.Exceptions;

/// <summary>Resource missing, or not visible to the caller (IDOR-safe: foreign resources look absent).</summary>
public class NotFoundException : Exception
{
    public NotFoundException(string message = "The requested resource was not found.") : base(message) { }
}

/// <summary>Caller is authenticated but not permitted to perform the operation.</summary>
public class ForbiddenException : Exception
{
    public ForbiddenException(string message = "You are not allowed to perform this action.") : base(message) { }
}
