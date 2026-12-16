using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartBar.Domain.Features.Users.Entities;

namespace SmartBar.Infrastructure.Data.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");
        builder.Property(u => u.UserName).IsRequired().HasMaxLength(User.UserNameMaxLength);
        builder.HasIndex(u => u.UserName).IsUnique();
        builder.Property(u => u.FirstName).IsRequired().HasMaxLength(User.NameMaxLength);
        builder.Property(u => u.LastName).HasMaxLength(User.NameMaxLength);
        builder.Ignore(u => u.IsCashierOnly);
        builder.Ignore(u => u.CanApproveSensitiveActions);
    }
}
