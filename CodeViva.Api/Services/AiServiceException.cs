namespace CodeViva.Api.Services;

// Holds a user-friendly error message when an AI call fails (never exposes secrets or code).
public class AiServiceException : Exception
{
    public AiServiceException(string friendlyMessage, Exception? innerException = null)
        : base(friendlyMessage, innerException)
    {
    }
}

