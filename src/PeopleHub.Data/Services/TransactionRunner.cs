using System.Data;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Providers;

namespace PeopleHub.Data.Services;

/// <summary>
/// Runs a unit of work inside an explicit transaction. On <see cref="DbUpdateConcurrencyException"/> the
/// transaction is rolled back, the change tracker is cleared (so data is reloaded) and the whole unit is retried.
/// </summary>
internal static class TransactionRunner
{
    public const int MaxAttempts = 5;

    public static async Task<T> ExecuteAsync<T>(
        PeopleHubDbContext db,
        string operation,
        IsolationLevel isolationLevel,
        Func<CancellationToken, Task<T>> work,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(work);

        for (int attempt = 1; ; attempt++)
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(isolationLevel, cancellationToken);
            try
            {
                T result = await work(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return result;
            }
            catch (Exception ex) when (ex is DbUpdateConcurrencyException || DbErrorClassifier.IsRetryable(ex))
            {
                await TryRollbackAsync(transaction);
                db.ChangeTracker.Clear();
                if (attempt >= MaxAttempts)
                {
                    throw new ConcurrencyRetryExhaustedException(operation, attempt, ex);
                }
                await Task.Delay(TimeSpan.FromMilliseconds(10 * attempt), cancellationToken);
            }
            catch
            {
                await TryRollbackAsync(transaction);
                db.ChangeTracker.Clear();
                throw;
            }
        }
    }

    // After a failed commit the transaction may already be gone; rollback must not mask the original error.
    private static async Task TryRollbackAsync(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction)
    {
        try
        {
            await transaction.RollbackAsync(CancellationToken.None);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Data.Common.DbException)
        {
            // Transaction already completed/aborted by the server; nothing left to roll back.
        }
    }
}
