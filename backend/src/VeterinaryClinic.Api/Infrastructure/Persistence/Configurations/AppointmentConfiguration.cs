using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Infrastructure.Persistence.Configurations;

public sealed class AppointmentConfiguration : IEntityTypeConfiguration<Appointment>
{
    public void Configure(EntityTypeBuilder<Appointment> appointment)
    {
        appointment.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
        appointment.Property(a => a.Complaint).HasMaxLength(2000);
        appointment.Property(a => a.Anamnesis).HasMaxLength(4000);
        appointment.Property(a => a.Diagnosis).HasMaxLength(4000);
        appointment.Property(a => a.ExaminationNotes).HasMaxLength(4000);
        appointment.Property(a => a.CancellationReason).HasMaxLength(500);
        appointment.HasIndex(a => new { a.Status, a.StartsAt });
        appointment.ToTable(t => t.HasCheckConstraint(
            "CK_Appointments_Status",
            $"[Status] IN ({string.Join(", ", Enum.GetNames<AppointmentStatus>().Select(s => $"N'{s}'"))})"));

        // Nothing cascades: appointments are history.
        appointment.HasOne(a => a.Pet).WithMany().HasForeignKey(a => a.PetId).OnDelete(DeleteBehavior.Restrict);
        appointment.HasOne(a => a.Owner).WithMany().HasForeignKey(a => a.OwnerId).OnDelete(DeleteBehavior.Restrict);
        appointment.HasOne(a => a.Administrator).WithMany().HasForeignKey(a => a.AdministratorId)
            .OnDelete(DeleteBehavior.Restrict);
        appointment.HasOne(a => a.Doctor).WithMany().HasForeignKey(a => a.DoctorId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> entry)
    {
        entry.Property(e => e.Action).HasMaxLength(20);
        entry.Property(e => e.OldValue).HasMaxLength(50);
        entry.Property(e => e.NewValue).HasMaxLength(50);
        entry.HasOne(e => e.Appointment).WithMany().HasForeignKey(e => e.AppointmentId)
            .OnDelete(DeleteBehavior.Restrict);
        entry.HasOne<Employee>().WithMany().HasForeignKey(e => e.EmployeeId).OnDelete(DeleteBehavior.Restrict);
    }
}
