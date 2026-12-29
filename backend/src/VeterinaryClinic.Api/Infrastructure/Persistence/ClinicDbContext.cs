using Microsoft.EntityFrameworkCore;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Infrastructure.Persistence;

public sealed class ClinicDbContext(DbContextOptions<ClinicDbContext> options) : DbContext(options)
{
    public DbSet<Employee> Employees => Set<Employee>();

    public DbSet<UserAccount> UserAccounts => Set<UserAccount>();

    public DbSet<UserSession> UserSessions => Set<UserSession>();

    public DbSet<Owner> Owners => Set<Owner>();

    public DbSet<Pet> Pets => Set<Pet>();

    public DbSet<Appointment> Appointments => Set<Appointment>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    public DbSet<LineItem> LineItems => Set<LineItem>();

    public DbSet<Prescription> Prescriptions => Set<Prescription>();

    public DbSet<Payment> Payments => Set<Payment>();

    public DbSet<CorrectionNote> CorrectionNotes => Set<CorrectionNote>();

    public DbSet<Attachment> Attachments => Set<Attachment>();

    public DbSet<PetPhoto> PetPhotos => Set<PetPhoto>();

    public DbSet<ClinicService> Services => Set<ClinicService>();

    public DbSet<Medication> Medications => Set<Medication>();

    public DbSet<PetWeight> PetWeights => Set<PetWeight>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ClinicDbContext).Assembly);
}
