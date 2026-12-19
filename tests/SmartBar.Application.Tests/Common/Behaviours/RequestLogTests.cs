using SmartBar.Application.Common.Behaviours;
using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Common.Mediator;
using SmartBar.Application.Common.Security;
using SmartBar.Application.Features.Auth.Commands.ChangeOwnPassword;
using SmartBar.Application.Features.Auth.Commands.Login;
using SmartBar.Application.Features.CashRegister.Commands.CloseCashSession;
using SmartBar.Application.Features.Sales.Orders.Commands.RemoveOrderLine;
using SmartBar.Application.Features.Users.Commands.CreateUser;
using SmartBar.Application.Features.Users.Commands.ResetUserPassword;
using SmartBar.Domain.Features.Users.Enums;

namespace SmartBar.Application.Tests.Common.Behaviours;

public class RequestLogTests
{
    private const string Secret = "S3cret!pass";

    public static TheoryData<object> RequestsWithPasswords => new()
    {
        new LoginCommand("admin", Secret),
        new ChangeOwnPasswordCommand(Secret, Secret),
        new CreateUserCommand("rabe", "Rabe", null, [UserRoles.Cashier], Secret),
        new ResetUserPasswordCommand(Guid.NewGuid(), Secret),
        new CloseCashSessionCommand { Id = Guid.NewGuid(), CountedCash = 1, Approval = new ApprovalCredentials("admin", Secret) },
        new RemoveOrderLineCommand(Guid.NewGuid(), Guid.NewGuid(), new ApprovalCredentials("admin", Secret))
    };

    [Theory]
    [MemberData(nameof(RequestsWithPasswords))]
    public void RequestsCarryingPasswords_AreRedacted(object request)
    {
        Assert.Equal(RequestLog.Redacted, RequestLog.Loggable(request));
        Assert.DoesNotContain(Secret, RequestLog.Loggable(request).ToString());
    }

    [Fact]
    public void RequestsNotFlaggedSensitive_HaveNoPasswordProperty()
    {
        var leaking = typeof(ISensitiveRequest).Assembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && !typeof(ISensitiveRequest).IsAssignableFrom(t))
            .Where(t => t.GetInterfaces().Any(i => i == typeof(IRequest) || (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>))))
            .Where(t => t.GetProperties().Any(p => p.Name.Contains("Password") || p.PropertyType == typeof(ApprovalCredentials)))
            .Select(t => t.Name);

        Assert.Empty(leaking);
    }
}
