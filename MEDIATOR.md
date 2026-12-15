# Custom Mediator — Detailed Explanation

> **Mise à jour (phase 0)** : `Mediator.Send` passe désormais par des wrappers génériques
> (`RequestHandlerWrapper<TRequest, TResponse>`) : les behaviors sont résolus avec le **type concret**
> de la requête (`IPipelineBehavior<CreateOrderCommand, Guid>`), ce qui permet à `ValidationBehaviour`
> de trouver les validateurs. Les requêtes sans retour (`IRequest`) traversent le même pipeline avec
> `TResponse = Unit`. Les extraits de `Mediator.cs` ci-dessous décrivent l'ancienne version.


This document explains line by line the custom mediator implementation that replaces MediatR. Zero external dependency, same CQRS pattern.

---

## 1. IRequest.cs — Marker Interfaces

```csharp
namespace SmartBar.Application.Common.Mediator;

public interface IRequest;

public interface IRequest<out TResponse>;
```

**`IRequest`** — Marker interface for commands that return nothing (void). Example: `DeleteCategoryCommand`, `UpdateCategoryCommand`. The handler just does its work without returning a value.

**`IRequest<out TResponse>`** — Marker interface for commands/queries that return a result. The `out` keyword means the type is **covariant**: if `Dog` inherits `Animal`, then `IRequest<Dog>` can be used where `IRequest<Animal>` is expected. Example: `CreateCategoryCommand : IRequest<Guid>` returns the new entity's id, `GetCategoriesQuery : IRequest<IReadOnlyCollection<CategoryDto>>` returns a list.

These interfaces carry no logic. Their only purpose is to **tag** a class so the mediator knows how to route it to the correct handler.

---

## 2. IRequestHandler.cs — Handler Contracts

```csharp
namespace SmartBar.Application.Common.Mediator;

public interface IRequestHandler<in TRequest> where TRequest : IRequest
{
    Task Handle(TRequest request, CancellationToken cancellationToken);
}
```

**`IRequestHandler<in TRequest>`** — Contract for handlers that process a command without returning anything. The `in` keyword means the type is **contravariant**: the handler consumes the request. `where TRequest : IRequest` ensures you can only handle types marked with our `IRequest` interface.

The `Handle` method receives:
- `request` — the command/query object with all the data
- `cancellationToken` — allows the caller to cancel the operation (e.g., user closes the browser)

Returns `Task` (void async).

```csharp
public interface IRequestHandler<in TRequest, TResponse> where TRequest : IRequest<TResponse>
{
    Task<TResponse> Handle(TRequest request, CancellationToken cancellationToken);
}
```

**`IRequestHandler<in TRequest, TResponse>`** — Same thing but returns a value. `where TRequest : IRequest<TResponse>` ensures type safety: a `CreateCategoryCommand : IRequest<Guid>` can only be handled by an `IRequestHandler<CreateCategoryCommand, Guid>`, never by an `IRequestHandler<CreateCategoryCommand, string>`.

---

## 3. IPipelineBehavior.cs — Middleware Contracts

```csharp
namespace SmartBar.Application.Common.Mediator;

public delegate Task<TResponse> RequestHandlerDelegate<TResponse>(CancellationToken cancellationToken);
```

**`RequestHandlerDelegate<TResponse>`** — A delegate (function pointer) that represents "the next step in the pipeline". It takes a `CancellationToken` and returns `Task<TResponse>`. When a behavior calls `next(cancellationToken)`, it's calling this delegate, which either invokes the next behavior or the actual handler at the end of the chain.

```csharp
public interface IPipelineBehavior<in TRequest, TResponse> where TRequest : notnull
{
    Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken);
}
```

**`IPipelineBehavior<in TRequest, TResponse>`** — Contract for pipeline middlewares. Each behavior receives:
- `request` — the command/query being processed
- `next` — a delegate to call the next step (next behavior or the handler)
- `cancellationToken` — for cancellation

A behavior can:
- **Do something before** the handler (logging, validation)
- **Call `next`** to continue the pipeline
- **Do something after** the handler (performance timing)
- **Not call `next`** at all to short-circuit (validation failure throws before reaching the handler)
- **Wrap `next` in try/catch** to handle exceptions

This is the same concept as ASP.NET middleware, but for MediatR-style command/query dispatch.

---

## 4. ISender.cs — Dispatch Interface

```csharp
namespace SmartBar.Application.Common.Mediator;

public interface ISender
{
    Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default);
    Task Send(IRequest request, CancellationToken cancellationToken = default);
}
```

**`ISender`** — The interface injected into controllers. It has two overloads:

