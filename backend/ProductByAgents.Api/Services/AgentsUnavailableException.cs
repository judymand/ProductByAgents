namespace ProductByAgents.Api.Services;

public sealed class AgentsUnavailableException(string message, int statusCode, Exception? innerException = null)
    : Exception(message, innerException)
{
    public int StatusCode { get; } = statusCode;
}
