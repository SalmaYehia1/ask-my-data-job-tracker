namespace AskMyData.Api.Exceptions;

public class LlmExtractionException : Exception
{
    public LlmExtractionException(string message, Exception? inner = null) : base(message, inner) { }
}