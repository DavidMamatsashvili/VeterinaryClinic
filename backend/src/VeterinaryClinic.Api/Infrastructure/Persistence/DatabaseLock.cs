using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace VeterinaryClinic.Api.Infrastructure.Persistence;

/// <summary>A named SQL Server application lock held until the current transaction ends.</summary>
public static class DatabaseLock
{
    /// <returns>False when someone else holds the lock for too long.</returns>
    public static async Task<bool> TryAcquireAsync(
        ClinicDbContext database, string name, CancellationToken cancellationToken)
    {
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException($"The lock {name} needs a transaction, which releases it.");
        }

        var result = new SqlParameter("@result", SqlDbType.Int) { Direction = ParameterDirection.Output };
        try
        {
            await database.Database.ExecuteSqlRawAsync(
                "EXEC @result = sp_getapplock @Resource = @resource, @LockMode = N'Exclusive', @LockOwner = N'Transaction'",
                [result, new SqlParameter("@resource", name)],
                cancellationToken);
        }
        // The client's command timeout: the wait for the lock lasted longer than a command may.
        catch (SqlException e) when (e.Number == -2)
        {
            return false;
        }

        // sp_getapplock raises no error when it refuses. 0 and 1 mean granted; -1, -2 and -3 mean that
        // someone else stood in the way (timed out, cancelled, deadlock victim).
        return result.Value switch
        {
            int and >= 0 => true,
            int and >= -3 => false,
            _ => throw new InvalidOperationException(
                $"The lock {name} could not be requested (sp_getapplock returned {result.Value})."),
        };
    }
}
