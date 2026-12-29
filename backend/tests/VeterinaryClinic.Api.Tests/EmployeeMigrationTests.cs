using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using VeterinaryClinic.Api.Tests.Infrastructure;

namespace VeterinaryClinic.Api.Tests;

public sealed class EmployeeMigrationTests
{
    [Fact]
    public async Task OldRates_BecomeRatingsOnlyWithinTheRange()
    {
        await using var database = new TestDatabase();
        await using var context = database.CreateContext();
        await context.GetService<IMigrator>().MigrateAsync("AddReviewFixes");
        await context.Database.ExecuteSqlAsync(
            $"INSERT INTO [Employees] ([FullName], [Role], [Rate]) VALUES (N'A', N'Veterinarian', 4.5), (N'B', N'Veterinarian', 1234)");

        await context.Database.MigrateAsync();

        var ratings = await context.Employees.OrderBy(e => e.FullName).Select(e => e.Rating).ToListAsync();
        Assert.Equal([4.5m, null], ratings);
    }

    [Fact]
    public async Task ExistingEmployees_StayActive_WhenEmployeeManagementIsAdded()
    {
        await using var database = new TestDatabase();
        await using var context = database.CreateContext();
        await context.GetService<IMigrator>().MigrateAsync("AddAuthentication");
        await context.Database.ExecuteSqlAsync(
            $"INSERT INTO [Employees] ([FullName], [Role]) VALUES (N'Already There', N'Administrator')");

        await context.Database.MigrateAsync();

        var employee = await context.Employees.SingleAsync();
        Assert.True(employee.IsActive);
        Assert.Null(employee.Rating);
        Assert.Null(employee.Specialization);
    }
}
