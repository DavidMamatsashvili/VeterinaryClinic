using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Infrastructure.Persistence.Configurations;

public sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> employee)
    {
        employee.Property(e => e.FullName).HasMaxLength(Employee.FullNameMaxLength);
        employee.Property(e => e.Role).HasConversion<string>().HasMaxLength(20);
        employee.Property(e => e.Specialization).HasMaxLength(Employee.SpecializationMaxLength);
        employee.Property(e => e.Rating).HasPrecision(2, Employee.RatingScale);
        employee.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_Employees_Role",
                $"[Role] IN (N'{Roles.Administrator}', N'{Roles.Veterinarian}')");
            table.HasCheckConstraint("CK_Employees_Rating",
                $"[Rating] BETWEEN {Employee.MinimumRating} AND {Employee.MaximumRating}");
        });
    }
}
