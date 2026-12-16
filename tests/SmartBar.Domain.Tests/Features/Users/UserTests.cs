using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.Users.Entities;
using SmartBar.Domain.Features.Users.Enums;

namespace SmartBar.Domain.Tests.Features.Users;

public class UserTests
{
    [Fact]
    public void Create_NormalizesUserName_AndIsActive()
    {
        var user = User.Create("  Rabe.K ", " Rabe ", "  ", UserRoles.Cashier);

        Assert.Equal("rabe.k", user.UserName);
        Assert.Equal("Rabe", user.FirstName);
        Assert.Null(user.LastName);
        Assert.True(user.IsActive);
        Assert.True(user.IsCashierOnly);
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("rabe koto")]
    [InlineData("rabe@bar")]
    public void Create_InvalidUserName_Throws(string userName)
    {
        Assert.Throws<BuisnessRuleException>(() => User.Create(userName, "Rabe", null, UserRoles.Cashier));
    }

    [Theory]
    [InlineData(UserRoles.Cashier)]
    [InlineData(UserRoles.StockManager)]
    [InlineData(UserRoles.Administrator)]
    [InlineData(UserRoles.Administrator | UserRoles.Cashier)]
    [InlineData(UserRoles.Administrator | UserRoles.StockManager)]
    [InlineData(UserRoles.Administrator | UserRoles.Cashier | UserRoles.StockManager)]
    public void SetRoles_AllowedSets_Succeed(UserRoles roles)
    {
        Assert.Equal(roles, User.Create("rabe", "Rabe", null, roles).Roles);
    }

    [Theory]
    [InlineData(UserRoles.None)]
    [InlineData(UserRoles.Cashier | UserRoles.StockManager)]
    [InlineData((UserRoles)8)]
    public void SetRoles_ForbiddenSets_Throw(UserRoles roles)
    {
        Assert.Throws<BuisnessRuleException>(() => User.Create("rabe", "Rabe", null, roles));
    }

    [Fact]
    public void CanApprove_OnlyActiveAdministrators()
    {
        var admin = User.Create("owner", "Owner", null, UserRoles.Administrator | UserRoles.Cashier);
        var cashier = User.Create("rabe", "Rabe", null, UserRoles.Cashier);

        Assert.True(admin.CanApproveSensitiveActions);
        Assert.False(admin.IsCashierOnly);
        Assert.False(cashier.CanApproveSensitiveActions);

        admin.Deactivate();
        Assert.False(admin.CanApproveSensitiveActions);
        admin.Reactivate();
        Assert.True(admin.CanApproveSensitiveActions);
    }
}
