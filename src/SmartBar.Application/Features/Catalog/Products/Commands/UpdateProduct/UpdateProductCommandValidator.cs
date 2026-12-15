using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.Catalog.Products.Common;

namespace SmartBar.Application.Features.Catalog.Products.Commands.UpdateProduct;

public class UpdateProductCommandValidator(IApplicationDbContext context)
    : ProductFieldsValidator<UpdateProductCommand>(context)
{
    protected override Guid? ExistingId(UpdateProductCommand model) => model.Id;
}
