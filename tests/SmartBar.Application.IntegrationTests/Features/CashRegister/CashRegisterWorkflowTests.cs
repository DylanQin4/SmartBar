using NSubstitute;
using SmartBar.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using SmartBar.Application.Features.CashRegister.Commands.AddCashTransfer;
using SmartBar.Application.Features.CashRegister.Commands.CloseCashSession;
using SmartBar.Application.Features.CashRegister.Commands.OpenCashSession;
using SmartBar.Application.Features.CashRegister.Queries.GetCashSessions;
using SmartBar.Application.Features.CashRegister.Queries.GetCurrentCashSession;
using SmartBar.Application.Features.CashRegister.Services;
using SmartBar.Application.Features.Sales.Orders.Commands.CloseOrder;
using SmartBar.Application.Features.Sales.Orders.Commands.CreateOrder;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.CashRegister.Enums;
using SmartBar.Infrastructure.Data;

namespace SmartBar.Application.IntegrationTests.Features.CashRegister;

[Collection(PostgresCollection.Name)]
public class CashRegisterWorkflowTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly TimeProvider Clock = new FixedTimeProvider(DayTimeUtc);

    private async Task<Guid> Open(decimal openingFloat = 50_000)
    {
        using var ctx = Database.CreateContext();
        return await new OpenCashSessionCommandHandler(ctx, User, Clock)
            .Handle(new OpenCashSessionCommand { OpeningFloat = openingFloat }, CancellationToken.None);
    }

    private async Task Transfer(CashDirection direction, decimal amount, string notes)
    {
        using var ctx = Database.CreateContext();
        await new AddCashTransferCommandHandler(ctx, Register(ctx))
            .Handle(new AddCashTransferCommand { Direction = direction, Amount = amount, Notes = notes }, CancellationToken.None);
    }

    private static ICashRegister Register(ApplicationDbContext ctx) => new CashRegisterService(ctx, Clock);

    private Task Close(ApplicationDbContext ctx, Guid id, decimal counted)
        => new CloseCashSessionCommandHandler(ctx, User, Approved(), Clock)
            .Handle(new CloseCashSessionCommand { Id = id, CountedCash = counted }, CancellationToken.None);

    [Fact]
    public async Task FullDay_OpenTransferClose_ComputesVariance()
    {
        var id = await Open(50_000);
        await Transfer(CashDirection.In, 50_000, "Banque");
        await Transfer(CashDirection.Out, 20_000, "Armoire");

        using (var ctx = Database.CreateContext())
        {
            var current = await new GetCurrentCashSessionQueryHandler(ctx).Handle(new GetCurrentCashSessionQuery(), CancellationToken.None);
            Assert.NotNull(current);
            Assert.Equal(80_000, current.Session.ExpectedCash);
            Assert.Equal(2, current.Movements.Count);
            Assert.All(current.Movements, m => Assert.Equal(CashMovementReason.CashTransfer, m.Reason));
        }

        using (var ctx = Database.CreateContext())
        {
            await Close(ctx, id, 79_500);
        }

        using var verify = Database.CreateContext();
        var session = (await new GetCashSessionsQueryHandler(verify).Handle(new GetCashSessionsQuery(), CancellationToken.None)).Single();
        Assert.Equal(CashSessionStatus.Closed, session.Status);
        Assert.Equal(80_000, session.ExpectedCash);
        Assert.Equal(-500, session.Variance);
        Assert.Null(await new GetCurrentCashSessionQueryHandler(verify).Handle(new GetCurrentCashSessionQuery(), CancellationToken.None));
    }

    [Fact]
    public async Task Open_WhileAnotherIsOpen_IsConflict()
    {
        await Open();

        await Assert.ThrowsAsync<ConflictException>(() => Open());
    }

    [Fact]
    public async Task Open_SaveFailsForAnotherReason_IsNotReportedAsAlreadyOpen()
    {
        var user = Substitute.For<IUser>();
        user.Id.Returns(new string('x', 451)); // longer than the OpenedBy column

        using var ctx = Database.CreateContext();
        await Assert.ThrowsAsync<DbUpdateException>(() => new OpenCashSessionCommandHandler(ctx, user, Clock)
            .Handle(new OpenCashSessionCommand { OpeningFloat = 0 }, CancellationToken.None));
    }

    [Fact]
    public async Task Open_Concurrently_OnlyOneSucceeds()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(async _ =>
        {
            try { await Open(); return true; }
            catch (ConflictException) { return false; }
        }));

        Assert.Equal(1, results.Count(r => r));
        using var verify = Database.CreateContext();
        Assert.Equal(1, await verify.CashSessions.CountAsync());
    }

    [Fact]
    public async Task Close_WithOpenOrder_IsRefused_ThenAllowedOnceOrderClosed()
    {
        var id = await Open();
        Guid orderId;
        using (var ctx = Database.CreateContext())
        {
            orderId = await new CreateOrderCommandHandler(ctx, Numbers(ctx))
                .Handle(new CreateOrderCommand { Label = "Table 1" }, CancellationToken.None);
        }

        using (var ctx = Database.CreateContext())
        {
            await Assert.ThrowsAsync<BuisnessRuleException>(() => Close(ctx, id, 50_000));
        }

        using (var ctx = Database.CreateContext())
        {
            await new CloseOrderCommandHandler(ctx, StockFor(ctx), new FixedTimeProvider(DayTimeUtc)).Handle(new CloseOrderCommand { OrderId = orderId }, CancellationToken.None);
        }

        using (var ctx = Database.CreateContext())
        {
            await Close(ctx, id, 50_000);
        }

        using var verify = Database.CreateContext();
        Assert.Equal(0, (await verify.CashSessions.SingleAsync()).Variance);
    }

    [Fact]
    public async Task Record_WithoutOpenSession_IsRefused()
    {
        using var ctx = Database.CreateContext();

        await Assert.ThrowsAsync<BuisnessRuleException>(() => Register(ctx).RecordAsync(CashDirection.In, PaymentMethod.Cash,
            1_000, CashMovementReason.OrderPayment, Guid.NewGuid(), null, CancellationToken.None));
    }

    [Fact]
    public async Task Record_FromAnotherModule_IsSavedInCallersTransaction()
    {
        await Open(10_000);
        var paymentId = Guid.NewGuid();

        using (var ctx = Database.CreateContext())
        {
            await Register(ctx).RecordAsync(CashDirection.In, PaymentMethod.MobileMoney, 7_000,
                CashMovementReason.OrderPayment, paymentId, null, CancellationToken.None);
            await ctx.SaveChangesAsync();
        }

        using var verify = Database.CreateContext();
        var movement = await verify.CashMovements.SingleAsync();
        Assert.Equal(paymentId, movement.ReferenceId);
        var session = await verify.CashSessions.Include(s => s.Movements).SingleAsync();
        Assert.Equal(10_000, session.ExpectedCashNow()); // Mobile Money is not cash
        Assert.Equal(7_000, session.MobileMoneyIn);
    }

    [Fact]
    public async Task Transfer_OutMoreThanTillHolds_IsRefused()
    {
        await Open(10_000);

        await Assert.ThrowsAsync<BuisnessRuleException>(() => Transfer(CashDirection.Out, 15_000, "Banque"));
    }

    [Fact]
    public async Task MovementAndClose_Overlapping_SecondOneFails()
    {
        var id = await Open(10_000);

        // Both requests read the open session before either saves.
        using var paying = Database.CreateContext();
        using var closing = Database.CreateContext();
        await Register(paying).RecordAsync(CashDirection.In, PaymentMethod.Cash, 5_000,
            CashMovementReason.OrderPayment, Guid.NewGuid(), null, CancellationToken.None);
        var session = await closing.CashSessions.Include(s => s.Movements).SingleAsync(s => s.Id == id);
        session.Close(10_000, null, DateTime.UtcNow);

        await paying.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => closing.SaveChangesAsync());

        using var verify = Database.CreateContext();
        var saved = await verify.CashSessions.Include(s => s.Movements).SingleAsync();
        Assert.Equal(CashSessionStatus.Open, saved.Status);
        Assert.Equal(15_000, saved.ExpectedCashNow());
    }

    [Fact]
    public async Task TwoCashOuts_Overlapping_CannotOverdrawTheTill()
    {
        await Open(10_000);

        using var first = Database.CreateContext();
        using var second = Database.CreateContext();
        await Register(first).RecordAsync(CashDirection.Out, PaymentMethod.Cash, 8_000,
            CashMovementReason.CashTransfer, null, "Banque", CancellationToken.None);
        await Register(second).RecordAsync(CashDirection.Out, PaymentMethod.Cash, 8_000,
            CashMovementReason.CashTransfer, null, "Banque", CancellationToken.None);

        await first.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());

        using var verify = Database.CreateContext();
        Assert.Equal(2_000, (await verify.CashSessions.Include(s => s.Movements).SingleAsync()).ExpectedCashNow());
    }
}
