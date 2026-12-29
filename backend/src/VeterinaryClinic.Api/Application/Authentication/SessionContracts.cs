using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Application.Authentication;

/// <summary>Who a valid session belongs to, read from the database on each request.</summary>
public sealed record SessionUser(int AccountId, int EmployeeId, string UserName, string FullName, EmployeeRole Role);

public sealed record SignInResult(Guid SessionId, SessionUser User);
