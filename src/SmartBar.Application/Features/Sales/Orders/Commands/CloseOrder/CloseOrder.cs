using SmartBar.Application.Common.Interfaces;
using SmartBar.Domain.Features.CustomerCredits.Entities;
using SmartBar.Domain.Features.Sales.Enums;

namespace SmartBar.Application.Features.Sales.Orders.Commands.CloseOrder;

public record CloseOrderCommand : IRequest<CloseOrderResult>
{
    public Guid OrderId { get; init; }
    public Guid? CustomerId { get; init; }
}

public record CloseOrderResult(
    OrderStatus Status,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal RemainingAmount,
    bool CustomerCreditCreated,
    Guid? CustomerCreditInvoiceId);

public class CloseOrderCommandHandler(IApplicationDbContext context)
    : IRequestHandler<CloseOrderCommand, CloseOrderResult>
{
    public async Task<CloseOrderResult> Handle(CloseOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await context.Orders
            .Include(o => o.Lines)
            .SingleOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken);

        Guard.Against.NotFound(request.OrderId, order);

        Guid? customerCreditInvoiceId = null;
        var customerCreditCreated = false;

        if (request.CustomerId is not null)
        {
            var customer = await context.Customers
                .SingleOrDefaultAsync(x => x.Id == request.CustomerId.Value, cancellationToken);

            Guard.Against.NotFound(request.CustomerId.Value, customer);

            if (!customer.IsActive)
                throw new InvalidOperationException("Customer must be active to create customer credit");

            order.AssignCustomer(customer.Id);
        }

        if (order.RemainingAmount.Amount > 0)
        {
            if (order.CustomerId is null)
                throw new ValidationException("CustomerId is required when closing an order with remaining amount.");

            var customer = await context.Customers
                .SingleOrDefaultAsync(x => x.Id == order.CustomerId.Value, cancellationToken);

            Guard.Against.NotFound(order.CustomerId.Value, customer);

            if (!customer.IsActive)
                throw new InvalidOperationException("Customer must be active to create customer credit");

            var invoice = CustomerCreditInvoice.Create(
                order.Id,
                order.CustomerId.Value,
                order.Number,
                order.TotalNet,
                order.PaidAmount,
                order.RemainingAmount);

            context.CustomerCreditInvoices.Add(invoice);
            customerCreditInvoiceId = invoice.Id;
            customerCreditCreated = true;
        }

        order.Close();

        await context.SaveChangesAsync(cancellationToken);

        return new CloseOrderResult(
            order.Status,
            order.TotalNet.Amount,
            order.PaidAmount.Amount,
            order.RemainingAmount.Amount,
            customerCreditCreated,
            customerCreditInvoiceId);
    }
}
