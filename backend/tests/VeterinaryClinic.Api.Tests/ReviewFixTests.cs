using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Application.Catalogs;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Tests.Infrastructure;
using Status = VeterinaryClinic.Api.Domain.AppointmentStatus;

namespace VeterinaryClinic.Api.Tests;

/// <summary>The access rules and business decisions approved after the final review.</summary>
public sealed class ReviewFixTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private static async Task<(int Service, int Drug)> CatalogAsync(Clinic clinic)
    {
        var code = Guid.NewGuid().ToString("N")[..20];
        using var service = await clinic.Admin.SendAsync(HttpMethod.Post, "/api/services",
            new { code, name = "Exam", durationMinutes = 20, price = 10 });
        using var drug = await clinic.Admin.SendAsync(HttpMethod.Post, "/api/medications",
            new { sku = code, name = "Drug", dosageForm = "tablet", purchasePrice = 1, salePrice = 2 });
        return ((await service.Content.ReadFromJsonAsync<ServiceDetails>())!.Id,
            (await drug.Content.ReadFromJsonAsync<MedicationDetails>())!.Id);
    }

    private static async Task ExpectAsync(HttpStatusCode status, Task<HttpResponseMessage> request)
    {
        using var response = await request;
        Assert.Equal(status, response.StatusCode);
    }

    [Fact]
    public async Task Veterinarians_ReceiveNoFinancialData()
    {
        using var clinic = await Clinic.CreateAsync(database);
        var (service, _) = await CatalogAsync(clinic);
        var visit = await clinic.AtAsync(Status.InProgress);
        var url = $"/api/appointments/{visit.Id}";

        using var added = await clinic.Vet.SendAsync(HttpMethod.Post, $"{url}/items", new { serviceId = service, quantity = 1 });

        var bodies = new List<string> { await added.Content.ReadAsStringAsync() };
        foreach (var path in new[]
        {
            url, "/api/appointments", $"/api/pets/{clinic.PetId}/history", "/api/services", "/api/medications",
        })
        {
            bodies.Add(await clinic.Vet.Http.GetStringAsync(path));
        }

        foreach (var body in bodies)
        {
            using var json = JsonDocument.Parse(body);
            AssertNoMoney(json.RootElement);
        }

        var seen = await clinic.Admin.Http.GetFromJsonAsync<AppointmentDetails>(url);
        Assert.Equal(10, seen!.Total);
    }

    // Every money property is absent, null or an empty list.
    private static void AssertNoMoney(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                AssertNoMoney(item);
            }
        }
        else if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (property.Name is "price" or "purchasePrice" or "salePrice" or "unitPrice" or "amount" or "total"
                    or "paid" or "balance")
                {
                    Assert.True(property.Value.ValueKind == JsonValueKind.Null, property.Name);
                }
                else if (property.Name is "payments" or "correctionNotes")
                {
                    Assert.Equal(0, property.Value.GetArrayLength());
                }
                else
                {
                    AssertNoMoney(property.Value);
                }
            }
        }
    }

    [Fact]
    public async Task CancelledAssignment_GivesNoAccessToThePet()
    {
        using var clinic = await Clinic.CreateAsync(database);
        var visit = await clinic.BookAsync();
        var pet = $"/api/pets/{clinic.PetId}";
        await ExpectAsync(HttpStatusCode.OK, clinic.Vet.Http.GetAsync($"{pet}/history"));

        await ExpectAsync(HttpStatusCode.OK, clinic.MoveAsync(clinic.Admin, visit.Id, "Cancelled", "r"));

        foreach (var path in new[] { pet, $"{pet}/weights", $"{pet}/history", $"{pet}/vaccinations", $"{pet}/photos" })
        {
            await ExpectAsync(HttpStatusCode.Forbidden, clinic.Vet.Http.GetAsync(path));
        }
    }

    [Fact]
    public async Task NoClinicalEntries_BeforeCheckIn()
    {
        using var clinic = await Clinic.CreateAsync(database);
        var (_, drug) = await CatalogAsync(clinic);
        var visit = await clinic.BookAsync();
        var url = $"/api/appointments/{visit.Id}";
        var prescription = new { medicationId = drug, dosage = "1", frequency = "daily", durationDays = 1 };

        await ExpectAsync(HttpStatusCode.Conflict, clinic.Vet.SendAsync(HttpMethod.Put, $"{url}/clinical", new { complaint = "x" }));
        await ExpectAsync(HttpStatusCode.Conflict, clinic.Vet.SendAsync(HttpMethod.Post, $"{url}/weight", new { kilograms = 4 }));
        await ExpectAsync(HttpStatusCode.Conflict, clinic.Vet.SendAsync(HttpMethod.Post, $"{url}/prescriptions", prescription));
    }

    [Theory]
    [InlineData(Status.CheckIn, HttpStatusCode.OK)]
    [InlineData(Status.InProgress, HttpStatusCode.OK)]
    [InlineData(Status.OnHold, HttpStatusCode.OK)]
    [InlineData(Status.Ready, HttpStatusCode.OK)]
    [InlineData(Status.Paid, HttpStatusCode.OK)]
    [InlineData(Status.Closed, HttpStatusCode.Conflict)]
    public async Task ClinicalRecordAndPrescriptions_ByStatus(Status status, HttpStatusCode expected)
    {
        using var clinic = await Clinic.CreateAsync(database);
        var (service, drug) = await CatalogAsync(clinic);
        var visit = await clinic.AtAsync(status);
        var url = $"/api/appointments/{visit.Id}";
        var prescription = new { medicationId = drug, dosage = "1", frequency = "daily", durationDays = 1 };

        await ExpectAsync(expected, clinic.Vet.SendAsync(HttpMethod.Put, $"{url}/clinical", new { complaint = "x" }));
        await ExpectAsync(expected, clinic.Vet.SendAsync(HttpMethod.Post, $"{url}/prescriptions", prescription));
        var treating = status is Status.InProgress or Status.OnHold;
        await ExpectAsync(
            treating ? HttpStatusCode.OK : HttpStatusCode.Conflict,
            clinic.Vet.SendAsync(HttpMethod.Post, $"{url}/items", new { serviceId = service, quantity = 1 }));
    }

    [Fact]
    public async Task ItemsAndPrescriptions_CanBeEditedAndAreValidated()
    {
        using var clinic = await Clinic.CreateAsync(database);
        var (service, drug) = await CatalogAsync(clinic);
        var visit = await clinic.AtAsync(Status.InProgress);
        var url = $"/api/appointments/{visit.Id}";
        var prescription = new { medicationId = drug, dosage = "1", frequency = "daily", durationDays = 1 };

        using var added = await clinic.Admin.SendAsync(HttpMethod.Post, $"{url}/items", new { serviceId = service, quantity = 1 });
        var item = Assert.Single((await Clinic.ReadAsync(added)).Items);
        using var changed = await clinic.Admin.SendAsync(HttpMethod.Put, $"{url}/items/{item.Id}", new { quantity = 3 });
        using var prescribed = await clinic.Vet.SendAsync(HttpMethod.Post, $"{url}/prescriptions", prescription);
        var id = Assert.Single((await Clinic.ReadAsync(prescribed)).Prescriptions).Id;
        using var edited = await clinic.Vet.SendAsync(
            HttpMethod.Put, $"{url}/prescriptions/{id}", prescription with { durationDays = 7 });

        Assert.Equal("Test Veterinarian", item.PerformerName); // Entered by the administrator, done by the doctor.
        Assert.Equal(30, (await Clinic.ReadAsync(changed)).Total);
        Assert.Equal(7, Assert.Single((await Clinic.ReadAsync(edited)).Prescriptions).DurationDays);
        await ExpectAsync(HttpStatusCode.BadRequest, clinic.Admin.SendAsync(HttpMethod.Put, $"{url}/items/{item.Id}", new { quantity = 0 }));
        await ExpectAsync(HttpStatusCode.BadRequest, clinic.Vet.SendAsync(HttpMethod.Post, $"{url}/prescriptions", prescription with { durationDays = 0 }));
        await ExpectAsync(HttpStatusCode.BadRequest, clinic.Vet.SendAsync(HttpMethod.Post, $"{url}/prescriptions", prescription with { dosage = " " }));
    }

    [Fact]
    public async Task Payment_IsReversedByASeparateEntry_AndTheOriginalStays()
    {
        using var clinic = await Clinic.CreateAsync(database);
        var (service, _) = await CatalogAsync(clinic);
        var visit = await clinic.AtAsync(Status.InProgress);
        var url = $"/api/appointments/{visit.Id}";
        await ExpectAsync(HttpStatusCode.OK, clinic.Vet.SendAsync(HttpMethod.Post, $"{url}/items", new { serviceId = service, quantity = 1 }));
        await ExpectAsync(HttpStatusCode.OK, clinic.MoveAsync(clinic.Vet, visit.Id, "Ready"));
        using var paid = await clinic.Admin.SendAsync(HttpMethod.Post, $"{url}/payments", new { amount = 10 });
        var original = Assert.Single((await Clinic.ReadAsync(paid)).Payments);
        var reversal = $"{url}/payments/{original.Id}/reversal";
        await ExpectAsync(HttpStatusCode.OK, clinic.MoveAsync(clinic.Admin, visit.Id, "Paid"));

        await ExpectAsync(HttpStatusCode.Conflict, clinic.Admin.SendAsync(HttpMethod.Post, reversal, new { reason = "typo" }));
        await ExpectAsync(HttpStatusCode.OK, clinic.Admin.SendAsync(HttpMethod.Post, $"{url}/rollback"));
        await ExpectAsync(HttpStatusCode.BadRequest, clinic.Admin.SendAsync(HttpMethod.Post, reversal, new { reason = " " }));
        using var reversed = await clinic.Admin.SendAsync(HttpMethod.Post, reversal, new { reason = "typo" });
        var after = await Clinic.ReadAsync(reversed);

        Assert.Equal(10, after.Balance);
        Assert.Equal(original, after.Payments[0]);
        Assert.Equal((-10m, original.Id, "typo"), (after.Payments[1].Amount, after.Payments[1].ReversesPaymentId!.Value, after.Payments[1].Reason));
        Assert.NotNull(after.Payments[1].RecordedBy);
        await ExpectAsync(HttpStatusCode.Conflict, clinic.Admin.SendAsync(HttpMethod.Post, reversal, new { reason = "again" }));
        await ExpectAsync(HttpStatusCode.Conflict, clinic.Admin.SendAsync(
            HttpMethod.Post, $"{url}/payments/{after.Payments[1].Id}/reversal", new { reason = "undo" }));
        await using var context = database.CreateContext();
        Assert.Equal(1, await context.AuditEntries.CountAsync(e => e.AppointmentId == visit.Id && e.Action == AuditEntry.PaymentReversed));
    }

    [Fact]
    public async Task ClosedAppointment_TakesACorrectionNoteAndStaysClosed()
    {
        using var clinic = await Clinic.CreateAsync(database);
        var open = await clinic.AtAsync(Status.Ready);
        var closed = await clinic.AtAsync(Status.Closed);

        await ExpectAsync(HttpStatusCode.Conflict, clinic.Admin.SendAsync(HttpMethod.Post, $"/api/appointments/{open.Id}/correction-notes", new { text = "n" }));
        using var noted = await clinic.Admin.SendAsync(HttpMethod.Post, $"/api/appointments/{closed.Id}/correction-notes", new { text = "Wrong amount" });
        var after = await Clinic.ReadAsync(noted);

        Assert.Equal(Status.Closed, after.Status);
        Assert.Equal("Wrong amount", Assert.Single(after.CorrectionNotes).Text);
    }

    [Fact]
    public async Task StartedVisit_IsCancelledOnlyWithoutClinicalRecords()
    {
        using var clinic = await Clinic.CreateAsync(database);
        var empty = await clinic.AtAsync(Status.InProgress);
        var recorded = await clinic.AtAsync(Status.InProgress);
        await ExpectAsync(HttpStatusCode.OK, clinic.Vet.SendAsync(HttpMethod.Post, $"/api/appointments/{recorded.Id}/weight", new { kilograms = 4 }));

        await ExpectAsync(HttpStatusCode.BadRequest, clinic.MoveAsync(clinic.Admin, empty.Id, "Cancelled", " "));
        await ExpectAsync(HttpStatusCode.OK, clinic.MoveAsync(clinic.Admin, empty.Id, "Cancelled", "Started by mistake"));
        await ExpectAsync(HttpStatusCode.Conflict, clinic.MoveAsync(clinic.Admin, recorded.Id, "Cancelled", "r"));
    }

    [Fact]
    public async Task Doctor_CannotBeDoubleBooked_AlsoAtTheSameMoment()
    {
        using var clinic = await Clinic.CreateAsync(database);
        var start = new DateTime(2031, 1, 1, 10, 0, 0);
        Task<HttpResponseMessage> Book(DateTime at, int minutes = 30) => clinic.Admin.SendAsync(HttpMethod.Post, "/api/appointments",
            new { petId = clinic.PetId, startsAt = at, complaint = "x", doctorId = clinic.VetId, durationMinutes = minutes });

        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Book(start)));
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        await ExpectAsync(HttpStatusCode.Conflict, Book(start.AddMinutes(29)));
        await ExpectAsync(HttpStatusCode.Conflict, Book(start.AddMinutes(-30), 31));
        await ExpectAsync(HttpStatusCode.OK, Book(start.AddMinutes(-30)));
        using var next = await Book(start.AddMinutes(30));
        var moved = await Clinic.ReadAsync(next);
        await ExpectAsync(HttpStatusCode.Conflict, clinic.Admin.SendAsync(HttpMethod.Put, $"/api/appointments/{moved.Id}",
            new { startsAt = start, complaint = "x", doctorId = clinic.VetId }));
        await ExpectAsync(HttpStatusCode.OK, clinic.Admin.Http.GetAsync("/api/appointments?date=9999-12-31"));
    }

    [Fact]
    public async Task DoctorWhoCanNoLongerTreat_CanBeReplacedDuringTreatment()
    {
        using var clinic = await Clinic.CreateAsync(database);
        using var other = await Clinic.CreateAsync(database);
        var visit = await clinic.AtAsync(Status.InProgress);
        var url = $"/api/appointments/{visit.Id}/doctor";
        await ExpectAsync(HttpStatusCode.Conflict, clinic.Admin.SendAsync(HttpMethod.Put, url, new { doctorId = other.VetId }));

        await ExpectAsync(HttpStatusCode.OK, clinic.Admin.SendAsync(HttpMethod.Post, $"/api/employees/{clinic.VetId}/deactivate"));
        var stuck = await clinic.Admin.Http.GetFromJsonAsync<AppointmentDetails>($"/api/appointments/{visit.Id}");
        using var replaced = await clinic.Admin.SendAsync(HttpMethod.Put, url, new { doctorId = other.VetId });

        Assert.False(stuck!.DoctorAvailable);
        Assert.Equal(other.VetId, (await Clinic.ReadAsync(replaced)).DoctorId);
    }

    [Fact]
    public async Task RepeatedWrongPasswords_LockTheAccountUntilReset()
    {
        var account = await database.AddAccountAsync(EmployeeRole.Veterinarian);
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var client = factory.CreateClient();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await ExpectAsync(HttpStatusCode.Unauthorized, client.SignInAsync(account.UserName, "wrong password"));
        }

        await ExpectAsync(HttpStatusCode.Unauthorized, client.SignInAsync(account.UserName, account.Password));

        using var admin = await SignedInClient.CreateAsync(factory, await database.AddAccountAsync(EmployeeRole.Administrator));
        var password = TestDatabase.NewPassword();
        await ExpectAsync(HttpStatusCode.NoContent, admin.ResetPasswordAsync(await database.EmployeeIdAsync(account), password));
        await ExpectAsync(HttpStatusCode.OK, client.SignInAsync(account.UserName, password));
    }

    [Fact]
    public async Task Medication_CanBeUpdatedAndDeactivated()
    {
        using var clinic = await Clinic.CreateAsync(database);
        var (_, drug) = await CatalogAsync(clinic);

        await ExpectAsync(HttpStatusCode.OK, clinic.Admin.SendAsync(HttpMethod.Put, $"/api/medications/{drug}",
            new { sku = $"u{drug}", name = "Changed", dosageForm = "drops", purchasePrice = 2, salePrice = 3 }));
        using var off = await clinic.Admin.SendAsync(HttpMethod.Post, $"/api/medications/{drug}/deactivate");
        var stored = await off.Content.ReadFromJsonAsync<MedicationDetails>();
        Assert.Equal(("Changed", false), (stored!.Name, stored.IsActive));
    }

    [Fact]
    public async Task ArchivedPet_TakesNoPhoto()
    {
        using var clinic = await Clinic.CreateAsync(database);
        await ExpectAsync(HttpStatusCode.OK, clinic.Admin.SendAsync(HttpMethod.Delete, $"/api/pets/{clinic.PetId}"));
        using var content = new MultipartFormDataContent
        {
            { new ByteArrayContent([0xFF, 0xD8, 0xFF, 0]), "file", "a.jpg" },
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/pets/{clinic.PetId}/photos") { Content = content };
        request.Headers.Add("X-CSRF-TOKEN", await clinic.Admin.Http.CsrfTokenAsync());

        await ExpectAsync(HttpStatusCode.Conflict, clinic.Admin.Http.SendAsync(request));
    }

    [Fact]
    public void AppointmentsPaymentsAndFiles_CannotBeDeleted()
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        var deletable = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Contains("DELETE") == true)
            .Select(e => e.RoutePattern.RawText!)
            .Where(p => !p.Contains("test-probe"));

        Assert.DoesNotContain(deletable, p => p.Contains("payments") || p.Contains("attachments") || p.Contains("photos")
            || p.TrimStart('/') == "api/appointments/{id:int}");
    }
}
