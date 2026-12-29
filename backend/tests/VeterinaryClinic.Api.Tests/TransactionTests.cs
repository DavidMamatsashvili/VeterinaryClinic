using System.Net;
using Microsoft.EntityFrameworkCore;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Tests.Infrastructure;

namespace VeterinaryClinic.Api.Tests;

/// <summary>Changes that write in two steps are all or nothing. A trigger makes the second step fail.</summary>
public sealed class TransactionTests
{
    [Fact]
    public async Task PasswordReset_IsUndone_WhenTheSessionsCannotBeEnded()
    {
        await using var database = await TestDatabase.CreateAsync();
        var (administrator, colleague, colleagueId) = await TwoAccountsAsync(database);
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await SignedInClient.CreateAsync(factory, administrator);
        using var client = factory.CreateClient();
        var cookie = await client.SignInAndCopyCookieAsync(colleague);
        await BlockSessionDeletionAsync(database);

        using var response = await admin.ResetPasswordAsync(colleagueId, TestDatabase.NewPassword());

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await factory.GetWithCookieAsync(cookie));
        using var other = factory.CreateClient();
        await other.SignInAndCopyCookieAsync(colleague); // The old password still works.
    }

    [Fact]
    public async Task Deactivation_IsUndone_WhenTheSessionsCannotBeEnded()
    {
        await using var database = await TestDatabase.CreateAsync();
        var (administrator, colleague, colleagueId) = await TwoAccountsAsync(database);
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await SignedInClient.CreateAsync(factory, administrator);
        using var client = factory.CreateClient();
        var cookie = await client.SignInAndCopyCookieAsync(colleague);
        await BlockSessionDeletionAsync(database);

        using var response = await admin.DeactivateAsync(colleagueId);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.True((await admin.GetEmployeeAsync(colleagueId)).IsActive);
        Assert.Equal(HttpStatusCode.OK, await factory.GetWithCookieAsync(cookie));
    }

    private static async Task<(TestAccount Administrator, TestAccount Colleague, int ColleagueId)> TwoAccountsAsync(
        TestDatabase database)
    {
        var administrator = await database.AddAccountAsync(EmployeeRole.Administrator);
        var colleague = await database.AddAccountAsync(EmployeeRole.Veterinarian);
        return (administrator, colleague, await database.EmployeeIdAsync(colleague));
    }

    // Only deletes that remove a row fail, so the clean-up of expired sessions at sign-in still works.
    private static async Task BlockSessionDeletionAsync(TestDatabase database)
    {
        await using var context = database.CreateContext();
        await context.Database.ExecuteSqlRawAsync(
            "CREATE TRIGGER [TR_BlockSessionDeletion] ON [UserSessions] AFTER DELETE AS " +
            "IF EXISTS (SELECT 1 FROM deleted) THROW 50000, 'Blocked.', 1;");
    }
}
