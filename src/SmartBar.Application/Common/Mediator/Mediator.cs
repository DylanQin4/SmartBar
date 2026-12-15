using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;

namespace SmartBar.Application.Common.Mediator;

/// <summary>Return type used to run void requests through the same pipeline.</summary>
public readonly record struct Unit
{
    public static readonly Unit Value = new();
}

public class Mediator(IServiceProvider serviceProvider) : ISender
{
    private static readonly ConcurrentDictionary<Type, object> Wrappers = new();

    public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var wrapper = (RequestHandlerWrapper<TResponse>)Wrappers.GetOrAdd(
            request.GetType(),
            static (requestType, responseType) => Activator.CreateInstance(
                typeof(RequestHandlerWrapper<,>).MakeGenericType(requestType, responseType))!,
            typeof(TResponse));

        return wrapper.Handle(request, serviceProvider, cancellationToken);
    }

    public Task Send(IRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var wrapper = (VoidRequestHandlerWrapper)Wrappers.GetOrAdd(
            request.GetType(),
            static requestType => Activator.CreateInstance(
                typeof(VoidRequestHandlerWrapper<>).MakeGenericType(requestType))!);

        return wrapper.Handle(request, serviceProvider, cancellationToken);
    }

    // Behaviors are resolved with the concrete request type so that
    // ValidationBehaviour finds IValidator<TConcreteRequest>.
    private static Task<TResponse> RunPipeline<TRequest, TResponse>(
        TRequest request,
        IServiceProvider serviceProvider,
        RequestHandlerDelegate<TResponse> handler,
        CancellationToken cancellationToken)
        where TRequest : notnull
    {
        var pipeline = handler;

        foreach (var behavior in serviceProvider.GetServices<IPipelineBehavior<TRequest, TResponse>>().Reverse())
        {
            var next = pipeline;
            pipeline = ct => behavior.Handle(request, next, ct);
        }

        return pipeline(cancellationToken);
    }

    private abstract class RequestHandlerWrapper<TResponse>
    {
        public abstract Task<TResponse> Handle(object request, IServiceProvider serviceProvider, CancellationToken cancellationToken);
    }

    private sealed class RequestHandlerWrapper<TRequest, TResponse> : RequestHandlerWrapper<TResponse>
        where TRequest : IRequest<TResponse>
    {
        public override Task<TResponse> Handle(object request, IServiceProvider serviceProvider, CancellationToken cancellationToken)
        {
            var typedRequest = (TRequest)request;
            var handler = serviceProvider.GetRequiredService<IRequestHandler<TRequest, TResponse>>();

            return RunPipeline<TRequest, TResponse>(
                typedRequest, serviceProvider, ct => handler.Handle(typedRequest, ct), cancellationToken);
        }
    }

    private abstract class VoidRequestHandlerWrapper
    {
        public abstract Task Handle(object request, IServiceProvider serviceProvider, CancellationToken cancellationToken);
    }

    private sealed class VoidRequestHandlerWrapper<TRequest> : VoidRequestHandlerWrapper
        where TRequest : IRequest
    {
        public override Task Handle(object request, IServiceProvider serviceProvider, CancellationToken cancellationToken)
        {
            var typedRequest = (TRequest)request;
            var handler = serviceProvider.GetRequiredService<IRequestHandler<TRequest>>();

            return RunPipeline<TRequest, Unit>(
                typedRequest,
                serviceProvider,
                async ct =>
                {
                    await handler.Handle(typedRequest, ct);
                    return Unit.Value;
                },
                cancellationToken);
        }
    }
}
