using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Infrastructure.Persistence.Configurations;

public sealed class UserAccountConfiguration : IEntityTypeConfiguration<UserAccount>
{
    public void Configure(EntityTypeBuilder<UserAccount> account)
    {
        account.Property(a => a.UserName).HasMaxLength(UserAccount.UserNameMaxLength);
        account.Property(a => a.PasswordHash).HasMaxLength(256);
        account.HasIndex(a => a.UserName).IsUnique();

        // One account per employee; an employee with an account cannot be removed from under it.
        account.HasOne(a => a.Employee)
            .WithOne()
            .HasForeignKey<UserAccount>(a => a.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
