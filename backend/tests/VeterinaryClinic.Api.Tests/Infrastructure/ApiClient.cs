using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using VeterinaryClinic.Api.Presentation;

namespace VeterinaryClinic.Api.Tests.Infrastructure;

/// <summary>Requests as the browser application makes them.</summary>
public static class ApiClient
{
    public static async Task<string> CsrfTokenAsync(this HttpClient client) =>
        (await client.GetFromJsonAsync<CsrfTokenResponse>("/api/auth/csrf-token"))!.Token;

    public static async Task<HttpResponseMessage> SendAsync(
        this HttpClient client, HttpMethod method, string url, string? csrfToken, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (csrfToken is not null)
        {
            request.Headers.Add("X-CSRF-TOKEN", csrfToken);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await client.SendAsync(request);
    }

    public static async Task<HttpResponseMessage> SignInAsync(this HttpClient client, string userName, string password) =>
        await client.SendAsync(
            HttpMethod.Post, "/api/auth/sign-in", await client.CsrfTokenAsync(), new { userName, password });

    public static async Task<HttpResponseMessage> SignOutAsync(this HttpClient client) =>
        await client.SendAsync(HttpMethod.Post, "/api/auth/sign-out", await client.CsrfTokenAsync());

    /// <summary>Signs in, asserts success and returns the "name=value" of the session cookie.</summary>
    public static async Task<string> SignInAndCopyCookieAsync(this HttpClient client, TestAccount account)
    {
        using var response = await client.SignInAsync(account.UserName, account.Password);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return response.SetCookie("vc_session")!.Split(';')[0];
    }

    public static string? SetCookie(this HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.SingleOrDefault(v => v.StartsWith(name + "=", StringComparison.Ordinal))
            : null;

    /// <summary>A request from somewhere else that holds nothing but the given cookie.</summary>
    public static async Task<HttpStatusCode> GetWithCookieAsync(
        this WebApplicationFactory<Program> factory, string cookie, string url = "/api/auth/me")
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("Cookie", cookie);
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }
}
