using System.Net;

namespace UnderCover.Agent.Api;

// The backend answered, but refused the request. The message is its reason.
public sealed class ApiException(HttpStatusCode statusCode, string reason) : Exception(reason)
{
    public HttpStatusCode StatusCode { get; } = statusCode;
}
