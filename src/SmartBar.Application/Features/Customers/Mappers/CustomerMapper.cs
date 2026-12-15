using SmartBar.Application.Features.Customers.Queries.GetCustomerById;
using SmartBar.Application.Features.Customers.Queries.GetCustomers;
using SmartBar.Domain.Features.Customers.Entities;

namespace SmartBar.Application.Features.Customers.Mappers;

public static class CustomerMapper
{
    public static CustomerDto ToDto(this Customer entity)
        => new(
            entity.Id,
            entity.DisplayName,
            entity.PhoneNumber,
            entity.IsActive);

    public static CustomerDetailDto ToDetailDto(this Customer entity)
        => new(
            entity.Id,
            entity.DisplayName,
            entity.PhoneNumber,
            entity.Notes,
            entity.IsActive,
            entity.Created,
            entity.CreatedBy,
            entity.LastModified,
            entity.LastModifiedBy);
}
