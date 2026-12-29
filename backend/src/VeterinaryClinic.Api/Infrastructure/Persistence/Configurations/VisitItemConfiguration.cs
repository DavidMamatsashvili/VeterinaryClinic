using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Infrastructure.Persistence.Configurations;

public sealed class LineItemConfiguration : IEntityTypeConfiguration<LineItem>
{
    public void Configure(EntityTypeBuilder<LineItem> item)
    {
        item.Property(i => i.Name).HasMaxLength(200);
        item.Property(i => i.Quantity).HasPrecision(9, 3);
        item.Property(i => i.UnitPrice).HasPrecision(12, 2);
        item.ToTable(t => t.HasCheckConstraint(
            "CK_LineItems_Values",
            "[Quantity] > 0 AND [UnitPrice] >= 0 AND (([ServiceId] IS NULL AND [MedicationId] IS NOT NULL) "
            + "OR ([ServiceId] IS NOT NULL AND [MedicationId] IS NULL))"));
        item.HasOne<Appointment>().WithMany().HasForeignKey(i => i.AppointmentId).OnDelete(DeleteBehavior.Restrict);
        item.HasOne(i => i.Service).WithMany().HasForeignKey(i => i.ServiceId).OnDelete(DeleteBehavior.Restrict);
        item.HasOne(i => i.Medication).WithMany().HasForeignKey(i => i.MedicationId).OnDelete(DeleteBehavior.Restrict);
        item.HasOne(i => i.Performer).WithMany().HasForeignKey(i => i.PerformerId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PrescriptionConfiguration : IEntityTypeConfiguration<Prescription>
{
    public void Configure(EntityTypeBuilder<Prescription> prescription)
    {
        prescription.Property(p => p.Dosage).HasMaxLength(200);
        prescription.Property(p => p.Frequency).HasMaxLength(200);
        prescription.HasOne<Appointment>().WithMany().HasForeignKey(p => p.AppointmentId)
            .OnDelete(DeleteBehavior.Restrict);
        prescription.HasOne(p => p.Medication).WithMany().HasForeignKey(p => p.MedicationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AttachmentConfiguration : IEntityTypeConfiguration<Attachment>
{
    public void Configure(EntityTypeBuilder<Attachment> attachment)
    {
        attachment.Property(a => a.FileName).HasMaxLength(200);
        attachment.Property(a => a.ContentType).HasMaxLength(50);
        attachment.Property(a => a.StoredName).HasMaxLength(50);
        attachment.HasOne<Appointment>().WithMany().HasForeignKey(a => a.AppointmentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PetPhotoConfiguration : IEntityTypeConfiguration<PetPhoto>
{
    public void Configure(EntityTypeBuilder<PetPhoto> photo)
    {
        photo.Property(p => p.ContentType).HasMaxLength(50);
        photo.Property(p => p.StoredName).HasMaxLength(50);
        photo.HasOne<Pet>().WithMany().HasForeignKey(p => p.PetId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CorrectionNoteConfiguration : IEntityTypeConfiguration<CorrectionNote>
{
    public void Configure(EntityTypeBuilder<CorrectionNote> note)
    {
        note.Property(n => n.Text).HasMaxLength(2000);
        note.HasOne<Appointment>().WithMany().HasForeignKey(n => n.AppointmentId).OnDelete(DeleteBehavior.Restrict);
        note.HasOne(n => n.RecordedBy).WithMany().HasForeignKey(n => n.RecordedById).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> payment)
    {
        payment.Property(p => p.Amount).HasPrecision(12, 2);
        payment.ToTable(t => t.HasCheckConstraint(
            "CK_Payments_Amount",
            "([ReversesPaymentId] IS NULL AND [Amount] > 0) OR ([ReversesPaymentId] IS NOT NULL AND [Amount] < 0)"));
        payment.Property(p => p.Reason).HasMaxLength(500);
        // One reversal per payment.
        payment.HasIndex(p => p.ReversesPaymentId).IsUnique();
        payment.HasOne<Payment>().WithMany().HasForeignKey(p => p.ReversesPaymentId).OnDelete(DeleteBehavior.Restrict);
        payment.HasOne(p => p.RecordedBy).WithMany().HasForeignKey(p => p.RecordedById)
            .OnDelete(DeleteBehavior.Restrict);
        payment.HasOne<Appointment>().WithMany().HasForeignKey(p => p.AppointmentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
