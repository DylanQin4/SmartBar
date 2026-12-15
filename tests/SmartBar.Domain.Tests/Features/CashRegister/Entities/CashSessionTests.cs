using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.CashRegister.Entities;
using SmartBar.Domain.Features.CashRegister.Enums;

namespace SmartBar.Domain.Tests.Features.CashRegister.Entities;

public class CashSessionTests
{
    private static readonly DateTime Now = new(2026, 12, 16, 6, 0, 0, DateTimeKind.Utc);

    private static CashSession OpenWith(decimal openingFloat = 50_000) => CashSession.Open(openingFloat, "cashier", Now);

    [Fact]
    public void Open_SetsFloatAndStatus()
    {
        var session = OpenWith(50_000);

        Assert.Equal(CashSessionStatus.Open, session.Status);
        Assert.Equal(50_000, session.OpeningFloat);
        Assert.Equal(50_000, session.ExpectedCashNow());
        Assert.NotEqual(Guid.Empty, session.Id);
    }

    [Fact]
    public void Open_NegativeFloat_Throws()
        => Assert.ThrowsAny<ArgumentException>(() => OpenWith(-1));

    [Fact]
    public void ExpectedCash_CountsCashOnly_MobileMoneyApart()
    {
        var session = OpenWith(50_000);
        session.Record(CashDirection.In, PaymentMethod.Cash, 30_000, CashMovementReason.OrderPayment, Now);
        session.Record(CashDirection.In, PaymentMethod.MobileMoney, 20_000, CashMovementReason.OrderPayment, Now);
        session.Record(CashDirection.Out, PaymentMethod.Cash, 10_000, CashMovementReason.Expense, Now);
        session.Record(CashDirection.In, PaymentMethod.Cash, 15_000, CashMovementReason.CashTransfer, Now, notes: "Banque");

        Assert.Equal(50_000 + 30_000 + 15_000 - 10_000, session.ExpectedCashNow());
        Assert.Equal(20_000, session.MobileMoneyIn);
    }

    [Fact]
    public void Close_ComputesVariance()
    {
        var session = OpenWith(50_000);
        session.Record(CashDirection.In, PaymentMethod.Cash, 30_000, CashMovementReason.OrderPayment, Now);

        session.Close(78_000, "manager", Now.AddHours(16));

        Assert.Equal(CashSessionStatus.Closed, session.Status);
        Assert.Equal(80_000, session.ExpectedCash);
        Assert.Equal(78_000, session.CountedCash);
        Assert.Equal(-2_000, session.Variance);
        Assert.Equal("manager", session.ClosedBy);
    }

    [Fact]
    public void Record_OnClosedSession_Throws()
    {
        var session = OpenWith();
        session.Close(50_000, null, Now);

        Assert.Throws<BuisnessRuleException>(() =>
            session.Record(CashDirection.In, PaymentMethod.Cash, 1_000, CashMovementReason.OrderPayment, Now));
    }

    [Fact]
    public void Close_Twice_Throws()
    {
        var session = OpenWith();
        session.Close(50_000, null, Now);

        Assert.Throws<BuisnessRuleException>(() => session.Close(50_000, null, Now));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void Record_AmountNotPositive_Throws(decimal amount)
        => Assert.ThrowsAny<ArgumentException>(() =>
            OpenWith().Record(CashDirection.In, PaymentMethod.Cash, amount, CashMovementReason.OrderPayment, Now));

    [Fact]
    public void Record_CashOutMoreThanTillHolds_Throws()
        => Assert.Throws<BuisnessRuleException>(() =>
            OpenWith(10_000).Record(CashDirection.Out, PaymentMethod.Cash, 10_001, CashMovementReason.Expense, Now));

    [Fact]
    public void Record_MobileMoneyOut_IsNotLimitedByCash()
    {
        var movement = OpenWith(0).Record(CashDirection.Out, PaymentMethod.MobileMoney, 5_000, CashMovementReason.Expense, Now);

        Assert.Equal(-5_000, movement.SignedAmount);
    }

    [Fact]
    public void CashTransfer_RequiresNote()
        => Assert.Throws<BuisnessRuleException>(() =>
            OpenWith().Record(CashDirection.In, PaymentMethod.Cash, 5_000, CashMovementReason.CashTransfer, Now, notes: " "));

    [Fact]
    public void CashTransfer_MustBeCash()
        => Assert.Throws<BuisnessRuleException>(() =>
            OpenWith().Record(CashDirection.In, PaymentMethod.MobileMoney, 5_000, CashMovementReason.CashTransfer, Now, notes: "Banque"));

    [Fact]
    public void Record_KeepsReferenceAndTrimmedNote()
    {
        var reference = Guid.NewGuid();
        var movement = OpenWith().Record(CashDirection.Out, PaymentMethod.Cash, 2_000, CashMovementReason.CashTransfer, Now,
            reference, "  Armoire  ");

        Assert.Equal(reference, movement.ReferenceId);
        Assert.Equal("Armoire", movement.Notes);
    }

    [Fact]
    public void Record_UpdatesLastMovementAt()
    {
        var session = OpenWith();
        var at = Now.AddMinutes(5);

        session.Record(CashDirection.In, PaymentMethod.Cash, 1_000, CashMovementReason.OrderPayment, at);

        Assert.Equal(at, session.LastMovementAt);
    }
}
