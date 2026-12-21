using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SmartBar.API.Services;
using SmartBar.Application.Common.Security;
using SmartBar.Application.Common.Mediator;
using SmartBar.Application.Features.Sales.Orders.Commands.AddOrderLine;
using SmartBar.Application.Features.Sales.Orders.Commands.AddOrderPayment;
using SmartBar.Application.Features.Sales.Orders.Commands.CloseOrder;
using SmartBar.Application.Features.Sales.Orders.Commands.CreateOrder;
using SmartBar.Application.Features.Sales.Orders.Commands.RemoveOrderLine;
using SmartBar.Application.Features.Sales.Orders.Queries.GetOrderById;
using SmartBar.Application.Features.Sales.Orders.Queries.GetOrders;
using SmartBar.Domain.Features.CashRegister.Enums;
using SmartBar.Domain.Features.Sales.Enums;

namespace SmartBar.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = AuthorizationRoles.Cashiers)]
public class OrdersController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyCollection<OrderDto>>> GetAll(
        [FromQuery] OrderStatus? status,
        [FromQuery] string? label,
        [FromQuery] DateOnly? openedDate,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetOrdersQuery(status, label, openedDate), cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OrderDetailDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetOrderByIdQuery(id), cancellationToken);
        return Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<Guid>> Create(CreateOrderCommand command, CancellationToken cancellationToken)
    {
        var id = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id }, id);
    }

    [HttpPost("{id:guid}/lines")]
    public async Task<ActionResult<Guid>> AddLine(Guid id, AddOrderLineCommand command, CancellationToken cancellationToken)
    {
        if (id != command.OrderId)
            return BadRequest("Route id does not match command order id.");

        var lineId = await sender.Send(command, cancellationToken);
        return Ok(lineId);
    }

    [HttpDelete("{id:guid}/lines/{lineId:guid}")]
    [EnableRateLimiting(RateLimitPolicies.Authentication)]
    public async Task<IActionResult> RemoveLine(Guid id, Guid lineId, [FromBody] ApprovalCredentials? approval, CancellationToken cancellationToken)
    {
        await sender.Send(new RemoveOrderLineCommand(id, lineId, approval), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/payments")]
    public async Task<ActionResult<Guid>> AddPayment(Guid id, AddOrderPaymentRequest request, CancellationToken cancellationToken)
    {
        var paymentId = await sender.Send(
            new AddOrderPaymentCommand { OrderId = id, Amount = request.Amount, Method = request.Method },
            cancellationToken);
        return Ok(paymentId);
    }

    [HttpPut("{id:guid}/close")]
    public async Task<ActionResult<CloseOrderResult>> Close(Guid id, [FromBody] CloseOrderRequest? request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new CloseOrderCommand
            {
                OrderId = id,
                CustomerId = request?.CustomerId,
                NewCustomer = request?.NewCustomer
            },
            cancellationToken);
        return Ok(result);
    }
}

public record AddOrderPaymentRequest(decimal Amount, PaymentMethod Method);

public record CloseOrderRequest(Guid? CustomerId, NewCustomerInput? NewCustomer);
