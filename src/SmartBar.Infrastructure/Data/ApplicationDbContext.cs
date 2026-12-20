using SmartBar.Domain.Features.CashRegister.Entities;
using SmartBar.Infrastructure.Data.Converters;
using SmartBar.Infrastructure.Data.Sequences;
using Microsoft.EntityFrameworkCore;
using System.Reflection;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using SmartBar.Application.Common.Interfaces;
using SmartBar.Infrastructure.Identity;
using SmartBar.Domain.Features.Catalog.Entities;
using SmartBar.Domain.Features.CustomerCredits.Entities;
using SmartBar.Domain.Features.Customers.Entities;
using SmartBar.Domain.Features.Purchasing.Entities;
using SmartBar.Domain.Features.Sales.Entities;
using SmartBar.Domain.Features.Settings.Entities;
using SmartBar.Domain.Features.Stock.Entities;
using SmartBar.Domain.Features.Users.Entities;

namespace SmartBar.Infrastructure.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>, IApplicationDbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<CustomerCreditInvoice> CustomerCreditInvoices => Set<CustomerCreditInvoice>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseLine> PurchaseLines => Set<PurchaseLine>();
    public DbSet<SupplierPayment> SupplierPayments => Set<SupplierPayment>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderLine> OrderLines => Set<OrderLine>();
    public DbSet<OrderPayment> OrderPayments => Set<OrderPayment>();
    public DbSet<StockItem> StockItems => Set<StockItem>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<OpenBottle> OpenBottles => Set<OpenBottle>();
    public DbSet<AppSettings> AppSettings => Set<AppSettings>();
    public DbSet<CashSession> CashSessions => Set<CashSession>();
    public DbSet<CashMovement> CashMovements => Set<CashMovement>();
    DbSet<User> IApplicationDbContext.Users => Set<User>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();

    /// <summary>
    /// Saves in one transaction, with the stock snapshot of the saved stock movements.
    /// The owner of a changed owned entity is saved as modified (<see cref="OwnedEntities"/>).
    /// Unique and foreign key violations become a <see cref="Domain.Exceptions.ConflictException"/>.
    /// </summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        OwnedEntities.MarkOwnersModified(ChangeTracker);

        try
        {
            return await SaveWithStockSnapshotAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateException exception) when (DatabaseErrors.Translate(exception, Model) is { } conflict)
        {
            throw conflict;
        }
    }

    private async Task<int> SaveWithStockSnapshotAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken)
    {
        var stockDeltas = StockSnapshot.PendingDeltas(this);
        if (stockDeltas.Count == 0)
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        await using var ownTransaction = Database.CurrentTransaction is null
            ? await Database.BeginTransactionAsync(cancellationToken)
            : null;

        var result = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        await StockSnapshot.ApplyAsync(this, stockDeltas, cancellationToken);

        if (ownTransaction is not null)
            await ownTransaction.CommitAsync(cancellationToken);

        return result;
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        if (StockSnapshot.PendingDeltas(this).Count > 0)
            throw new InvalidOperationException("Stock movements must be saved with SaveChangesAsync.");

        OwnedEntities.MarkOwnersModified(ChangeTracker);

        try
        {
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }
        catch (DbUpdateException exception) when (DatabaseErrors.Translate(exception, Model) is { } conflict)
        {
            throw conflict;
        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<NullableUtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
        SequenceNames.Configure(builder);

        // EF: never generate Ids.
        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            var idProperty = entityType.FindProperty("Id");
            if (idProperty is not null && idProperty.ClrType == typeof(Guid))
            {
                idProperty.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never;
            }
        }
    }
}
