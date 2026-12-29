using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Tests.Infrastructure;

namespace VeterinaryClinic.Api.Tests;

public sealed class SessionBehaviorTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    [Fact]
    public async Task FailedSignIn_KeepsTheSessionTheBrowserAlreadyHas()
    {
        var account = await database.AddAccountAsync(EmployeeRole.Administrator);
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var client = factory.CreateClient();
        var cookie = await client.SignInAndCopyCookieAsync(account);

        using var response = await client.SignInAsync(account.UserName, TestDatabase.NewPassword());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await factory.GetWithCookieAsync(cookie));
    }

    [Fact]
    public async Task SignIn_RemovesTheAccountsExpiredSessionsOnly()
    {
        var account = await database.AddAccountAsync(EmployeeRole.Veterinarian);
        var other = await database.AddAccountAsync(EmployeeRole.Veterinarian);
        var expired = DateTimeOffset.UtcNow.AddMinutes(-1);
        await using (var context = database.CreateContext())
        {
            foreach (var id in new[] { account.Id, other.Id })
            {
                context.UserSessions.Add(new UserSession
                {
                    Id = Guid.NewGuid(),
                    UserAccountId = id,
                    CreatedAt = expired,
                    ExpiresAt = expired,
                });
            }

            await context.SaveChangesAsync();
        }

        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var client = factory.CreateClient();
        await client.SignInAndCopyCookieAsync(account);

        await using var check = database.CreateContext();
        var own = await check.UserSessions.SingleAsync(s => s.UserAccountId == account.Id);
        Assert.True(own.ExpiresAt > DateTimeOffset.UtcNow);
        Assert.Equal(1, await check.UserSessions.CountAsync(s => s.UserAccountId == other.Id));
    }

    [Fact]
    public async Task SignIn_UpgradesAnOutdatedPasswordHash()
    {
        var account = await database.AddAccountAsync(EmployeeRole.Veterinarian);
        var outdated = await StoreOutdatedHashAsync(account);
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var client = factory.CreateClient();

        await client.SignInAndCopyCookieAsync(account);

        var upgraded = await HashAsync(account);
        Assert.NotEqual(outdated, upgraded);
        Assert.Equal(
            PasswordVerificationResult.Success,
            new PasswordHasher<UserAccount>().VerifyHashedPassword(null!, upgraded, account.Password));
    }

    [Fact]
    public async Task HashUpgrade_DoesNotOverwriteAResetMadeMeanwhile()
    {
        var account = await database.AddAccountAsync(EmployeeRole.Veterinarian);
        await StoreOutdatedHashAsync(account);
        var hasher = new InterruptingHasher(() =>
        {
            using var context = database.CreateContext();
            context.Database.ExecuteSqlRaw(
                "UPDATE [UserAccounts] SET [PasswordHash] = N'reset' WHERE [Id] = {0}", account.Id);
        });
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var interrupted = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddSingleton<IPasswordHasher<UserAccount>>(hasher)));
        using var client = interrupted.CreateClient();

        using var response = await client.SignInAsync(account.UserName, account.Password);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("reset", await HashAsync(account));
    }

    private async Task<string> StoreOutdatedHashAsync(TestAccount account)
    {
        var weak = new PasswordHasher<UserAccount>(Options.Create(new PasswordHasherOptions { IterationCount = 1000 }));
        var hash = weak.HashPassword(null!, account.Password);
        await using var context = database.CreateContext();
        await context.UserAccounts.Where(a => a.Id == account.Id)
            .ExecuteUpdateAsync(a => a.SetProperty(x => x.PasswordHash, hash));
        return hash;
    }

    private async Task<string> HashAsync(TestAccount account)
    {
        await using var context = database.CreateContext();
        return (await context.UserAccounts.SingleAsync(a => a.Id == account.Id)).PasswordHash;
    }
}
