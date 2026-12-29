using Microsoft.EntityFrameworkCore;
using VeterinaryClinic.Api.Application.Interfaces.Repositories;
using VeterinaryClinic.Api.Application.Owners;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Infrastructure.Persistence;

namespace VeterinaryClinic.Api.Infrastructure.Repositories;

public sealed class OwnerRepository(ClinicDbContext database) : IOwnerRepository
{
    public async Task<IReadOnlyList<OwnerDetails>> ListDetailsAsync(
        bool archived, CancellationToken cancellationToken) =>
        await Details(database.Owners
                .Where(o => o.ArchivedAt != null == archived)
                .OrderBy(o => o.FullName)
                .ThenBy(o => o.Id))
            .ToListAsync(cancellationToken);

    public Task<OwnerDetails?> FindDetailsAsync(int id, CancellationToken cancellationToken) =>
        Details(database.Owners.Where(o => o.Id == id)).SingleOrDefaultAsync(cancellationToken);

    public Task<Owner?> FindAsync(int id, CancellationToken cancellationToken) =>
        database.Owners.SingleOrDefaultAsync(o => o.Id == id, cancellationToken);

    public void Add(Owner owner) => database.Owners.Add(owner);

    public async Task<IReadOnlyList<OwnerDetails>> SearchAsync(
        string term, int limit, CancellationToken cancellationToken)
    {
        // A term without letters, such as "555 01", may also be a phone number.
        var digits = string.Concat(term.Where(char.IsAsciiDigit));
        var phone = digits.Length > 0 && !term.Any(char.IsLetter) ? digits : null;

        return await Details(database.Owners
                .Where(o => o.ArchivedAt == null
                    && (o.FullName.Contains(term)
                        || (phone != null && o.Phone.Replace(" ", "").Replace("-", "").Replace("(", "")
                            .Replace(")", "").Replace(".", "").Replace("+", "").Contains(phone))))
                .OrderBy(o => o.FullName)
                .ThenBy(o => o.Id)
                .Take(limit))
            .ToListAsync(cancellationToken);
    }

    private static IQueryable<OwnerDetails> Details(IQueryable<Owner> owners) =>
        owners.Select(o => new OwnerDetails(o.Id, o.FullName, o.Phone, o.Email, o.ArchivedAt));
}
