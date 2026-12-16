using Microsoft.Extensions.Logging;
using SmartBar.Application.Common.Interfaces;

namespace SmartBar.Application.Common.Behaviours;

public class LoggingBehaviour<TRequest, TResponse>(ILogger<TRequest> logger, IUser user)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        logger.LogInformation("Request: {Name} {@UserId} {@Request}", typeof(TRequest).Name, user.Id ?? string.Empty, RequestLog.Loggable(request));

        return await next(cancellationToken);
    }
}
