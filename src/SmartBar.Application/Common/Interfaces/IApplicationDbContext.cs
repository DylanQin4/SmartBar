using SmartBar.Domain.Features.CashRegister.Entities;
using SmartBar.Domain.Features.Catalog.Entities;
using SmartBar.Domain.Features.CustomerCredits.Entities;
using SmartBar.Domain.Features.Customers.Entities;
using SmartBar.Domain.Features.Purchasing.Entities;
using SmartBar.Domain.Features.Sales.Entities;
using SmartBar.Domain.Features.Settings.Entities;
using SmartBar.Domain.Features.Stock.Entities;
using SmartBar.Domain.Features.Users.Entities;

namespace SmartBar.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    DbSet<Category> Categories { get; }
    DbSet<Product> Products { get; }
    DbSet<Customer> Customers { get; }
    DbSet<CustomerCreditInvoice> CustomerCreditInvoices { get; }
    DbSet<Supplier> Suppliers { get; }
    DbSet<PurchaseOrder> PurchaseOrders { get; }
    DbSet<PurchaseLine> PurchaseLines { get; }
    DbSet<SupplierPayment> SupplierPayments { get; }
    DbSet<Order> Orders { get; }
    DbSet<OrderLine> OrderLines { get; }
    DbSet<OrderPayment> OrderPayments { get; }
    DbSet<StockItem> StockItems { get; }
    DbSet<StockMovement> StockMovements { get; }
    DbSet<OpenBottle> OpenBottles { get; }
    DbSet<AppSettings> AppSettings { get; }
    DbSet<CashSession> CashSessions { get; }
    DbSet<CashMovement> CashMovements { get; }
    DbSet<User> Users { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
