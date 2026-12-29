using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Infrastructure.Persistence.Configurations;

public sealed class PetWeightConfiguration : IEntityTypeConfiguration<PetWeight>
{
    public void Configure(EntityTypeBuilder<PetWeight> weight)
    {
        weight.Property(w => w.Kilograms).HasPrecision(PetWeight.KilogramsPrecision, PetWeight.KilogramsScale);
        weight.HasIndex(w => new { w.PetId, w.MeasuredOn });
        weight.ToTable(table => table.HasCheckConstraint("CK_PetWeights_Kilograms", "[Kilograms] > 0"));

        weight.HasOne<Appointment>()
            .WithMany()
            .HasForeignKey(w => w.AppointmentId)
            .OnDelete(DeleteBehavior.Restrict);

        // Medical data is never removed along with something else.
        weight.HasOne(w => w.Pet)
            .WithMany()
            .HasForeignKey(w => w.PetId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
