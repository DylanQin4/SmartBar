using Microsoft.EntityFrameworkCore;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SmartBar.Application.Common.Security;
using SmartBar.Application.Features.CashRegister.Commands.AddCashTransfer;
using SmartBar.Application.Features.CashRegister.Commands.CloseCashSession;
using SmartBar.Application.Features.CashRegister.Commands.OpenCashSession;
using SmartBar.Application.Features.CashRegister.Services;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.CashRegister.Enums;
using SmartBar.Domain.Features.Catalog.Entities;
using SmartBar.Infrastructure.Data;

namespace SmartBar.Application.IntegrationTests.Features.CashRegister;

/// <summary>Rollback and races on the till that the workflow tests do not cover.</summary>
[Collection(PostgresCollection.Name)]
public class CashRegisterConcurrencyTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly TimeProvider Clock = new FixedTimeProvider(DayTimeUtc);

    private async Task<Guid> Open(decimal openingFloat = 50_000)
    {
        using var ctx = Database.CreateContext();
        return await new OpenCashSessionCommandHandler(ctx, User, Clock)
            .Handle(new OpenCashSessionCommand { OpeningFloat = openingFloat }, CancellationToken.None);
    }

    private static ICashRegister Register(ApplicationDbContext ctx) => new CashRegisterService(ctx, Clock);

    private Task Close(ApplicationDbContext ctx, Guid id, decimal counted, IApprovalService? approval = null)
        => new CloseCashSessionCommandHandler(ctx, User, approval ?? Approved(), Clock)
            .Handle(new CloseCashSessionCommand { Id = id, CountedCash = counted }, CancellationToken.None);

    private async Task Close(Guid id, decimal counted, IApprovalService? approval = null)
    {
        using var ctx = Database.CreateContext();
        await Close(ctx, id, counted, approval);
    }

    private async Task Transfer(CashDirection direction, decimal amount, string notes)
    {
        using var ctx = Database.CreateContext();
        await new AddCashTransferCommandHandler(ctx, Register(ctx))
            .Handle(new AddCashTransferCommand { Direction = direction, Amount = amount, Notes = notes }, CancellationToken.None);
    }

    [Fact]
    public async Task TwoCloses_Overlapping_OnlyTheFirstCountIsKept()
    {
        var id = await Open(10_000);

        using var ctx = Database.CreateContext(new BeforeSaveInterceptor(() => Close(id, 10_000)));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => Close(ctx, id, 7_000));

        using var verify = Database.CreateContext();
        var session = await verify.CashSessions.SingleAsync();
        Assert.Equal(CashSessionStatus.Closed, session.Status);
        Assert.Equal(10_000, session.CountedCash);
        Assert.Equal(0, session.Variance);
    }

    [Fact]
    public async Task Close_WhileATransferIsSaved_IsConflictAndTheTillStaysOpen()
    {
        var id = await Open(10_000);

        using var ctx = Database.CreateContext(new BeforeSaveInterceptor(() => Transfer(CashDirection.In, 5_000, "Banque")));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => Close(ctx, id, 10_000));

        using var verify = Database.CreateContext();
        var session = await verify.CashSessions.Include(s => s.Movements).SingleAsync();
        Assert.Equal(CashSessionStatus.Open, session.Status);
        Assert.Null(session.CountedCash);
        Assert.Equal(15_000, session.ExpectedCashNow());
    }

    [Fact]
    public async Task Transfer_WhileTheTillIsClosed_IsConflictAndRecordsNothing()
    {
        var id = await Open(10_000);

        using var ctx = Database.CreateContext(new BeforeSaveInterceptor(() => Close(id, 10_000)));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => new AddCashTransferCommandHandler(ctx, Register(ctx))
            .Handle(new AddCashTransferCommand { Direction = CashDirection.Out, Amount = 2_000, Notes = "Banque" }, CancellationToken.None));

        using var verify = Database.CreateContext();
        Assert.Empty(await verify.CashMovements.ToListAsync());
        var session = await verify.CashSessions.SingleAsync();
        Assert.Equal(CashSessionStatus.Closed, session.Status);
        Assert.Equal(10_000, session.ExpectedCash);
    }

    [Fact]
    public async Task Close_AlreadyClosed_IsRefusedAndKeepsTheFirstCount()
    {
        var id = await Open(10_000);
        await Close(id, 9_000);

        await Assert.ThrowsAsync<BuisnessRuleException>(() => Close(id, 10_000));

        using var verify = Database.CreateContext();
        Assert.Equal(-1_000, (await verify.CashSessions.SingleAsync()).Variance);
    }

    [Fact]
    public async Task Close_ApprovalRefused_LeavesTheTillOpen()
    {
        var id = await Open(10_000);
        var refused = Substitute.For<IApprovalService>();
        refused.ApproveAsync(Arg.Any<ApprovalCredentials?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ForbiddenAccessException("Approval refused."));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => Close(id, 10_000, refused));

        using var verify = Database.CreateContext();
        var session = await verify.CashSessions.SingleAsync();
        Assert.Equal(CashSessionStatus.Open, session.Status);
        Assert.Null(session.ClosedAt);
        Assert.Null(session.CountedCash);
    }

    [Fact]
    public async Task Close_UnknownSession_IsNotFound()
    {
        await Assert.ThrowsAsync<Ardalis.GuardClauses.NotFoundException>(() => Close(Guid.NewGuid(), 0));
    }

    [Fact]
    public async Task Record_CallersSaveFails_NoMovementAndTheSessionIsUnchanged()
    {
        await Open(10_000);
        await SeedCategory("Bières");

        using (var ctx = Database.CreateContext())
        {
            await Register(ctx).RecordAsync(CashDirection.In, PaymentMethod.Cash, 5_000,
                CashMovementReason.OrderPayment, Guid.NewGuid(), null, CancellationToken.None);
            ctx.Categories.Add(Category.Create("Bières", null));
            await Assert.ThrowsAsync<ConflictException>(() => ctx.SaveChangesAsync());
        }

        using var verify = Database.CreateContext();
        Assert.Empty(await verify.CashMovements.ToListAsync());
        var session = await verify.CashSessions.SingleAsync();
        Assert.Null(session.LastMovementAt);
    }

    [Fact]
    public async Task Transfers_AreSavedWithTheirTrimmedNote_AndCountInTheExpectedCash()
    {
        await Open(10_000);

        await Transfer(CashDirection.In, 20_000, "  Armoire  ");
        await Transfer(CashDirection.Out, 25_000, "Banque");

        using var verify = Database.CreateContext();
        var session = await verify.CashSessions.Include(s => s.Movements).SingleAsync();
        Assert.Equal(5_000, session.ExpectedCashNow());
        Assert.All(session.Movements, m => Assert.Equal(CashMovementReason.CashTransfer, m.Reason));
        Assert.Contains(session.Movements, m => m.Notes == "Armoire" && m.Direction == CashDirection.In);
    }

    [Fact]
    public async Task Transfer_WithoutAnOpenTill_IsRefused()
    {
        await Assert.ThrowsAsync<BuisnessRuleException>(() => Transfer(CashDirection.In, 1_000, "Banque"));

        using var verify = Database.CreateContext();
        Assert.Empty(await verify.CashMovements.ToListAsync());
    }

    [Fact]
    public async Task OpenAfterClose_StartsANewSessionAndKeepsTheClosedOne()
    {
        var first = await Open(10_000);
        await Close(first, 10_000);

        var second = await Open(15_000);

        using var verify = Database.CreateContext();
        var sessions = await verify.CashSessions.ToListAsync();
        Assert.Equal(2, sessions.Count);
        Assert.Equal(CashSessionStatus.Closed, sessions.Single(s => s.Id == first).Status);
        Assert.Equal(CashSessionStatus.Open, sessions.Single(s => s.Id == second).Status);
    }
}
