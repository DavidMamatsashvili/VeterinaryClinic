using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Infrastructure.Persistence.Configurations;

public sealed class ClinicServiceConfiguration : IEntityTypeConfiguration<ClinicService>
{
    public void Configure(EntityTypeBuilder<ClinicService> service)
    {
        service.Property(s => s.Code).HasMaxLength(32);
        service.Property(s => s.Name).HasMaxLength(200);
        service.Property(s => s.Price).HasPrecision(12, 2);
        service.HasIndex(s => s.Code).IsUnique();
        service.ToTable(t => t.HasCheckConstraint("CK_Services_Values", "[Price] >= 0 AND [DurationMinutes] > 0"));
    }
}

public sealed class MedicationConfiguration : IEntityTypeConfiguration<Medication>
{
    public void Configure(EntityTypeBuilder<Medication> medication)
    {
        medication.Property(m => m.Sku).HasMaxLength(32);
        medication.Property(m => m.Name).HasMaxLength(200);
        medication.Property(m => m.DosageForm).HasMaxLength(100);
        medication.Property(m => m.PurchasePrice).HasPrecision(12, 2);
        medication.Property(m => m.SalePrice).HasPrecision(12, 2);
        medication.HasIndex(m => m.Sku).IsUnique();
        medication.ToTable(t => t.HasCheckConstraint("CK_Medications_Prices", "[PurchasePrice] >= 0 AND [SalePrice] >= 0"));
    }
}
