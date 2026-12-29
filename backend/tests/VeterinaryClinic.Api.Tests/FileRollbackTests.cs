using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Application.Catalogs;
using VeterinaryClinic.Api.Application.Files;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Tests.Infrastructure;

namespace VeterinaryClinic.Api.Tests;

public sealed class FileRollbackTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    private static readonly byte[] Pdf = "%PDF-1.7 result"u8.ToArray();

    private static async Task<HttpResponseMessage> UploadAsync(SignedInClient who, string url, byte[] bytes, string name)
    {
        using var content = new MultipartFormDataContent { { new ByteArrayContent(bytes), "file", name } };
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
        request.Headers.Add("X-CSRF-TOKEN", await who.Http.CsrfTokenAsync());
        return await who.Http.SendAsync(request);
    }

    [Fact]
    public async Task Files_AreCheckedByContent_AndServedOnlyToThoseWhoMaySeeThem()
    {
        using var clinic = await Clinic.CreateAsync(database);
        using var other = await Clinic.CreateAsync(database);
        var visit = await clinic.AtAsync(AppointmentStatus.CheckIn);
        var url = $"/api/appointments/{visit.Id}/attachments";

        using var attached = await UploadAsync(clinic.Vet, url, Pdf, @"..\..\blood.pdf");
        var file = Assert.Single((await Clinic.ReadAsync(attached)).Attachments);
        using var disguised = await UploadAsync(clinic.Admin, url, "<html>"u8.ToArray(), "scan.png");
        using var tooLarge = await UploadAsync(clinic.Admin, url, [.. Png, .. new byte[10 * 1024 * 1024]], "big.png");
        using var downloaded = await clinic.Vet.Http.GetAsync($"{url}/{file.Id}");
        using var denied = await other.Vet.Http.GetAsync($"{url}/{file.Id}");
        using var photo = await UploadAsync(clinic.Admin, $"/api/pets/{clinic.PetId}/photos", Png, "milo.png");
        using var notImage = await UploadAsync(clinic.Admin, $"/api/pets/{clinic.PetId}/photos", Pdf, "x.pdf");
        var photos = await clinic.Vet.Http.GetFromJsonAsync<List<PhotoDetails>>($"/api/pets/{clinic.PetId}/photos");
        using var shown = await clinic.Vet.Http.GetAsync($"/api/pets/{clinic.PetId}/photos/{Assert.Single(photos!).Id}");

        Assert.Equal("blood.pdf", file.FileName);
        Assert.Equal(HttpStatusCode.BadRequest, disguised.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLarge.StatusCode);
        Assert.Equal(Pdf, await downloaded.Content.ReadAsByteArrayAsync());
        Assert.Equal("application/pdf", downloaded.Content.Headers.ContentType!.MediaType);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, photo.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, notImage.StatusCode);
        Assert.Equal(Png, await shown.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Rollback_GoesOneStepBack_ForAdministratorsOnly_AndIsAudited()
    {
        using var clinic = await Clinic.CreateAsync(database);
        var visit = await clinic.AtAsync(AppointmentStatus.Paid);
        var url = $"/api/appointments/{visit.Id}/rollback";
        async Task<AppointmentStatus> Back()
        {
            using var response = await clinic.Admin.SendAsync(HttpMethod.Post, url);
            return (await Clinic.ReadAsync(response)).Status;
        }

        using var byVet = await clinic.Vet.SendAsync(HttpMethod.Post, url);
        Assert.Equal(HttpStatusCode.Forbidden, byVet.StatusCode);
        Assert.Equal(AppointmentStatus.Ready, await Back());
        Assert.Equal(AppointmentStatus.InProgress, await Back());
        Assert.Equal(AppointmentStatus.CheckIn, await Back());
        Assert.Equal(AppointmentStatus.Booking, await Back());
        using var none = await clinic.Admin.SendAsync(HttpMethod.Post, url);
        Assert.Equal(HttpStatusCode.Conflict, none.StatusCode);
        await using var context = database.CreateContext();
        Assert.Equal(4, await context.AuditEntries.CountAsync(
            e => e.AppointmentId == visit.Id && e.Action == AuditEntry.Rollback));

        var closed = await clinic.AtAsync(AppointmentStatus.Closed);
        using var fromClosed = await clinic.Admin.SendAsync(HttpMethod.Post, $"/api/appointments/{closed.Id}/rollback");
        Assert.Equal(HttpStatusCode.Conflict, fromClosed.StatusCode);
    }

    [Fact]
    public async Task InvoiceAndVaccinations_ComeFromTheVisitsItems()
    {
        using var clinic = await Clinic.CreateAsync(database);
        var code = Guid.NewGuid().ToString("N")[..20];
        using var created = await clinic.Admin.SendAsync(HttpMethod.Post, "/api/services",
            new { code, name = "Rabies", durationMinutes = 10, price = 20, isVaccination = true });
        var service = (await created.Content.ReadFromJsonAsync<ServiceDetails>())!;
        var visit = await clinic.AtAsync(AppointmentStatus.InProgress);
        var url = $"/api/appointments/{visit.Id}";
        using var early = await clinic.Admin.Http.GetAsync($"{url}/invoice");
        using var added = await clinic.Vet.SendAsync(
            HttpMethod.Post, $"{url}/items", new { serviceId = service.Id, quantity = 1 });
        using var renamed = await clinic.Admin.SendAsync(HttpMethod.Put, $"/api/services/{service.Id}",
            new { code, name = "Renamed", durationMinutes = 10, price = 50, isVaccination = false });
        using var ready = await clinic.MoveAsync(clinic.Vet, visit.Id, "Ready");

        var invoice = await clinic.Admin.Http.GetFromJsonAsync<AppointmentDetails>($"{url}/invoice");
        var vaccinations = await clinic.Vet.Http.GetFromJsonAsync<List<Vaccination>>(
            $"/api/pets/{clinic.PetId}/vaccinations");

        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        Assert.Equal(20, invoice!.Total);
        Assert.Equal("Rabies", Assert.Single(invoice.Items).Name);
        Assert.Equal("Rabies", Assert.Single(vaccinations!).Name);
        Assert.Equal(HttpStatusCode.Forbidden, (await clinic.Vet.Http.GetAsync($"{url}/invoice")).StatusCode);
    }
}
