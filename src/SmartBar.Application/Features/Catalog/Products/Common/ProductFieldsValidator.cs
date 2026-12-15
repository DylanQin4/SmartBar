using SmartBar.Application.Common.Interfaces;
using SmartBar.Domain.Features.Catalog.Entities;
using SmartBar.Domain.Features.Catalog.Enums;

namespace SmartBar.Application.Features.Catalog.Products.Common;

public abstract class ProductFieldsValidator<T> : AbstractValidator<T> where T : IProductFields
{
    protected readonly IApplicationDbContext Context;

    protected ProductFieldsValidator(IApplicationDbContext context)
    {
        Context = context;

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(Product.NameMaxLength)
            .MustAsync((model, name, ct) => IsUniqueName(model, name, ct))
            .WithMessage("A product with this name already exists.");

        RuleFor(x => x.Barcode)
            .MaximumLength(Product.BarcodeMaxLength)
            .MustAsync((model, barcode, ct) => IsUniqueBarcode(model, barcode!, ct))
            .When(x => !string.IsNullOrWhiteSpace(x.Barcode))
            .WithMessage("A product with this barcode already exists.");

        RuleFor(x => x.CategoryId)
            .NotEmpty()
            .MustAsync((id, ct) => Context.Categories.AnyAsync(c => c.Id == id, ct))
            .WithMessage("Category not found.");

        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.BaseUnit).IsInEnum();
        RuleFor(x => x.SellingPrice).GreaterThan(0);
        RuleFor(x => x.NightPrice).GreaterThan(0).When(x => x.NightPrice.HasValue);
        RuleFor(x => x.LowStockThreshold).GreaterThanOrEqualTo(0);

        When(x => x.Type == ProductType.Alcohol, () =>
        {
            RuleFor(x => x.BaseUnit)
                .Equal(UnitOfMeasure.Bottle)
                .WithMessage("Alcohol products must use Bottle as base unit.");
            RuleFor(x => x.BottleVolumeMl).NotNull().GreaterThan(0);
            RuleFor(x => x.PourBottlePrice).NotNull().GreaterThan(0);
        }).Otherwise(() =>
        {
            RuleFor(x => x.BottleVolumeMl).Null()
                .WithMessage("Bottle volume is only allowed for alcohol products.");
            RuleFor(x => x.PourBottlePrice).Null()
                .WithMessage("Pour bottle price is only allowed for alcohol products.");
        });
    }

    /// <summary>Id of the product being edited (excluded from uniqueness checks), or null on creation.</summary>
    protected abstract Guid? ExistingId(T model);

    private Task<bool> IsUniqueName(T model, string name, CancellationToken ct)
    {
        var id = ExistingId(model);
        var trimmed = name.Trim();
        return Context.Products.AllAsync(p => p.Id == id || p.Name != trimmed, ct);
    }

    private Task<bool> IsUniqueBarcode(T model, string barcode, CancellationToken ct)
    {
        var id = ExistingId(model);
        var trimmed = barcode.Trim();
        return Context.Products.AllAsync(p => p.Id == id || p.Barcode != trimmed, ct);
    }
}
