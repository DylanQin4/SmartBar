using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SmartBar.Application.Features.Purchasing.Suppliers.Commands.CreateSupplier;
using SmartBar.Application.Features.Purchasing.Suppliers.Commands.DeactivateSupplier;
using SmartBar.Application.Features.Purchasing.Suppliers.Commands.UpdateSupplier;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Exceptions;

namespace SmartBar.Application.IntegrationTests.Features.Purchasing.Commands;

[Collection(PostgresCollection.Name)]
public class SupplierCommandTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private async Task<Guid> Create(string name, string? phone = null)
    {
        using var ctx = Database.CreateContext();
        return await new CreateSupplierCommandHandler(ctx)
            .Handle(new CreateSupplierCommand { Name = name, Phone = phone }, CancellationToken.None);
    }

    [Fact]
    public async Task Create_SameNameSavedMeanwhile_IsConflictAndKeepsOneRow()
    {
        await Create("Star");

        var conflict = await Assert.ThrowsAsync<ConflictException>(() => Create(" Star "));

        Assert.Equal("A Supplier with this Name already exists.", conflict.Message);
        using var verify = Database.CreateContext();
        Assert.Equal(1, await verify.Suppliers.CountAsync(s => s.Name == "Star"));
    }

    [Fact]
    public async Task Update_ToANameSavedMeanwhile_IsConflictAndKeepsTheOldName()
    {
        await Create("Star");
        var otherId = await Create("Jirama");

        using (var ctx = Database.CreateContext())
        {
            await Assert.ThrowsAsync<ConflictException>(() => new UpdateSupplierCommandHandler(ctx)
                .Handle(new UpdateSupplierCommand { Id = otherId, Name = "Star" }, CancellationToken.None));
        }

        using var verify = Database.CreateContext();
        Assert.Equal("Jirama", (await verify.Suppliers.SingleAsync(s => s.Id == otherId)).Name);
    }

    [Fact]
    public async Task Validators_RefuseATrimmedDuplicate_AndAcceptKeepingTheSameName()
    {
        var id = await Create("Star");
        using var ctx = Database.CreateContext();

        var create = await new CreateSupplierCommandValidator(ctx).ValidateAsync(new CreateSupplierCommand { Name = "  Star " });
        var update = await new UpdateSupplierCommandValidator(ctx).ValidateAsync(new UpdateSupplierCommand { Id = id, Name = " Star" });

        Assert.False(create.IsValid);
        Assert.True(update.IsValid);
    }

    [Fact]
    public async Task Validators_MissingName_IsAValidationErrorNotACrash()
    {
        var id = await Create("Star");
        using var ctx = Database.CreateContext();

        var create = await new CreateSupplierCommandValidator(ctx).ValidateAsync(new CreateSupplierCommand { Name = null! });
        var update = await new UpdateSupplierCommandValidator(ctx).ValidateAsync(new UpdateSupplierCommand { Id = id, Name = null! });

        Assert.False(create.IsValid);
        Assert.False(update.IsValid);
    }

    [Fact]
    public async Task Migration_RenamesExistingDuplicateNamesBeforeMakingThemUnique()
    {
        using var ctx = Database.CreateContext();
        var migrator = ctx.Database.GetService<IMigrator>();
        await migrator.MigrateAsync("20261221145406_PurchaseOrderConcurrency");
        var ids = new List<Guid>();
        foreach (var _ in Enumerable.Range(0, 3))
        {
            var supplier = SmartBar.Domain.Features.Purchasing.Entities.Supplier.Create("Star", null);
            ctx.Suppliers.Add(supplier);
            ids.Add(supplier.Id);
        }
        await ctx.SaveChangesAsync();
        await ctx.Database.ExecuteSqlAsync($"UPDATE \"Suppliers\" SET \"Name\" = ' Star ' WHERE \"Id\" = {ids[0]}");

        await migrator.MigrateAsync("20261221145430_SupplierUniqueName");

        using var verify = Database.CreateContext();
        var names = await verify.Suppliers.Where(s => ids.Contains(s.Id)).Select(s => s.Name).OrderBy(n => n).ToListAsync();
        Assert.Equal(["Star", "Star (2)", "Star (3)"], names);
        await Assert.ThrowsAsync<ConflictException>(() => Create("Star"));
    }

    [Fact]
    public async Task Update_And_Deactivate_AreSaved()
    {
        var id = await Create("Star", "034");

        using (var ctx = Database.CreateContext())
        {
            await new UpdateSupplierCommandHandler(ctx)
                .Handle(new UpdateSupplierCommand { Id = id, Name = " Star Madagascar ", Phone = " " }, CancellationToken.None);
            await new DeactivateSupplierCommandHandler(ctx).Handle(new DeactivateSupplierCommand(id), CancellationToken.None);
        }

        using var verify = Database.CreateContext();
        var supplier = await verify.Suppliers.SingleAsync(s => s.Id == id);
        Assert.Equal("Star Madagascar", supplier.Name);
        Assert.Null(supplier.Phone);
        Assert.False(supplier.IsActive);
    }

    [Fact]
    public async Task UnknownIds_AreNotFound()
    {
        using var ctx = Database.CreateContext();
        var id = Guid.NewGuid();

        await Assert.ThrowsAsync<Ardalis.GuardClauses.NotFoundException>(() => new UpdateSupplierCommandHandler(ctx)
            .Handle(new UpdateSupplierCommand { Id = id, Name = "X" }, CancellationToken.None));
        await Assert.ThrowsAsync<Ardalis.GuardClauses.NotFoundException>(() => new DeactivateSupplierCommandHandler(ctx)
            .Handle(new DeactivateSupplierCommand(id), CancellationToken.None));
    }
}
