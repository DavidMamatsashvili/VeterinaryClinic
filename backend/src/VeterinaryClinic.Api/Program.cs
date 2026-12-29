using Microsoft.EntityFrameworkCore;
using VeterinaryClinic.Api.Application.Files;
using VeterinaryClinic.Api.Application.Interfaces.Repositories;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Application.Services;
using VeterinaryClinic.Api.Infrastructure.Persistence;
using VeterinaryClinic.Api.Infrastructure.Repositories;
using VeterinaryClinic.Api.Presentation.Security;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Connection string 'DefaultConnection' is not configured. Set ConnectionStrings:DefaultConnection " +
        "with user secrets or the ConnectionStrings__DefaultConnection environment variable.");
}

builder.Services.AddControllers();
builder.Services.AddDbContext<ClinicDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddHealthChecks().AddDbContextCheck<ClinicDbContext>();
builder.AddClinicSecurity();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<IDatabaseReadiness, DatabaseReadiness>();
builder.Services.AddScoped<IEmployeeRepository, EmployeeRepository>();
builder.Services.AddScoped<IUserAccountRepository, UserAccountRepository>();
builder.Services.AddScoped<IUserSessionRepository, UserSessionRepository>();
builder.Services.AddScoped<IEmployeeService, EmployeeService>();
builder.Services.AddScoped<IOwnerRepository, OwnerRepository>();
builder.Services.AddScoped<IOwnerService, OwnerService>();
builder.Services.AddScoped<IPetRepository, PetRepository>();
builder.Services.AddScoped<IPetService, PetService>();
builder.Services.AddScoped<ISearchService, SearchService>();
builder.Services.AddScoped<IAppointmentRepository, AppointmentRepository>();
builder.Services.AddScoped<IAppointmentService, AppointmentService>();
builder.Services.AddScoped<IAppointmentStateService, AppointmentStateService>();
builder.Services.AddScoped<IVisitRecordService, VisitRecordService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.Configure<StorageSettings>(builder.Configuration.GetSection(StorageSettings.SectionName));
builder.Services.AddScoped<IFileStorage, FileStorage>();
builder.Services.AddScoped<IFileService, FileService>();
builder.Services.AddScoped<ICatalogRepository, CatalogRepository>();
builder.Services.AddScoped<ICatalogService, CatalogService>();

var app = builder.Build();

// Local development runs over plain HTTP behind the Vite dev server.
if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<CsrfProtectionMiddleware>();

app.MapControllers();

// Anonymous by design: it reports only Healthy or Unhealthy, never connection details. It skips
// authentication, so that a session cookie cannot make it depend on reading the session table.
app.MapHealthChecks("/api/health").AllowAnonymous().ShortCircuit();

app.Run();
