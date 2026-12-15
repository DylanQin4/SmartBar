namespace SmartBar.Application.Features.Customers.Queries.GetCustomers;

public record CustomerDto(
    Guid Id,
    string DisplayName,
    string? PhoneNumber,
    bool IsActive);
