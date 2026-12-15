using SmartBar.Application.Common.Interfaces;
using SmartBar.Domain.Exceptions;

namespace SmartBar.Application.Features.Catalog.Categories.Commands.DeleteCategory;

public record DeleteCategoryCommand(Guid Id) : IRequest;

public class DeleteCategoryCommandHandler(IApplicationDbContext context)
    : IRequestHandler<DeleteCategoryCommand>
{
    public async Task Handle(DeleteCategoryCommand request, CancellationToken cancellationToken)
    {
        var entity = await context.Categories
            .Where(c => c.Id == request.Id)
            .SingleOrDefaultAsync(cancellationToken);

        Guard.Against.NotFound(request.Id, entity);

        if (await context.Products.AnyAsync(p => p.CategoryId == request.Id, cancellationToken))
            throw new ConflictException("This category is used by at least one product and cannot be deleted.");

        context.Categories.Remove(entity);
        await context.SaveChangesAsync(cancellationToken);
    }
}
