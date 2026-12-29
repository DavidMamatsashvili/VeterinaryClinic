using System.Net;
using Microsoft.EntityFrameworkCore;
using VeterinaryClinic.Api.Tests.Infrastructure;

namespace VeterinaryClinic.Api.Tests;

public sealed class SecretLoggingTests
{
    [Fact]
    public async Task NoPasswordOrSessionValueIsLogged_EvenAtTheMostDetailedLevel()
    {
        await using var database = await TestDatabase.CreateAsync();
        var password = TestDatabase.NewPassword();
        var wrongPassword = TestDatabase.NewPassword();
        var logs = new CapturingLoggerProvider();
        var secrets = new Dictionary<string, string> { ["password"] = password, ["wrong password"] = wrongPassword };

        using (var factory = new ClinicApiFactory(database.ConnectionString)
        {
            Logs = logs,
            AdministratorUserName = "first.admin",
            AdministratorPassword = password,
            AdministratorFullName = "First Administrator",
        })
        {
            using var client = factory.CreateClient();
            using (var failed = await client.SignInAsync("first.admin", wrongPassword))
            {
                Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
            }

            var anonymousToken = await client.CsrfTokenAsync();
            using var signIn = await client.SendAsync(
                HttpMethod.Post, "/api/auth/sign-in", anonymousToken, new { userName = "first.admin", password });
            Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
            var cookie = signIn.SetCookie("vc_session")!.Split(';')[0];

            await using (var context = database.CreateContext())
            {
                secrets["session id"] = (await context.UserSessions.SingleAsync()).Id.ToString();
                secrets["password hash"] = (await context.UserAccounts.SingleAsync()).PasswordHash;
            }

            var token = await client.CsrfTokenAsync();
            secrets["session cookie"] = cookie["vc_session=".Length..];
            secrets["anonymous CSRF token"] = anonymousToken;
            secrets["CSRF token"] = token;

            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);

            // Account creation and password reset, accepted and refused.
            var newAccountPassword = TestDatabase.NewPassword();
            var resetPassword = TestDatabase.NewPassword();
            var refusedPassword = $"short-{Guid.NewGuid():N}"[..11];
            secrets["new account password"] = newAccountPassword;
            secrets["reset password"] = resetPassword;
            secrets["refused password"] = refusedPassword;
            object Colleague(string newPassword) => new
            {
                fullName = "Colleague",
                role = "Veterinarian",
                account = new { userName = "colleague", password = newPassword },
            };
            using (var created = await client.SendAsync(
                HttpMethod.Post, "/api/employees", token, Colleague(newAccountPassword)))
            {
                Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            }

            using (var refused = await client.SendAsync(
                HttpMethod.Post, "/api/employees", token, Colleague(refusedPassword)))
            {
                Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            }

            await using (var context = database.CreateContext())
            {
                var colleague = await context.UserAccounts.SingleAsync(a => a.UserName == "colleague");
                secrets["new account hash"] = colleague.PasswordHash;
                using var reset = await client.SendAsync(
                    HttpMethod.Put,
                    $"/api/employees/{colleague.EmployeeId}/account/password",
                    token,
                    new { password = resetPassword });
                Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
            }

            using (var rejected = await client.SendAsync(HttpMethod.Post, "/api/auth/sign-out", "not-a-token"))
            {
                Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
            }

            using (var signOut = await client.SendAsync(HttpMethod.Post, "/api/auth/sign-out", token))
            {
                Assert.Equal(HttpStatusCode.NoContent, signOut.StatusCode);
            }

            Assert.Equal(HttpStatusCode.Unauthorized, await factory.GetWithCookieAsync(cookie));
        }

        // The capture saw detailed framework logging, including the SQL that touched the accounts.
        Assert.Contains(logs.Entries, e => e.Contains(" Debug "));
        Assert.Contains(logs.Entries, e => e.Contains("INSERT INTO [UserSessions]"));
        foreach (var (name, value) in secrets)
        {
            Assert.False(
                logs.Entries.Any(e => e.Contains(value, StringComparison.OrdinalIgnoreCase)),
                $"The {name} appears in the logs.");
        }
    }
}
