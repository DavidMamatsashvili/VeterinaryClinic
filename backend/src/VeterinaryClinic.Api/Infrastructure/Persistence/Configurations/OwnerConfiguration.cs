using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Infrastructure.Persistence.Configurations;

public sealed class OwnerConfiguration : IEntityTypeConfiguration<Owner>
{
    public void Configure(EntityTypeBuilder<Owner> owner)
    {
        owner.Property(o => o.FullName).HasMaxLength(Owner.FullNameMaxLength);
        owner.Property(o => o.Phone).HasMaxLength(Owner.PhoneMaxLength);
        owner.Property(o => o.Email).HasMaxLength(Owner.EmailMaxLength);
        owner.HasIndex(o => o.Phone);
    }
}
