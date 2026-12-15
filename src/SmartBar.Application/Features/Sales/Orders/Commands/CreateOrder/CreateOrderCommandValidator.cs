namespace SmartBar.Application.Features.Sales.Orders.Commands.CreateOrder;

public class CreateOrderCommandValidator : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderCommandValidator()
    {
        RuleFor(x => x.Label)
            .NotEmpty()
            .MaximumLength(200);

        When(x => x.CustomerId is not null, () =>
        {
            RuleFor(x => x.CustomerId!.Value).NotEmpty();
        });
    }
}
