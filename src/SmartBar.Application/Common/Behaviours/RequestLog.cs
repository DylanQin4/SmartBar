using SmartBar.Application.Common.Interfaces;

namespace SmartBar.Application.Common.Behaviours;

public static class RequestLog
{
    public const string Redacted = "[redacted]";

    public static object Loggable<TRequest>(TRequest request) where TRequest : notnull
        => request is ISensitiveRequest ? Redacted : request;
}