- **`Send<TResponse>(IRequest<TResponse>)`** — For requests that return a value. The compiler infers `TResponse` from the request type. When you write `sender.Send(new CreateCategoryCommand { ... })`, the compiler knows `TResponse = Guid` because `CreateCategoryCommand : IRequest<Guid>`.

- **`Send(IRequest)`** — For void requests (commands with no return value).

`cancellationToken = default` means the caller can omit it if they don't need cancellation.

Controllers only depend on this interface, never on the concrete `Mediator` class. This is Dependency Inversion (the D in SOLID).

---

## 5. Mediator.cs — The Core Implementation

```csharp
using Microsoft.Extensions.DependencyInjection;

namespace SmartBar.Application.Common.Mediator;

public class Mediator(IServiceProvider serviceProvider) : ISender
{
```

**Primary constructor** that receives the DI container (`IServiceProvider`). This is how the mediator resolves handlers and behaviors at runtime. Registered as `Scoped` in DI so it shares the same scope as the HTTP request.

### Send with response (queries, create commands)

```csharp
    public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        var requestType = request.GetType();
```

`request.GetType()` gets the **concrete runtime type** (e.g., `CreateCategoryCommand`), not the interface type. This is necessary because `request` is typed as `IRequest<TResponse>` at compile time.

```csharp
        var handlerType = typeof(IRequestHandler<,>).MakeGenericType(requestType, typeof(TResponse));
```

Constructs the handler interface type at runtime. If `requestType = CreateCategoryCommand` and `TResponse = Guid`, this produces `IRequestHandler<CreateCategoryCommand, Guid>`. `MakeGenericType` is the reflection API for filling in generic type parameters.

```csharp
        var handler = serviceProvider.GetRequiredService(handlerType);
```

Asks the DI container: "give me the class registered for `IRequestHandler<CreateCategoryCommand, Guid>`". Returns the `CreateCategoryCommandHandler` instance. Throws `InvalidOperationException` if no handler is registered (fail fast, easy to debug).

```csharp
        var behaviors = serviceProvider
            .GetServices<IPipelineBehavior<IRequest<TResponse>, TResponse>>()
            .Reverse()
            .ToList();
```

Gets all registered pipeline behaviors. `.Reverse()` is needed because we build the pipeline from inside out: the last behavior registered wraps closest to the handler, the first one is the outermost wrapper. After reversing, iteration builds the correct nesting order.

```csharp
        RequestHandlerDelegate<TResponse> pipeline = (ct) =>
        {
            var method = handlerType.GetMethod("Handle")!;
            return (Task<TResponse>)method.Invoke(handler, [request, ct])!;
        };
```

The **innermost layer** of the pipeline: a delegate that calls the actual handler's `Handle` method via reflection. `method.Invoke(handler, [request, ct])` is equivalent to `handler.Handle(request, ct)` but works with runtime types. This is the "end of the line" — if no behaviors exist, this delegate is called directly.

```csharp
        foreach (var behavior in behaviors)
        {
            var current = pipeline;
            pipeline = (ct) => behavior.Handle(request, current, ct);
        }
```

**Wraps each behavior around the pipeline.** On each iteration:
1. `current` captures the existing pipeline (either the handler or the previously wrapped behavior)
2. `pipeline` becomes a new delegate that calls `behavior.Handle(request, current, ct)`
3. When that behavior calls `next(ct)`, it invokes `current`, which is the previous layer

After the loop, `pipeline` is the outermost behavior. Calling it triggers the full chain:
```
LoggingBehaviour → ValidationBehaviour → UnhandledExceptionBehaviour → Handler
```

```csharp
        return pipeline(cancellationToken);
    }
```

Starts the pipeline. The response bubbles back through each behavior in reverse order.

### Send without response (update, delete commands)

```csharp
    public Task Send(IRequest request, CancellationToken cancellationToken = default)
    {
        var requestType = request.GetType();
        var handlerType = typeof(IRequestHandler<>).MakeGenericType(requestType);
        var handler = serviceProvider.GetRequiredService(handlerType);

        var method = handlerType.GetMethod("Handle")!;
        return (Task)method.Invoke(handler, [request, cancellationToken])!;
    }
```

Same logic but simpler: no pipeline behaviors (they only apply to requests with responses), no return value. Resolves `IRequestHandler<DeleteCategoryCommand>`, calls `Handle` via reflection, returns the `Task`.

---

## 6. DependencyInjection.cs — Auto-Registration

```csharp
public static IServiceCollection AddApplicationServices(this IServiceCollection services)
{
    var assembly = Assembly.GetExecutingAssembly();
```

