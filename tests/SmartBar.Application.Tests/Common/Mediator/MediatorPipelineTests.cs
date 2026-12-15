using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Common.Mediator;
using SmartBar.Application.Features.Customers.Commands.UpdateCustomer;
using SmartBar.Application.Features.Sales.Orders.Commands.CreateOrder;

namespace SmartBar.Application.Tests.Common.Mediator;

/// <summary>
/// End-to-end checks of the real DI registration: requests sent through ISender
/// must go through the pipeline behaviours (validation) before reaching the handler.
/// </summary>
public class MediatorPipelineTests
{
    private readonly IApplicationDbContext _context = Substitute.For<IApplicationDbContext>();

    private ISender CreateSender()
    {
        var services = new ServiceCollection();
        services.AddApplicationServices();
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddSingleton(Substitute.For<IUser>());
        services.AddSingleton(Substitute.For<IIdentityService>());
        services.AddSingleton(_context);
        services.AddSingleton(Substitute.For<INumberSequence>());

        return services.BuildServiceProvider().CreateScope().ServiceProvider.GetRequiredService<ISender>();
    }

    [Fact]
    public async Task Send_RequestWithResponse_Invalid_ThrowsValidationException_BeforeHandler()
    {
        var sender = CreateSender();

        await Assert.ThrowsAsync<ValidationException>(() =>
            sender.Send(new CreateOrderCommand { Label = "" }));

        _ = _context.DidNotReceive().Orders;
    }

    [Fact]
    public async Task Send_VoidRequest_Invalid_ThrowsValidationException_BeforeHandler()
    {
        var sender = CreateSender();

        await Assert.ThrowsAsync<ValidationException>(() =>
            sender.Send(new UpdateCustomerCommand { Id = Guid.Empty, DisplayName = "" }));

        _ = _context.DidNotReceive().Customers;
    }
}
