using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VeterinaryClinic.Api.Application.Common;
using VeterinaryClinic.Api.Application.Employees;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Infrastructure.Repositories;
using VeterinaryClinic.Api.Presentation;
using VeterinaryClinic.Api.Tests.Infrastructure;

namespace VeterinaryClinic.Api.Tests;

public sealed class EmployeeTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    public static TheoryData<string, string> Endpoints => new()
    {
        { "GET", "/api/employees" },
        { "GET", "/api/employees/doctors" },
        { "GET", "/api/employees/{id}" },
        { "POST", "/api/employees" },
        { "PUT", "/api/employees/{id}" },
        { "POST", "/api/employees/{id}/activate" },
        { "POST", "/api/employees/{id}/deactivate" },
        { "POST", "/api/employees/{id}/account" },
        { "PUT", "/api/employees/{id}/account/password" },
    };

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Endpoint_Returns401_WhenNotSignedIn(string method, string url)
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(
            new HttpMethod(method), url.Replace("{id}", "1"), await client.CsrfTokenAsync(), new { });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Endpoint_Returns403_ForAVeterinarian_AndChangesNothing(string method, string url)
    {
        var veterinarian = await database.AddAccountAsync(EmployeeRole.Veterinarian);
        var target = await database.AddAccountAsync(EmployeeRole.Administrator);
        var targetId = await database.EmployeeIdAsync(target);
        var before = await SnapshotAsync(targetId);
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var client = await SignedInClient.CreateAsync(factory, veterinarian);
        var name = TestEmployees.UniqueName();
        var password = TestDatabase.NewPassword();

        // A body each writing endpoint would accept from an administrator.
        using var response = await client.SendAsync(
            new HttpMethod(method),
            url.Replace("{id}", targetId.ToString()),
            method == "GET" ? null : new { fullName = name, role = Roles.Veterinarian, userName = name, password });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(before, await SnapshotAsync(targetId));
        await using var context = database.CreateContext();
        Assert.False(await context.Employees.AnyAsync(e => e.FullName == name));
    }

    [Fact]
    public async Task EmployeeWithoutAccount_IsCreatedViewedAndListed()
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await AdministratorAsync(factory);
        var name = TestEmployees.UniqueName();

        using var response = await admin.CreateAsync(
            TestEmployees.Body($"  {name} ", specialization: " surgeon ", rating: 4.5m));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<EmployeeResponse>())!;
        Assert.Equal($"/api/employees/{created.Id}", response.Headers.Location!.OriginalString);
        Assert.Equal(
            new EmployeeResponse(created.Id, name, Roles.Veterinarian, "surgeon", 4.5m, true, null), created);
        Assert.Equal(created, await admin.GetEmployeeAsync(created.Id));
        var list = await admin.Http.GetFromJsonAsync<List<EmployeeResponse>>("/api/employees");
        Assert.Contains(created, list!);
    }

    [Theory]
    [InlineData(Roles.Administrator, HttpStatusCode.OK)]
    [InlineData(Roles.Veterinarian, HttpStatusCode.Forbidden)]
    public async Task EmployeeWithAccount_CanSignInWithTheAssignedRole(string role, HttpStatusCode employeeList)
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await AdministratorAsync(factory);
        var userName = TestEmployees.UniqueName();
        var password = TestDatabase.NewPassword();

        var created = await admin.CreatedAsync(TestEmployees.Body(
            "New Colleague", role, account: new { userName = $" {userName.ToUpperInvariant()} ", password }));

        Assert.Equal(userName, created.UserName);
        using var colleague = factory.CreateClient();
        using var signIn = await colleague.SignInAsync(userName, password);
        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
        Assert.Equal(role, (await signIn.Content.ReadFromJsonAsync<CurrentUserResponse>())!.Role);
        Assert.Equal(employeeList, (await colleague.GetAsync("/api/employees")).StatusCode);
    }

    public static TheoryData<string, object> InvalidEmployees
    {
        get
        {
            var account = new { userName = "someone", password = "long-enough-placeholder" };
            return new()
            {
                { "FullName", TestEmployees.Body("   ") },
                { "FullName", TestEmployees.Body(new string('n', 201)) },
                { "Role", TestEmployees.Body("Name", role: "Owner") },
                { "Role", TestEmployees.Body("Name", role: "1") },
                { "Role", TestEmployees.Body("Name", role: "") },
                { "Specialization", TestEmployees.Body("Name", specialization: new string('s', 101)) },
                { "Rating", TestEmployees.Body("Name", rating: 0.9m) },
                { "Rating", TestEmployees.Body("Name", rating: 4.25m) },
                { "Rating", TestEmployees.Body("Name", rating: 5.1m) },
                { "Account.UserName", TestEmployees.Body("Name", account: account with { userName = " " }) },
                { "Account.UserName", TestEmployees.Body("Name", account: account with { userName = new string('u', 65) }) },
                { "Account.Password", TestEmployees.Body("Name", account: account with { password = "" }) },
                { "Account.Password", TestEmployees.Body("Name", account: account with { password = new string('p', 11) }) },
                { "Account.Password", TestEmployees.Body("Name", account: account with { password = new string('p', 129) }) },
            };
        }
    }

    [Theory]
    [MemberData(nameof(InvalidEmployees), DisableDiscoveryEnumeration = true)]
    public async Task InvalidEmployee_IsRejectedWithTheField_AndNothingIsStored(string field, object body)
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await AdministratorAsync(factory);
        var before = await CountsAsync();

        using var response = await admin.CreateAsync(body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(field, await ErrorFieldsAsync(response));
        Assert.Equal(before, await CountsAsync());
    }

    [Theory]
    [InlineData("1")]
    [InlineData("4.5")]
    [InlineData("5")]
    [InlineData(null)]
    public async Task Rating_IsStoredExactlyAsEntered(string? text)
    {
        decimal? rating = text is null ? null : decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await AdministratorAsync(factory);

        var created = await admin.CreatedAsync(TestEmployees.Body("Rated", rating: rating));

        Assert.Equal(rating, (await admin.GetEmployeeAsync(created.Id)).Rating);
    }

    [Fact]
    public async Task TakenUserName_IsRefused_AndNoEmployeeIsCreated()
    {
        var existing = await database.AddAccountAsync(EmployeeRole.Veterinarian);
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await AdministratorAsync(factory);
        var before = await CountsAsync();

        using var response = await admin.CreateAsync(TestEmployees.Body(
            "Second",
            account: new { userName = existing.UserName.ToUpperInvariant(), password = TestDatabase.NewPassword() }));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(before, await CountsAsync());
    }

    [Fact]
    public async Task ConcurrentCreationWithOneUserName_CreatesOneAccountAndOneEmployee()
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await AdministratorAsync(factory);
        var userName = TestEmployees.UniqueName();
        var password = TestDatabase.NewPassword();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ =>
            admin.CreateAsync(TestEmployees.Body(userName, account: new { userName, password }))));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(4, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        await using var context = database.CreateContext();
        Assert.Equal(1, await context.Employees.CountAsync(e => e.FullName == userName));
    }

    [Fact]
    public async Task Account_CanBeAddedToAnEmployeeOnce()
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await AdministratorAsync(factory);
        var employee = await admin.CreatedAsync(TestEmployees.Body("Late Starter"));
        var url = $"/api/employees/{employee.Id}/account";
        var userName = TestEmployees.UniqueName();
        var password = TestDatabase.NewPassword();

        using var weak = await admin.SendAsync(HttpMethod.Post, url, new { userName, password = "short" });
        using var added = await admin.SendAsync(HttpMethod.Post, url, new { userName, password });
        using var again = await admin.SendAsync(
            HttpMethod.Post, url, new { userName = TestEmployees.UniqueName(), password });
        using var unknown = await admin.SendAsync(
            HttpMethod.Post, "/api/employees/999999/account", new { userName = TestEmployees.UniqueName(), password });

        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        Assert.Contains("Password", await ErrorFieldsAsync(weak));
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
        Assert.Equal(userName, (await added.Content.ReadFromJsonAsync<EmployeeResponse>())!.UserName);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.SignInAsync(userName, password)).StatusCode);
    }

    [Fact]
    public async Task Update_ChangesTheAttributes_ButNotTheAccountOrActiveState()
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await AdministratorAsync(factory);
        var userName = TestEmployees.UniqueName();
        var created = await admin.CreatedAsync(TestEmployees.Body(
            "Before", specialization: "dentist", rating: 3, account: new { userName, password = TestDatabase.NewPassword() }));

        using var response = await admin.SendAsync(
            HttpMethod.Put,
            $"/api/employees/{created.Id}",
            new
            {
                fullName = "After",
                role = Roles.Administrator,
                specialization = "  ",
                rating = (decimal?)null,
                isActive = false,
                userName = "ignored",
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            new EmployeeResponse(created.Id, "After", Roles.Administrator, null, null, true, userName),
            await admin.GetEmployeeAsync(created.Id));
    }

    [Theory]
    [InlineData("GET", "")]
    [InlineData("PUT", "")]
    [InlineData("POST", "/activate")]
    [InlineData("POST", "/deactivate")]
    [InlineData("PUT", "/account/password")]
    public async Task UnknownEmployee_Returns404(string method, string suffix)
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await AdministratorAsync(factory);

        using var response = await admin.SendAsync(
            new HttpMethod(method),
            $"/api/employees/999999{suffix}",
            method == "GET"
                ? null
                : new { fullName = "Nobody", role = Roles.Veterinarian, password = TestDatabase.NewPassword() });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task PasswordReset_ReplacesThePasswordAndEndsTheSessions()
    {
        var colleague = await database.AddAccountAsync(EmployeeRole.Veterinarian);
        var colleagueId = await database.EmployeeIdAsync(colleague);
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await AdministratorAsync(factory);
        using var client = factory.CreateClient();
        var cookie = await client.SignInAndCopyCookieAsync(colleague);
        var oldHash = await HashAsync(colleague);
        var newPassword = TestDatabase.NewPassword();

        using var response = await admin.ResetPasswordAsync(colleagueId, newPassword);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await factory.GetWithCookieAsync(cookie));
        using var other = factory.CreateClient();
        Assert.Equal(
            HttpStatusCode.Unauthorized, (await other.SignInAsync(colleague.UserName, colleague.Password)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await other.SignInAsync(colleague.UserName, newPassword)).StatusCode);
        var newHash = await HashAsync(colleague);
        Assert.NotEqual(oldHash, newHash);
        Assert.DoesNotContain(newPassword, newHash);
        Assert.Equal(HttpStatusCode.OK, (await admin.Http.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task ResettingOnesOwnPassword_KeepsOnlyTheSessionMakingTheRequest()
    {
        var account = await database.AddAccountAsync(EmployeeRole.Administrator);
        var id = await database.EmployeeIdAsync(account);
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await SignedInClient.CreateAsync(factory, account);
        using var elsewhere = factory.CreateClient();
        var otherCookie = await elsewhere.SignInAndCopyCookieAsync(account);

        using var response = await admin.ResetPasswordAsync(id, TestDatabase.NewPassword());

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.Http.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await factory.GetWithCookieAsync(otherCookie));
    }

    [Theory]
    [InlineData("")]
    [InlineData("eleven-char")]
    public async Task UnacceptableNewPassword_IsRejected_AndTheOldOneStillWorks(string password)
    {
        var colleague = await database.AddAccountAsync(EmployeeRole.Veterinarian);
        var colleagueId = await database.EmployeeIdAsync(colleague);
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await AdministratorAsync(factory);

        using var response = await admin.ResetPasswordAsync(colleagueId, password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var client = factory.CreateClient();
        await client.SignInAndCopyCookieAsync(colleague);
    }

    [Fact]
    public async Task PasswordReset_ForAnEmployeeWithoutAccount_Returns404()
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await AdministratorAsync(factory);
        var employee = await admin.CreatedAsync(TestEmployees.Body("No Account"));

        using var response = await admin.ResetPasswordAsync(employee.Id, TestDatabase.NewPassword());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task DeactivatedEmployee_CannotSignIn_AndReactivationDoesNotReviveSessions()
    {
        var colleague = await database.AddAccountAsync(EmployeeRole.Veterinarian);
        var colleagueId = await database.EmployeeIdAsync(colleague);
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await AdministratorAsync(factory);
        using var client = factory.CreateClient();
        var cookie = await client.SignInAndCopyCookieAsync(colleague);

        using var deactivated = await admin.DeactivateAsync(colleagueId);

        Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);
        Assert.False((await deactivated.Content.ReadFromJsonAsync<EmployeeResponse>())!.IsActive);
        Assert.Equal(HttpStatusCode.Unauthorized, await factory.GetWithCookieAsync(cookie));

        using var attempt = factory.CreateClient();
        using var rightPassword = await attempt.SignInAsync(colleague.UserName, colleague.Password);
        using var wrongPassword = await attempt.SignInAsync(colleague.UserName, TestDatabase.NewPassword());
        Assert.Equal(HttpStatusCode.Unauthorized, rightPassword.StatusCode);
        Assert.Null(rightPassword.SetCookie("vc_session"));
        // The answer does not tell a deactivated account from a wrong password.
        Assert.Equal(await TitleAsync(wrongPassword), await TitleAsync(rightPassword));

        // A reset password does not reactivate anyone.
        var newPassword = TestDatabase.NewPassword();
        Assert.Equal(HttpStatusCode.NoContent, (await admin.ResetPasswordAsync(colleagueId, newPassword)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized, (await attempt.SignInAsync(colleague.UserName, newPassword)).StatusCode);

        using var activated = await admin.ActivateAsync(colleagueId);

        Assert.Equal(HttpStatusCode.OK, activated.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await factory.GetWithCookieAsync(cookie));
        Assert.Equal(HttpStatusCode.OK, (await attempt.SignInAsync(colleague.UserName, newPassword)).StatusCode);
    }

    [Fact]
    public async Task DoctorLookup_OffersActiveVeterinariansOnly()
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await AdministratorAsync(factory);
        var doctor = await admin.CreatedAsync(TestEmployees.Body("Doctor", specialization: "therapist"));
        var administrator = await admin.CreatedAsync(TestEmployees.Body("Reception", Roles.Administrator));
        var former = await admin.CreatedAsync(TestEmployees.Body("Former"));
        using var _ = await admin.DeactivateAsync(former.Id);

        var offered = (await admin.Http.GetFromJsonAsync<List<Doctor>>("/api/employees/doctors"))!;

        Assert.Contains(new Doctor(doctor.Id, "Doctor", "therapist"), offered);
        Assert.DoesNotContain(offered, d => d.Id == administrator.Id || d.Id == former.Id);
    }

    [Fact]
    public async Task Administrator_CannotDeactivateOrDemoteThemself()
    {
        var account = await database.AddAccountAsync(EmployeeRole.Administrator);
        var id = await database.EmployeeIdAsync(account);
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await SignedInClient.CreateAsync(factory, account);

        using var deactivate = await admin.DeactivateAsync(id);
        using var demote = await admin.SendAsync(
            HttpMethod.Put, $"/api/employees/{id}", TestEmployees.Body("Me", Roles.Veterinarian));
        using var rename = await admin.SendAsync(
            HttpMethod.Put, $"/api/employees/{id}", TestEmployees.Body("Renamed", Roles.Administrator));

        Assert.Equal(HttpStatusCode.Conflict, deactivate.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, demote.StatusCode);
        Assert.Equal(HttpStatusCode.OK, rename.StatusCode);
        var self = await admin.GetEmployeeAsync(id);
        Assert.True(self.IsActive);
        Assert.Equal(Roles.Administrator, self.Role);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LastAdministrator_CannotBeRemoved_EvenByARequestAlreadyAccepted(bool demote)
    {
        // Only a request that was authorized before its sender lost access can get here, so the service is
        // called directly, acting as a second administrator who is already deactivated.
        await using var isolated = await TestDatabase.CreateAsync();
        var last = await isolated.AddAccountAsync(EmployeeRole.Administrator);
        var former = await isolated.AddAccountAsync(EmployeeRole.Administrator);
        var lastId = await isolated.EmployeeIdAsync(last);
        var formerId = await isolated.EmployeeIdAsync(former);
        await using (var setup = isolated.CreateContext())
        {
            await setup.Employees.Where(e => e.Id == formerId)
                .ExecuteUpdateAsync(e => e.SetProperty(x => x.IsActive, false));
        }

        using var factory = new ClinicApiFactory(isolated.ConnectionString);
        using var scope = factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IEmployeeService>();

        var result = demote
            ? await service.UpdateAsync(
                lastId, new("Last", EmployeeRole.Veterinarian, null, null), former.Id, CancellationToken.None)
            : await service.SetActiveAsync(lastId, false, former.Id, CancellationToken.None);

        Assert.Equal(FailureKind.Conflict, result.Failure?.Kind);
        await using var context = isolated.CreateContext();
        var employee = await context.Employees.SingleAsync(e => e.Id == lastId);
        Assert.True(employee.IsActive);
        Assert.Equal(EmployeeRole.Administrator, employee.Role);
    }

    [Fact]
    public async Task AdministratorChanges_WaitForEachOther()
    {
        var colleague = await database.AddAccountAsync(EmployeeRole.Administrator);
        var colleagueId = await database.EmployeeIdAsync(colleague);
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await AdministratorAsync(factory);
        await using var context = database.CreateContext();
        var holder = await context.Database.BeginTransactionAsync();
        await context.Database.ExecuteSqlAsync(
            $"EXEC sp_getapplock @Resource = {EmployeeRepository.AdministratorLock}, @LockMode = N'Exclusive', @LockOwner = N'Transaction'");

        var pending = admin.DeactivateAsync(colleagueId);
        var finishedWhileHeld = await Task.WhenAny(pending, Task.Delay(TimeSpan.FromSeconds(1))) == pending;
        await holder.RollbackAsync();
        using var response = await pending;

        Assert.False(finishedWhileHeld);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AdministratorsDeactivatingEachOtherAtOnce_LeaveOneActive()
    {
        await using var isolated = await TestDatabase.CreateAsync();
        using var factory = new ClinicApiFactory(isolated.ConnectionString);
        var first = await isolated.AddAccountAsync(EmployeeRole.Administrator);
        var second = await isolated.AddAccountAsync(EmployeeRole.Administrator);
        using var firstClient = await SignedInClient.CreateAsync(factory, first);
        using var secondClient = await SignedInClient.CreateAsync(factory, second);
        var firstId = await isolated.EmployeeIdAsync(first);
        var secondId = await isolated.EmployeeIdAsync(second);

        var responses = await Task.WhenAll(
            firstClient.DeactivateAsync(secondId), secondClient.DeactivateAsync(firstId));

        // The loser is refused either by the safeguard or because it was already signed out.
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        await using var context = isolated.CreateContext();
        Assert.Equal(1, await context.Employees.CountAsync(e => e.IsActive));
    }

    [Fact]
    public async Task NoResponse_ContainsAPasswordOrHash()
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await AdministratorAsync(factory);
        var userName = TestEmployees.UniqueName();
        var password = TestDatabase.NewPassword();
        var newPassword = TestDatabase.NewPassword();
        var bodies = new List<string>();

        async Task Record(Task<HttpResponseMessage> request)
        {
            using var response = await request;
            bodies.Add(await response.Content.ReadAsStringAsync());
        }

        await Record(admin.CreateAsync(TestEmployees.Body("Secretive", account: new { userName, password })));
        int id;
        string firstHash;
        await using (var context = database.CreateContext())
        {
            var account = await context.UserAccounts.SingleAsync(a => a.UserName == userName);
            (id, firstHash) = (account.EmployeeId, account.PasswordHash);
        }

        await Record(admin.CreateAsync(TestEmployees.Body("Duplicate", account: new { userName, password })));
        await Record(admin.SendAsync(HttpMethod.Post, $"/api/employees/{id}/account", new { userName, password }));
        await Record(admin.ResetPasswordAsync(id, newPassword));
        await Record(admin.Http.GetAsync("/api/employees"));
        await Record(admin.Http.GetAsync($"/api/employees/{id}"));
        await Record(admin.Http.GetAsync("/api/employees/doctors"));
        await Record(admin.DeactivateAsync(id));
        await Record(admin.ActivateAsync(id));

        string secondHash;
        await using (var context = database.CreateContext())
        {
            secondHash = (await context.UserAccounts.SingleAsync(a => a.UserName == userName)).PasswordHash;
        }

        Assert.All(bodies, body =>
        {
            foreach (var secret in new[] { password, newPassword, firstHash, secondHash })
            {
                Assert.DoesNotContain(secret, body);
            }

            Assert.DoesNotContain("passwordHash", body, StringComparison.OrdinalIgnoreCase);
        });
    }

    private async Task<SignedInClient> AdministratorAsync(ClinicApiFactory factory) =>
        await SignedInClient.CreateAsync(factory, await database.AddAccountAsync(EmployeeRole.Administrator));

    private async Task<(int Employees, int Accounts)> CountsAsync()
    {
        await using var context = database.CreateContext();
        return (await context.Employees.CountAsync(), await context.UserAccounts.CountAsync());
    }

    private async Task<string> SnapshotAsync(int employeeId)
    {
        await using var context = database.CreateContext();
        var employee = await context.Employees.SingleAsync(e => e.Id == employeeId);
        var account = await context.UserAccounts.SingleAsync(a => a.EmployeeId == employeeId);
        return $"{employee.FullName}|{employee.Role}|{employee.IsActive}|{account.UserName}|{account.PasswordHash}";
    }

    private async Task<string> HashAsync(TestAccount account)
    {
        await using var context = database.CreateContext();
        return (await context.UserAccounts.SingleAsync(a => a.Id == account.Id)).PasswordHash;
    }

    private static async Task<IEnumerable<string>> ErrorFieldsAsync(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        return problem.GetProperty("errors").EnumerateObject().Select(p => p.Name).ToList();
    }

    private static async Task<string> TitleAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString()!;
}
