using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.Catalog.Products.Common;

namespace SmartBar.Application.Features.Catalog.Products.Commands.CreateProduct;

public class CreateProductCommandValidator(IApplicationDbContext context)
    : ProductFieldsValidator<CreateProductCommand>(context)
{
    protected override Guid? ExistingId(CreateProductCommand model) => null;
}
