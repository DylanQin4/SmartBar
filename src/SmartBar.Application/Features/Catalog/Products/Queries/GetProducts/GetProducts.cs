using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.Catalog.Products.Mappers;
using SmartBar.Domain.Features.Catalog.Enums;

namespace SmartBar.Application.Features.Catalog.Products.Queries.GetProducts;

/// <param name="Search">Matches name (contains, case-insensitive), code or barcode (exact). Used by the barcode scanner.</param>
public record GetProductsQuery(
    bool ActiveOnly = true,
    ProductType? Type = null,
    Guid? CategoryId = null,
    string? Search = null) : IRequest<IReadOnlyCollection<ProductDto>>;

public class GetProductsQueryHandler(IApplicationDbContext context)
    : IRequestHandler<GetProductsQuery, IReadOnlyCollection<ProductDto>>
{
    public async Task<IReadOnlyCollection<ProductDto>> Handle(GetProductsQuery request, CancellationToken cancellationToken)
    {
        var query = context.Products.AsNoTracking();

        if (request.ActiveOnly)
            query = query.Where(p => p.IsActive);

        if (request.Type is not null)
            query = query.Where(p => p.Type == request.Type);

        if (request.CategoryId is not null)
            query = query.Where(p => p.CategoryId == request.CategoryId);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            var lowered = search.ToLower();
            query = query.Where(p =>
                p.Name.ToLower().Contains(lowered) || p.Code == search || p.Barcode == search);
        }

        var products = await query
            .OrderBy(p => p.Name)
            .ToListAsync(cancellationToken);

        return products.Select(p => p.ToDto()).ToList();
    }
}
