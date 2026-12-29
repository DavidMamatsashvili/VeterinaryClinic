using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Tests.Infrastructure;

namespace VeterinaryClinic.Api.Tests;

/// <summary>A change to the account that lands between the password check and the new session.</summary>
public sealed class SignInRaceTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    [Theory]
    [InlineData("UPDATE [UserAccounts] SET [PasswordHash] = N'reset' WHERE [Id] = {0}")]
    [InlineData("UPDATE e SET [IsActive] = 0 FROM [Employees] e JOIN [UserAccounts] a ON a.[EmployeeId] = e.[Id] WHERE a.[Id] = {0}")]
    public async Task SignIn_Fails_WhenTheAccountChangesWhileThePasswordIsChecked(string change)
    {
        var account = await database.AddAccountAsync(EmployeeRole.Veterinarian);
        var hasher = new InterruptingHasher(() =>
        {
            using var context = database.CreateContext();
            context.Database.ExecuteSqlRaw(change, account.Id);
        });
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var interrupted = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddSingleton<IPasswordHasher<UserAccount>>(hasher)));
        using var client = interrupted.CreateClient();

        using var response = await client.SignInAsync(account.UserName, account.Password);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.SetCookie("vc_session"));
        await using var check = database.CreateContext();
        Assert.False(await check.UserSessions.AnyAsync(s => s.UserAccountId == account.Id));
    }
}
