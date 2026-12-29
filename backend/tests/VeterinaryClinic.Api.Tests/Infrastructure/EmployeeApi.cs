using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Presentation;

namespace VeterinaryClinic.Api.Tests.Infrastructure;

/// <summary>A signed-in browser that manages employees.</summary>
public sealed class SignedInClient(HttpClient client, string csrfToken) : IDisposable
{
    public HttpClient Http => client;

    public static async Task<SignedInClient> CreateAsync(WebApplicationFactory<Program> factory, TestAccount account)
    {
        var client = factory.CreateClient();
        await client.SignInAndCopyCookieAsync(account);
        return new SignedInClient(client, await client.CsrfTokenAsync());
    }

    public Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body = null) =>
        client.SendAsync(method, url, csrfToken, body);

    public Task<HttpResponseMessage> CreateAsync(object body) => SendAsync(HttpMethod.Post, "/api/employees", body);

    public async Task<EmployeeResponse> CreatedAsync(object body)
    {
        using var response = await CreateAsync(body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<EmployeeResponse>())!;
    }

    public async Task<EmployeeResponse> GetEmployeeAsync(int id) =>
        (await client.GetFromJsonAsync<EmployeeResponse>($"/api/employees/{id}"))!;

    public Task<HttpResponseMessage> DeactivateAsync(int id) =>
        SendAsync(HttpMethod.Post, $"/api/employees/{id}/deactivate");

    public Task<HttpResponseMessage> ActivateAsync(int id) =>
        SendAsync(HttpMethod.Post, $"/api/employees/{id}/activate");

    public Task<HttpResponseMessage> ResetPasswordAsync(int id, string password) =>
        SendAsync(HttpMethod.Put, $"/api/employees/{id}/account/password", new { password });

    public void Dispose() => client.Dispose();
}

public static class TestEmployees
{
    public static object Body(
        string fullName,
        string role = Roles.Veterinarian,
        string? specialization = null,
        decimal? rating = null,
        object? account = null) =>
        new { fullName, role, specialization, rating, account };

    public static string UniqueName() => $"name-{Guid.NewGuid():N}";

    public static async Task<int> EmployeeIdAsync(this TestDatabase database, TestAccount account)
    {
        await using var context = database.CreateContext();
        return await context.UserAccounts.Where(a => a.Id == account.Id).Select(a => a.EmployeeId).SingleAsync();
    }
}
