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

        RuleFor(x => x)
            .Must(x => x.CustomerId is null || x.NewCustomer is null)
            .WithName(nameof(CloseOrderCommand.CustomerId))
            .WithMessage("Give either an existing customer or a new one, not both.");

        When(x => x.NewCustomer is not null, () =>
        {
            RuleFor(x => x.NewCustomer!.DisplayName).NotEmpty().MaximumLength(200);
            RuleFor(x => x.NewCustomer!.PhoneNumber).MaximumLength(30);
        });
    }
}