Gets the Application assembly — the one containing all handlers, validators, and behaviors.

```csharp
    services.AddScoped<ISender, SmartBar.Application.Common.Mediator.Mediator>();
```

Registers our mediator. `Scoped` = one instance per HTTP request, so it shares the same DI scope as DbContext and other scoped services.

```csharp
    services.AddTransient(typeof(IPipelineBehavior<,>), typeof(LoggingBehaviour<,>));
    services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehaviour<,>));
    services.AddTransient(typeof(IPipelineBehavior<,>), typeof(UnhandledExceptionBehaviour<,>));
```

Registers behaviors as **open generics**. `typeof(IPipelineBehavior<,>)` means "for any TRequest, TResponse". The DI container will close the generic types at resolution time. Order matters: Logging runs first (outermost), then Validation, then UnhandledException (innermost, closest to handler).

```csharp
    services.AddHandlersFromAssembly(assembly);
    services.AddValidatorsFromAssembly(assembly);
```

Calls our two auto-scan methods.

### AddHandlersFromAssembly

```csharp
private static void AddHandlersFromAssembly(this IServiceCollection services, Assembly assembly)
{
    var handlerTypes = assembly.GetTypes()
```

Gets every type defined in the assembly (all classes, interfaces, structs, enums).

```csharp
        .Where(t => t is { IsAbstract: false, IsInterface: false })
```

Filters out abstract classes and interfaces — we only want concrete implementations that can be instantiated.

```csharp
        .SelectMany(t => t.GetInterfaces()
            .Where(i => i.IsGenericType &&
                (i.GetGenericTypeDefinition() == typeof(IRequestHandler<>) ||
                 i.GetGenericTypeDefinition() == typeof(IRequestHandler<,>)))
```

For each concrete class, gets all its interfaces, then keeps only those that are `IRequestHandler<T>` or `IRequestHandler<T, TResponse>`. `GetGenericTypeDefinition()` strips the type parameters to compare the "shape" of the generic type.

```csharp
            .Select(i => (ServiceType: i, ImplementationType: t)));
```

Creates a tuple: (interface to register as, concrete class to resolve to). Example: `(IRequestHandler<CreateCategoryCommand, Guid>, CreateCategoryCommandHandler)`.

```csharp
    foreach (var (serviceType, implementationType) in handlerTypes)
    {
        services.AddTransient(serviceType, implementationType);
    }
```

Registers each handler as `Transient` (new instance per resolution). This is the standard lifetime for stateless handlers.

### AddValidatorsFromAssembly

```csharp
private static void AddValidatorsFromAssembly(this IServiceCollection services, Assembly assembly)
{
    var validatorTypes = assembly.GetTypes()
        .Where(t => t is { IsAbstract: false, IsInterface: false })
        .SelectMany(t => t.GetInterfaces()
            .Where(i => i.IsGenericType &&
                i.GetGenericTypeDefinition() == typeof(IValidator<>))
            .Select(i => (ServiceType: i, ImplementationType: t)));
```

Exact same pattern but scans for `IValidator<T>` (FluentValidation interface).

```csharp
    foreach (var (serviceType, implementationType) in validatorTypes)
    {
        services.AddScoped(serviceType, implementationType);
    }
```

Registered as `Scoped` instead of `Transient` because validators inject `IApplicationDbContext` (which is scoped). A transient service cannot depend on a scoped service in the default DI container — it would throw at runtime.

---

## How the Full Pipeline Works

When a controller calls `sender.Send(new CreateCategoryCommand { Name = "Drinks" })`:

```
1. Mediator.Send() is called
2. Resolves IRequestHandler<CreateCategoryCommand, Guid> → CreateCategoryCommandHandler
3. Resolves all IPipelineBehavior<,> → [Logging, Validation, UnhandledException]
4. Builds pipeline (inside out):
   - Start: handler.Handle(request, ct)
   - Wrap with UnhandledException
   - Wrap with Validation
   - Wrap with Logging
5. Executes pipeline:
   LoggingBehaviour.Handle()
     → logs "Request: CreateCategoryCommand user-123 admin {...}"
     → calls next()
       → ValidationBehaviour.Handle()
         → runs CreateCategoryCommandValidator
         → if errors: throws ValidationException (pipeline stops)
         → if valid: calls next()
           → UnhandledExceptionBehaviour.Handle()
             → try { calls next() }
               → CreateCategoryCommandHandler.Handle()
                 → creates entity, saves to DB, returns Guid
             → catch { logs error, rethrow }
6. Guid bubbles back to the controller
```
