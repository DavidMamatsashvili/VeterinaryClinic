using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Presentation;
using VeterinaryClinic.Api.Tests.Infrastructure;

namespace VeterinaryClinic.Api.Tests;

public sealed class AuthenticationTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    [Theory]
    [InlineData(EmployeeRole.Administrator)]
    [InlineData(EmployeeRole.Veterinarian)]
    public async Task SignIn_WithValidCredentials_StartsSession(EmployeeRole role)
    {
        var account = await database.AddAccountAsync(role);
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var response = await client.SignInAsync($"  {account.UserName.ToUpperInvariant()} ", account.Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cookie = response.SetCookie("vc_session")!.ToLowerInvariant();
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=strict", cookie);
        Assert.DoesNotContain("expires=", cookie); // Ends with the browser session: no "remember me".

        var user = await client.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me");
        Assert.Equal(new CurrentUserResponse(account.UserName, $"Test {role}", role.ToString()), user);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SignIn_WithWrongCredentials_Returns401WithoutSession(bool userExists)
    {
        var account = await database.AddAccountAsync(EmployeeRole.Administrator);
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var response = await client.SignInAsync(
            userExists ? account.UserName : "nobody", userExists ? "not the password" : account.Password);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.SetCookie("vc_session"));
        Assert.Contains("Invalid user name or password.", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Theory]
    [InlineData("", "something")]
    [InlineData("someone", "")]
    [InlineData("someone", null)]
    public async Task SignIn_WithMissingFields_Returns400(string userName, string? password)
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(
            HttpMethod.Post, "/api/auth/sign-in", await client.CsrfTokenAsync(), new { userName, password });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SignIn_WithOverlongPassword_Returns400()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var response = await client.SignInAsync("someone", new string('x', 129));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SignOut_RejectsCopiedCookie()
    {
        var account = await database.AddAccountAsync(EmployeeRole.Veterinarian);
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var copiedCookie = await client.SignInAndCopyCookieAsync(account);
        Assert.Equal(HttpStatusCode.OK, await factory.GetWithCookieAsync(copiedCookie));

        using var response = await client.SignOutAsync();

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await factory.GetWithCookieAsync(copiedCookie));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        await using var context = database.CreateContext();
        Assert.False(await context.UserSessions.AnyAsync(s => s.UserAccountId == account.Id));
    }

    [Fact]
    public async Task SignOut_LeavesOtherSessionsOfTheSameAccountSignedIn()
    {
        var account = await database.AddAccountAsync(EmployeeRole.Veterinarian);
        using var factory = CreateFactory();
        using var first = factory.CreateClient();
        using var second = factory.CreateClient();
        await first.SignInAndCopyCookieAsync(account);
        var secondCookie = await second.SignInAndCopyCookieAsync(account);

        using var response = await first.SignOutAsync();

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await factory.GetWithCookieAsync(secondCookie));
    }

    [Fact]
    public async Task SignInAgain_EndsTheReplacedSession()
    {
        var account = await database.AddAccountAsync(EmployeeRole.Administrator);
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var firstCookie = await client.SignInAndCopyCookieAsync(account);

        var secondCookie = await client.SignInAndCopyCookieAsync(account);

        Assert.Equal(HttpStatusCode.Unauthorized, await factory.GetWithCookieAsync(firstCookie));
        Assert.Equal(HttpStatusCode.OK, await factory.GetWithCookieAsync(secondCookie));
    }

    [Fact]
    public async Task Session_IsRejectedAfterItsLifetime_EvenIfUsedMeanwhile()
    {
        var account = await database.AddAccountAsync(EmployeeRole.Administrator);
        var clock = new TestClock();
        using var factory = CreateFactory(clock);
        using var client = factory.CreateClient();
        var cookie = await client.SignInAndCopyCookieAsync(account);

        clock.Advance(TimeSpan.FromHours(7.9));
        Assert.Equal(HttpStatusCode.OK, await factory.GetWithCookieAsync(cookie));

        clock.Advance(TimeSpan.FromHours(0.2));
        Assert.Equal(HttpStatusCode.Unauthorized, await factory.GetWithCookieAsync(cookie));
    }

    [Fact]
    public async Task Session_IsRejected_WhenExpiredOnTheServerAlone()
    {
        var account = await database.AddAccountAsync(EmployeeRole.Administrator);
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var cookie = await client.SignInAndCopyCookieAsync(account);

        await using (var context = database.CreateContext())
        {
            await context.UserSessions
                .Where(s => s.UserAccountId == account.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.ExpiresAt, DateTimeOffset.UtcNow.AddMinutes(-1)));
        }

        Assert.Equal(HttpStatusCode.Unauthorized, await factory.GetWithCookieAsync(cookie));
    }

    [Fact]
    public async Task Session_IsRejected_WhenCookieExpiredAlthoughTheServerRowHasNot()
    {
        var account = await database.AddAccountAsync(EmployeeRole.Administrator);
        var clock = new TestClock();
        using var factory = CreateFactory(clock);
        using var client = factory.CreateClient();
        var cookie = await client.SignInAndCopyCookieAsync(account);

        await using (var context = database.CreateContext())
        {
            await context.UserSessions
                .Where(s => s.UserAccountId == account.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.ExpiresAt, DateTimeOffset.UtcNow.AddDays(30)));
        }

        clock.Advance(TimeSpan.FromHours(9));

        Assert.Equal(HttpStatusCode.Unauthorized, await factory.GetWithCookieAsync(cookie));
    }

    [Fact]
    public async Task Session_IsRejected_WhenCookieIsForgedOrAltered()
    {
        var account = await database.AddAccountAsync(EmployeeRole.Administrator);
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var cookie = await client.SignInAndCopyCookieAsync(account);
        var middle = cookie.Length / 2;
        var altered = cookie[..middle] + (cookie[middle] == 'A' ? 'B' : 'A') + cookie[(middle + 1)..];

        Assert.Equal(HttpStatusCode.Unauthorized, await factory.GetWithCookieAsync("vc_session=forged"));
        Assert.Equal(HttpStatusCode.Unauthorized, await factory.GetWithCookieAsync(altered));
        Assert.Equal(HttpStatusCode.OK, await factory.GetWithCookieAsync(cookie));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-token")]
    public async Task SignIn_WithoutValidCsrfToken_IsRejected(string? token)
    {
        var account = await database.AddAccountAsync(EmployeeRole.Administrator);
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        await client.CsrfTokenAsync();

        using var response = await client.SendAsync(
            HttpMethod.Post, "/api/auth/sign-in", token,
            new { userName = account.UserName, password = account.Password });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(response.SetCookie("vc_session"));
    }

    [Fact]
    public async Task SignIn_WithAnotherBrowsersCsrfToken_IsRejected()
    {
        var account = await database.AddAccountAsync(EmployeeRole.Administrator);
        using var factory = CreateFactory();
        using var other = factory.CreateClient();
        using var client = factory.CreateClient();
        var othersToken = await other.CsrfTokenAsync();
        await client.CsrfTokenAsync();

        using var response = await client.SendAsync(
            HttpMethod.Post, "/api/auth/sign-in", othersToken,
            new { userName = account.UserName, password = account.Password });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SignOut_WithoutValidCsrfToken_IsRejectedAndKeepsTheSession()
    {
        var account = await database.AddAccountAsync(EmployeeRole.Administrator);
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var tokenFromBeforeSignIn = await client.CsrfTokenAsync();
        await client.SignInAndCopyCookieAsync(account);

        foreach (var token in new[] { null, "not-a-token", tokenFromBeforeSignIn })
        {
            using var response = await client.SendAsync(HttpMethod.Post, "/api/auth/sign-out", token);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task EveryStateChangingMethod_RequiresCsrfToken(string method)
    {
        var account = await database.AddAccountAsync(EmployeeRole.Administrator);
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        await client.SignInAndCopyCookieAsync(account);

        using var without = await client.SendAsync(new HttpMethod(method), "/api/test-probe/write", csrfToken: null);
        using var with = await client.SendAsync(
            new HttpMethod(method), "/api/test-probe/write", await client.CsrfTokenAsync());

        Assert.Equal(HttpStatusCode.BadRequest, without.StatusCode);
        Assert.Equal(HttpStatusCode.OK, with.StatusCode);
    }

    [Fact]
    public async Task Password_IsStoredOnlyAsSaltedHash()
    {
        var password = TestDatabase.NewPassword();
        await using var ownDatabase = await TestDatabase.CreateAsync();
        using var factory = new ClinicApiFactory(ownDatabase.ConnectionString)
        {
            AdministratorUserName = "first-admin",
            AdministratorPassword = password,
            AdministratorFullName = "First Administrator",
        };
        using var client = factory.CreateClient();

        await using var context = ownDatabase.CreateContext();
        var account = await context.UserAccounts.SingleAsync();

        Assert.DoesNotContain(password, account.PasswordHash);
        var hasher = new PasswordHasher<UserAccount>();
        Assert.NotEqual(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(account, account.PasswordHash, password));
        Assert.NotEqual(account.PasswordHash, hasher.HashPassword(account, password)); // Salted.
    }

    [Fact]
    public async Task Database_AllowsOnlyOneAccountPerEmployee()
    {
        var account = await database.AddAccountAsync(EmployeeRole.Veterinarian);
        await using var context = database.CreateContext();
        var employeeId = await context.UserAccounts
            .Where(a => a.Id == account.Id)
            .Select(a => a.EmployeeId)
            .SingleAsync();

        context.UserAccounts.Add(new UserAccount { UserName = $"second-{Guid.NewGuid():N}", EmployeeId = employeeId });

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task OutsideDevelopment_CookiesAreSecure()
    {
        var account = await database.AddAccountAsync(EmployeeRole.Administrator);
        using var factory = new ClinicApiFactory(database.ConnectionString) { Environment = "Production" };
        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        using var token = await client.GetAsync("/api/auth/csrf-token");
        var body = await token.Content.ReadFromJsonAsync<CsrfTokenResponse>();
        using var signIn = await client.SendAsync(
            HttpMethod.Post, "/api/auth/sign-in", body!.Token,
            new { userName = account.UserName, password = account.Password });

        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
        foreach (var cookie in new[] { token.SetCookie("vc_csrf")!, signIn.SetCookie("vc_session")! })
        {
            Assert.Contains("; secure", cookie.ToLowerInvariant());
            Assert.Contains("; httponly", cookie.ToLowerInvariant());
            Assert.Contains("samesite=strict", cookie.ToLowerInvariant());
        }
    }

    [Fact]
    public async Task Health_IsUnaffectedByASessionCookie_WhenDatabaseIsUnreachable()
    {
        var account = await database.AddAccountAsync(EmployeeRole.Administrator);
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var cookie = await client.SignInAndCopyCookieAsync(account);

        var unreachable = new SqlConnectionStringBuilder(database.ConnectionString)
        {
            DataSource = "tcp:127.0.0.1,1",
            ConnectTimeout = 2,
        };
        using var broken = new ClinicApiFactory(unreachable.ConnectionString);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, await broken.GetWithCookieAsync(cookie, "/api/health"));
    }

    private ClinicApiFactory CreateFactory(TimeProvider? clock = null) =>
        new(database.ConnectionString) { Clock = clock };

    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
