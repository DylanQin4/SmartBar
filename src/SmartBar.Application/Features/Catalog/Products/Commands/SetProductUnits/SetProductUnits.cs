using SmartBar.Application.Common.Interfaces;
using SmartBar.Domain.Features.Catalog.Entities;
using SmartBar.Domain.Features.Catalog.Enums;

namespace SmartBar.Application.Features.Catalog.Products.Commands.SetProductUnits;

public record ProductUnitInput(
    UnitOfMeasure Unit,
    decimal QuantityInBaseUnit,
    decimal? SellingPrice,
    decimal? NightPrice);

/// <summary>Replaces all alternative units of a product (e.g. Pack = 20 pieces).</summary>
public record SetProductUnitsCommand : IRequest
{
    public Guid ProductId { get; init; }
    public IReadOnlyList<ProductUnitInput> Units { get; init; } = [];
}

public class SetProductUnitsCommandValidator : AbstractValidator<SetProductUnitsCommand>
{
    public SetProductUnitsCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();

        RuleFor(x => x.Units)
            .Must(units => units.Select(u => u.Unit).Distinct().Count() == units.Count)
            .WithMessage("Each unit can only be declared once.");

        RuleForEach(x => x.Units).ChildRules(unit =>
        {
            unit.RuleFor(u => u.Unit).IsInEnum();
            unit.RuleFor(u => u.QuantityInBaseUnit).GreaterThan(1);
            unit.RuleFor(u => u.SellingPrice).GreaterThan(0).When(u => u.SellingPrice.HasValue);
            unit.RuleFor(u => u.NightPrice).GreaterThan(0).When(u => u.NightPrice.HasValue);
            unit.RuleFor(u => u.NightPrice).Null()
                .When(u => u.SellingPrice is null)
                .WithMessage("A night price requires a selling price.");
        });
    }
}

public class SetProductUnitsCommandHandler(IApplicationDbContext context)
    : IRequestHandler<SetProductUnitsCommand>
{
    public async Task Handle(SetProductUnitsCommand request, CancellationToken cancellationToken)
    {
        var product = await context.Products
            .SingleOrDefaultAsync(p => p.Id == request.ProductId, cancellationToken);

        Guard.Against.NotFound(request.ProductId, product);

        if (request.Units.Any(u => u.Unit == product.BaseUnit))
            throw new ValidationException(
                [new FluentValidation.Results.ValidationFailure(nameof(request.Units),
                    $"{product.BaseUnit} is the base unit and cannot be declared again.")]);

        product.SetUnits(request.Units.Select(u =>
            ProductUnit.Create(u.Unit, u.QuantityInBaseUnit, u.SellingPrice, u.NightPrice)));

        await context.SaveChangesAsync(cancellationToken);
    }
}
