using SmartBar.Application.Features.Customers.Commands.CreateCustomer;
using SmartBar.Application.Features.Customers.Commands.UpdateCustomer;
using SmartBar.Application.Features.Customers.Queries.GetCustomerById;
using SmartBar.Application.Features.Customers.Queries.GetCustomers;
using SmartBar.Application.IntegrationTests.Infrastructure;

namespace SmartBar.Application.IntegrationTests.Features.Customers.Commands;

[Collection(PostgresCollection.Name)]
public class CustomerWorkflowTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task CreateAndUpdateCustomer_Succeeds()
    {
        Guid customerId;

        using (var ctx = Database.CreateContext())
        {
            customerId = await new CreateCustomerCommandHandler(ctx).Handle(
                new CreateCustomerCommand
                {
                    DisplayName = "Rakoto",
                    PhoneNumber = "0340000000",
                    Notes = "VIP"
                },
                CancellationToken.None);
        }

        using (var ctx = Database.CreateContext())
        {
            await new UpdateCustomerCommandHandler(ctx).Handle(
                new UpdateCustomerCommand
                {
                    Id = customerId,
                    DisplayName = "Rabe",
                    PhoneNumber = "0320000000",
                    Notes = "Blacklist",
                    IsActive = false
                },
                CancellationToken.None);
        }

        using (var ctx = Database.CreateContext())
        {
            var detail = await new GetCustomerByIdQueryHandler(ctx).Handle(
                new GetCustomerByIdQuery(customerId),
                CancellationToken.None);
            var list = await new GetCustomersQueryHandler(ctx).Handle(
                new GetCustomersQuery(),
                CancellationToken.None);

            Assert.Equal("Rabe", detail.DisplayName);
            Assert.False(detail.IsActive);
            Assert.Contains(list, x => x.Id == customerId && x.DisplayName == "Rabe");
        }
    }
}
