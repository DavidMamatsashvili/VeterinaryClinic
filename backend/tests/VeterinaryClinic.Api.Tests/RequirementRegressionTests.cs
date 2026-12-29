using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Application.Catalogs;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Tests.Infrastructure;
using Status = VeterinaryClinic.Api.Domain.AppointmentStatus;

namespace VeterinaryClinic.Api.Tests;

/// <summary>Requirements of TASK.md sections 4, 5 and 7 that are easy to break without noticing.</summary>
public sealed class RequirementRegressionTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private static readonly byte[] Pdf = "%PDF-1.7 result"u8.ToArray();

    [Fact]
    public async Task MedicalHistory_IsUnchangedAndReadable_AfterThePetAndOwnerAreArchived()
    {
        using var clinic = await Clinic.CreateAsync(database);
        var (service, drug) = await CatalogAsync(clinic);
        var visit = await clinic.AtAsync(Status.InProgress);
        var url = $"/api/appointments/{visit.Id}";
        await OkAsync(clinic.Vet.SendAsync(HttpMethod.Put, $"{url}/clinical",
            new { complaint = "Limping", anamnesis = "Since Monday", diagnosis = "Sprain", examinationNotes = "Rest" }));
        await OkAsync(clinic.Vet.SendAsync(HttpMethod.Post, $"{url}/weight", new { kilograms = 4.2 }));
        await OkAsync(clinic.Vet.SendAsync(HttpMethod.Post, $"{url}/prescriptions", Prescription(drug)));
        await OkAsync(clinic.Vet.SendAsync(HttpMethod.Post, $"{url}/items", new { serviceId = service, quantity = 1 }));
        using var attached = await AttachAsync(clinic.Vet, visit.Id);
        var file = Assert.Single((await Clinic.ReadAsync(attached)).Attachments);
        await OkAsync(clinic.MoveAsync(clinic.Vet, visit.Id, "Ready"));
        await OkAsync(clinic.Admin.SendAsync(HttpMethod.Post, $"{url}/payments", new { amount = 10 }));
        await OkAsync(clinic.MoveAsync(clinic.Admin, visit.Id, "Paid"));
        await OkAsync(clinic.MoveAsync(clinic.Admin, visit.Id, "Closed"));

        var pet = $"/api/pets/{clinic.PetId}";
        string[] shared = [url, $"{pet}/history", $"{pet}/weights", $"{pet}/vaccinations"];
        string[] adminOnly = [$"/api/owners/{clinic.OwnerId}/history", $"{url}/invoice"];
        var reads = shared.Select(path => (Who: clinic.Admin, Path: path))
            .Concat(adminOnly.Select(path => (Who: clinic.Admin, Path: path)))
            .Concat(shared.Select(path => (Who: clinic.Vet, Path: path)))
            .ToList();
        var before = new List<string>();
        foreach (var (who, path) in reads)
        {
            before.Add(await who.Http.GetStringAsync(path));
        }

        await OkAsync(clinic.Admin.SendAsync(HttpMethod.Delete, pet));
        await OkAsync(clinic.Admin.SendAsync(HttpMethod.Delete, $"/api/owners/{clinic.OwnerId}"));

        for (var i = 0; i < reads.Count; i++)
        {
            Assert.Equal(before[i], await reads[i].Who.Http.GetStringAsync(reads[i].Path));
        }

        foreach (var who in new[] { clinic.Admin, clinic.Vet })
        {
            Assert.Equal(Pdf, await who.Http.GetByteArrayAsync($"{url}/attachments/{file.Id}"));
        }

        // The comparison above means something only if the records were there to begin with.
        var kept = await clinic.Admin.Http.GetFromJsonAsync<AppointmentDetails>(url);
        Assert.Equal("Sprain", kept!.Diagnosis);
        Assert.Single(kept.Items);
        Assert.Single(kept.Prescriptions);
        Assert.Single(kept.Attachments);
        Assert.Single(kept.Payments);
    }

    public static TheoryData<string, Status> RecordedWork()
    {
        var cases = new TheoryData<string, Status>();
        foreach (var kind in new[]
        {
            "nothing", "anamnesis", "diagnosis", "examinationNotes", "item", "prescription", "attachment", "weight",
            "payment",
        })
        {
            // CheckIn is reached by rolling a started visit back.
            foreach (var from in new[] { Status.InProgress, Status.OnHold, Status.CheckIn })
            {
                cases.Add(kind, from);
            }
        }

        return cases;
    }

    [Theory]
    [MemberData(nameof(RecordedWork))]
    public async Task StartedVisit_CannotBeCancelled_OnceAnyWorkIsRecorded(string kind, Status from)
    {
        using var clinic = await Clinic.CreateAsync(database);
        var (service, drug) = await CatalogAsync(clinic);
        var visit = await clinic.AtAsync(Status.InProgress);
        var url = $"/api/appointments/{visit.Id}";
        switch (kind)
        {
            case "anamnesis" or "diagnosis" or "examinationNotes":
                await OkAsync(clinic.Vet.SendAsync(HttpMethod.Put, $"{url}/clinical",
                    new Dictionary<string, string> { ["complaint"] = "Limping", [kind] = "Found" }));
                break;
            case "item":
                await OkAsync(clinic.Vet.SendAsync(HttpMethod.Post, $"{url}/items", new { serviceId = service, quantity = 1 }));
                break;
            case "prescription":
                await OkAsync(clinic.Vet.SendAsync(HttpMethod.Post, $"{url}/prescriptions", Prescription(drug)));
                break;
            case "attachment":
                using (var attached = await AttachAsync(clinic.Vet, visit.Id))
                {
                    Assert.Equal(HttpStatusCode.OK, attached.StatusCode);
                }

                break;
            case "weight":
                await OkAsync(clinic.Vet.SendAsync(HttpMethod.Post, $"{url}/weight", new { kilograms = 4 }));
                break;
            case "payment":
                // Leaves only the payment and its reversal: the item that was paid for is removed again.
                using (var added = await clinic.Vet.SendAsync(
                    HttpMethod.Post, $"{url}/items", new { serviceId = service, quantity = 1 }))
                {
                    var item = Assert.Single((await Clinic.ReadAsync(added)).Items);
                    await OkAsync(clinic.MoveAsync(clinic.Vet, visit.Id, "Ready"));
                    var payment = await PayAsync(clinic, visit.Id, 10);
                    await OkAsync(clinic.Admin.SendAsync(
                        HttpMethod.Post, $"{url}/payments/{payment}/reversal", new { reason = "Wrong visit" }));
                    await OkAsync(clinic.Admin.SendAsync(HttpMethod.Post, $"{url}/rollback"));
                    await OkAsync(clinic.Admin.SendAsync(HttpMethod.Delete, $"{url}/items/{item.Id}"));
                }

                break;
        }

        if (from == Status.OnHold)
        {
            await OkAsync(clinic.MoveAsync(clinic.Vet, visit.Id, "OnHold"));
        }
        else if (from == Status.CheckIn)
        {
            await OkAsync(clinic.Admin.SendAsync(HttpMethod.Post, $"{url}/rollback"));
        }

        var audited = await AuditCountAsync(visit.Id);

        using var response = await clinic.MoveAsync(clinic.Admin, visit.Id, "Cancelled", "Started by mistake");

        var refused = kind != "nothing";
        Assert.Equal(refused ? HttpStatusCode.Conflict : HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(refused ? from : Status.Cancelled, await StatusAsync(visit.Id));
        Assert.Equal(audited + (refused ? 0 : 1), await AuditCountAsync(visit.Id));
    }

    [Fact]
    public async Task Veterinarian_SeesNoMoney_WhenPaymentsAndAReversalExist_AndCannotTouchThem()
    {
        using var clinic = await Clinic.CreateAsync(database);
        var (service, drug) = await CatalogAsync(clinic);
        var visit = await clinic.AtAsync(Status.InProgress);
        var url = $"/api/appointments/{visit.Id}";
        await OkAsync(clinic.Admin.SendAsync(HttpMethod.Post, $"{url}/items", new { serviceId = service, quantity = 1 }));
        await OkAsync(clinic.Admin.SendAsync(HttpMethod.Post, $"{url}/items", new { medicationId = drug, quantity = 2 }));
        await OkAsync(clinic.MoveAsync(clinic.Vet, visit.Id, "Ready"));
        var wrong = await PayAsync(clinic, visit.Id, 3);
        await OkAsync(clinic.Admin.SendAsync(
            HttpMethod.Post, $"{url}/payments/{wrong}/reversal", new { reason = "secret reversal reason" }));
        var payment = await PayAsync(clinic, visit.Id, 5);

        async Task AssertVeterinarianSeesNoMoneyAsync()
        {
            foreach (var path in new[]
            {
                url, "/api/appointments", $"/api/pets/{clinic.PetId}/history", $"/api/pets/{clinic.PetId}/vaccinations",
                "/api/services", "/api/medications",
            })
            {
                AssertNoMoney(await clinic.Vet.Http.GetStringAsync(path));
            }
        }

        await AssertVeterinarianSeesNoMoneyAsync();
        using var invoice = await clinic.Vet.Http.GetAsync($"{url}/invoice");
        using var pay = await clinic.Vet.SendAsync(HttpMethod.Post, $"{url}/payments", new { amount = 1 });
        using var reverse = await clinic.Vet.SendAsync(
            HttpMethod.Post, $"{url}/payments/{payment}/reversal", new { reason = "x" });
        Assert.All([invoice, pay, reverse], r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));
        foreach (var response in new[] { invoice, pay, reverse })
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain("secret reversal reason", body);
            Assert.DoesNotContain("balance", body);
        }

        // A response to the veterinarian's own change, with the payments still on the visit.
        using var clinical = await clinic.Vet.SendAsync(HttpMethod.Put, $"{url}/clinical", new { complaint = "x" });
        Assert.Equal(HttpStatusCode.OK, clinical.StatusCode);
        AssertNoMoney(await clinical.Content.ReadAsStringAsync());

        await OkAsync(clinic.Admin.SendAsync(HttpMethod.Post, $"{url}/payments", new { amount = 9 }));
        await OkAsync(clinic.MoveAsync(clinic.Admin, visit.Id, "Paid"));
        await OkAsync(clinic.MoveAsync(clinic.Admin, visit.Id, "Closed"));
        await OkAsync(clinic.Admin.SendAsync(
            HttpMethod.Post, $"{url}/correction-notes", new { text = "secret correction note" }));
        await AssertVeterinarianSeesNoMoneyAsync();

        var seen = await clinic.Admin.Http.GetFromJsonAsync<AppointmentDetails>(url);
        Assert.Equal((14m, 14m, 4), (seen!.Total!.Value, seen.Paid!.Value, seen.Payments.Count));
    }

    // The API caps payments at the balance and never lets the total fall below them, so the overpayment is
    // written straight to the database.
    [Theory]
    [InlineData(false, 0.01)]
    [InlineData(true, 10.01)]
    public async Task OverpaidAppointment_CannotBecomePaid(bool withItem, decimal stored)
    {
        using var clinic = await Clinic.CreateAsync(database);
        var (service, _) = await CatalogAsync(clinic);
        var visit = await clinic.AtAsync(Status.InProgress);
        var url = $"/api/appointments/{visit.Id}";
        if (withItem)
        {
            await OkAsync(clinic.Vet.SendAsync(HttpMethod.Post, $"{url}/items", new { serviceId = service, quantity = 1 }));
        }

        await OkAsync(clinic.MoveAsync(clinic.Vet, visit.Id, "Ready"));
        await using (var context = database.CreateContext())
        {
            context.Add(new Payment { AppointmentId = visit.Id, Amount = stored, PaidOn = new DateOnly(2026, 1, 1) });
            await context.SaveChangesAsync();
        }

        var audited = await AuditCountAsync(visit.Id);

        using var response = await clinic.MoveAsync(clinic.Admin, visit.Id, "Paid");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(Status.Ready, await StatusAsync(visit.Id));
        Assert.Equal(audited, await AuditCountAsync(visit.Id));
        var seen = await clinic.Admin.Http.GetFromJsonAsync<AppointmentDetails>(url);
        Assert.Equal(-0.01m, seen!.Balance);
    }

    [Theory]
    [InlineData(Status.InProgress)]
    [InlineData(Status.OnHold)]
    public async Task Total_CannotBeReducedBelowWhatWasPaid(Status status)
    {
        using var clinic = await Clinic.CreateAsync(database);
        var (service, _) = await CatalogAsync(clinic);
        var visit = await clinic.AtAsync(Status.InProgress);
        var url = $"/api/appointments/{visit.Id}";
        using var added = await clinic.Vet.SendAsync(HttpMethod.Post, $"{url}/items", new { serviceId = service, quantity = 3 });
        var item = $"{url}/items/{Assert.Single((await Clinic.ReadAsync(added)).Items).Id}";
        await OkAsync(clinic.MoveAsync(clinic.Vet, visit.Id, "Ready"));
        await PayAsync(clinic, visit.Id, 20);
        await OkAsync(clinic.Admin.SendAsync(HttpMethod.Post, $"{url}/rollback"));
        if (status == Status.OnHold)
        {
            await OkAsync(clinic.MoveAsync(clinic.Vet, visit.Id, "OnHold"));
        }

        var audited = await AuditCountAsync(visit.Id);

        foreach (var who in new[] { clinic.Admin, clinic.Vet })
        {
            using var lowered = await who.SendAsync(HttpMethod.Put, item, new { quantity = 1.999m });
            using var removed = await who.SendAsync(HttpMethod.Delete, item);
            Assert.Equal(HttpStatusCode.Conflict, lowered.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, removed.StatusCode);
        }

        var unchanged = await clinic.Admin.Http.GetFromJsonAsync<AppointmentDetails>(url);
        Assert.Equal((3m, 30m), (Assert.Single(unchanged!.Items).Quantity, unchanged.Total!.Value));
        Assert.Equal(audited, await AuditCountAsync(visit.Id));

        // Down to exactly what was paid is allowed.
        using var toPaid = await clinic.Admin.SendAsync(HttpMethod.Put, item, new { quantity = 2 });
        Assert.Equal(0, (await Clinic.ReadAsync(toPaid)).Balance);
    }

    [Theory]
    [InlineData(Status.Booking, false)]
    [InlineData(Status.CheckIn, true)]
    [InlineData(Status.InProgress, true)]
    [InlineData(Status.OnHold, true)]
    [InlineData(Status.Ready, true)]
    [InlineData(Status.Paid, true)]
    [InlineData(Status.Closed, false)]
    [InlineData(Status.Cancelled, false)]
    public async Task VisitWeightAndAttachments_AreAccepted_OnlyFromCheckInUntilClosedOrCancelled(
        Status status, bool accepted)
    {
        using var clinic = await Clinic.CreateAsync(database);
        var visit = status == Status.Cancelled ? await clinic.BookAsync() : await clinic.AtAsync(status);
        if (status == Status.Cancelled)
        {
            await OkAsync(clinic.MoveAsync(clinic.Admin, visit.Id, "Cancelled", "r"));
        }

        using var weighed = await clinic.Vet.SendAsync(
            HttpMethod.Post, $"/api/appointments/{visit.Id}/weight", new { kilograms = 4 });
        using var byVet = await AttachAsync(clinic.Vet, visit.Id);
        using var byAdmin = await AttachAsync(clinic.Admin, visit.Id);

        var expected = accepted ? HttpStatusCode.OK : HttpStatusCode.Conflict;
        Assert.All([weighed, byVet, byAdmin], r => Assert.Equal(expected, r.StatusCode));
        await using var context = database.CreateContext();
        Assert.Equal(accepted ? 1 : 0, await context.PetWeights.CountAsync(w => w.AppointmentId == visit.Id));
        Assert.Equal(accepted ? 2 : 0, await context.Attachments.CountAsync(a => a.AppointmentId == visit.Id));
    }

    // Every edge of the diagram, taken by the role that does not own it.
    [Theory]
    [InlineData(Status.Booking, Status.CheckIn, EmployeeRole.Veterinarian)]
    [InlineData(Status.Booking, Status.Cancelled, EmployeeRole.Veterinarian)]
    [InlineData(Status.CheckIn, Status.InProgress, EmployeeRole.Administrator)]
    [InlineData(Status.CheckIn, Status.Cancelled, EmployeeRole.Veterinarian)]
    [InlineData(Status.InProgress, Status.OnHold, EmployeeRole.Administrator)]
    [InlineData(Status.InProgress, Status.Ready, EmployeeRole.Administrator)]
    [InlineData(Status.InProgress, Status.Cancelled, EmployeeRole.Veterinarian)]
    [InlineData(Status.OnHold, Status.InProgress, EmployeeRole.Administrator)]
    [InlineData(Status.OnHold, Status.Cancelled, EmployeeRole.Veterinarian)]
    [InlineData(Status.Ready, Status.Paid, EmployeeRole.Veterinarian)]
    [InlineData(Status.Paid, Status.Closed, EmployeeRole.Veterinarian)]
    public async Task EveryTransition_RefusesTheWrongRole(Status from, Status to, EmployeeRole wrong)
    {
        using var clinic = await Clinic.CreateAsync(database);
        var visit = await clinic.AtAsync(from);
        Assert.Equal(from, visit.Status);
        var audited = await AuditCountAsync(visit.Id);

        using var response = await clinic.MoveAsync(
            wrong == EmployeeRole.Administrator ? clinic.Admin : clinic.Vet, visit.Id, to.ToString(), "reason");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(from, await StatusAsync(visit.Id));
        Assert.Equal(audited, await AuditCountAsync(visit.Id));
    }

    [Theory]
    [InlineData(Status.CheckIn, Status.InProgress)]
    [InlineData(Status.InProgress, Status.OnHold)]
    [InlineData(Status.InProgress, Status.Ready)]
    [InlineData(Status.OnHold, Status.InProgress)]
    public async Task EveryVeterinarianTransition_RefusesAnUnassignedVeterinarian(Status from, Status to)
    {
        using var clinic = await Clinic.CreateAsync(database);
        using var other = await Clinic.CreateAsync(database);
        var visit = await clinic.AtAsync(from);
        var audited = await AuditCountAsync(visit.Id);

        using var response = await clinic.MoveAsync(other.Vet, visit.Id, to.ToString());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(from, await StatusAsync(visit.Id));
        Assert.Equal(audited, await AuditCountAsync(visit.Id));
    }

    private static async Task<(int Service, int Drug)> CatalogAsync(Clinic clinic)
    {
        var code = Guid.NewGuid().ToString("N")[..20];
        using var service = await clinic.Admin.SendAsync(HttpMethod.Post, "/api/services",
            new { code, name = "Vaccine", durationMinutes = 20, price = 10, isVaccination = true });
        using var drug = await clinic.Admin.SendAsync(HttpMethod.Post, "/api/medications",
            new { sku = code, name = "Drug", dosageForm = "tablet", purchasePrice = 1, salePrice = 2 });
        return ((await service.Content.ReadFromJsonAsync<ServiceDetails>())!.Id,
            (await drug.Content.ReadFromJsonAsync<MedicationDetails>())!.Id);
    }

    private static object Prescription(int drug) =>
        new { medicationId = drug, dosage = "1", frequency = "daily", durationDays = 1 };

    private static async Task OkAsync(Task<HttpResponseMessage> request)
    {
        using var response = await request;
        Assert.True(response.IsSuccessStatusCode, $"{response.RequestMessage!.RequestUri}: {response.StatusCode}");
    }

    private static async Task<int> PayAsync(Clinic clinic, int appointmentId, decimal amount)
    {
        using var response = await clinic.Admin.SendAsync(
            HttpMethod.Post, $"/api/appointments/{appointmentId}/payments", new { amount });
        return (await Clinic.ReadAsync(response)).Payments[^1].Id;
    }

    private static async Task<HttpResponseMessage> AttachAsync(SignedInClient who, int appointmentId)
    {
        using var content = new MultipartFormDataContent { { new ByteArrayContent(Pdf), "file", "result.pdf" } };
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/appointments/{appointmentId}/attachments")
        {
            Content = content,
        };
        request.Headers.Add("X-CSRF-TOKEN", await who.Http.CsrfTokenAsync());
        return await who.Http.SendAsync(request);
    }

    // Every money property is null, and there are no payments or correction notes.
    private static void AssertNoMoney(string body)
    {
        Assert.DoesNotContain("secret", body);
        using var json = JsonDocument.Parse(body);
        Check(json.RootElement);

        static void Check(JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in element.EnumerateArray())
                {
                    Check(item);
                }
            }
            else if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in element.EnumerateObject())
                {
                    if (property.Name is "price" or "purchasePrice" or "salePrice" or "unitPrice" or "amount"
                        or "total" or "paid" or "balance")
                    {
                        Assert.True(property.Value.ValueKind == JsonValueKind.Null, property.Name);
                    }
                    else if (property.Name is "payments" or "correctionNotes")
                    {
                        Assert.Equal(0, property.Value.GetArrayLength());
                    }
                    else
                    {
                        Check(property.Value);
                    }
                }
            }
        }
    }

    private async Task<Status> StatusAsync(int id)
    {
        await using var context = database.CreateContext();
        return (await context.Appointments.SingleAsync(a => a.Id == id)).Status;
    }

    private async Task<int> AuditCountAsync(int id)
    {
        await using var context = database.CreateContext();
        return await context.AuditEntries.CountAsync(e => e.AppointmentId == id);
    }
}
