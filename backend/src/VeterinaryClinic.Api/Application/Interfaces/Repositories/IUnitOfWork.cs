namespace VeterinaryClinic.Api.Application.Interfaces.Repositories;

/// <summary>Saves the changes made through the repositories of one request.</summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>Saves, unless one of the new values has to be unique and is already taken.</summary>
    /// <returns>False when nothing was saved for that reason; the pending changes are then discarded.</returns>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>Starts a transaction. Disposing it without committing rolls everything back.</summary>
    Task<ITransaction> BeginTransactionAsync(CancellationToken cancellationToken);
}

public interface ITransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}
