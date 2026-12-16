using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartBar.API.Services;
using SmartBar.Application.Common.Mediator;
using SmartBar.Application.Features.Catalog.Products.Commands.CreateProduct;
using SmartBar.Application.Features.Catalog.Products.Commands.DeactivateProduct;
using SmartBar.Application.Features.Catalog.Products.Commands.SetProductUnits;
using SmartBar.Application.Features.Catalog.Products.Commands.UpdateProduct;
using SmartBar.Application.Features.Catalog.Products.Queries.GetProductById;
using SmartBar.Application.Features.Catalog.Products.Queries.GetProducts;
using SmartBar.Domain.Features.Catalog.Enums;

namespace SmartBar.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyCollection<ProductDto>>> GetAll(
        [FromQuery] bool activeOnly = true,
        [FromQuery] ProductType? type = null,
        [FromQuery] Guid? categoryId = null,
        [FromQuery] string? search = null,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetProductsQuery(activeOnly, type, categoryId, search), cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProductDetailDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetProductByIdQuery(id), cancellationToken);
        return Ok(result);
    }

    [Authorize(Roles = AuthorizationRoles.StockManagers)]
    [HttpPost]
    public async Task<ActionResult<Guid>> Create(CreateProductCommand command, CancellationToken cancellationToken)
    {
        var id = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id }, id);
    }

    [Authorize(Roles = AuthorizationRoles.StockManagers)]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, UpdateProductCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest("Route id does not match command id.");

        await sender.Send(command, cancellationToken);
        return NoContent();
    }

    [Authorize(Roles = AuthorizationRoles.StockManagers)]
    [HttpPut("{id:guid}/units")]
    public async Task<IActionResult> SetUnits(Guid id, SetProductUnitsCommand command, CancellationToken cancellationToken)
    {
        if (id != command.ProductId)
            return BadRequest("Route id does not match command product id.");

        await sender.Send(command, cancellationToken);
        return NoContent();
    }

    [Authorize(Roles = AuthorizationRoles.StockManagers)]
    [HttpPut("{id:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new DeactivateProductCommand(id), cancellationToken);
        return NoContent();
    }
}
