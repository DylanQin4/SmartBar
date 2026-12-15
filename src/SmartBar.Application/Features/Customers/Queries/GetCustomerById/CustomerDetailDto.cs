namespace SmartBar.Application.Features.Customers.Queries.GetCustomerById;

public record CustomerDetailDto(
    Guid Id,
    string DisplayName,
    string? PhoneNumber,
    string? Notes,
    bool IsActive,
    DateTimeOffset Created,
    string? CreatedBy,
    DateTimeOffset LastModified,
    string? LastModifiedBy);
