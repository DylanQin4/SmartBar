namespace SmartBar.Application.Features.Sales.Orders.Commands.CloseOrder;

public class CloseOrderCommandValidator : AbstractValidator<CloseOrderCommand>
{
    public CloseOrderCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();

        When(x => x.CustomerId is not null, () =>
        {
            RuleFor(x => x.CustomerId!.Value).NotEmpty();
        });
    }
}
