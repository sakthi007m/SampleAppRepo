using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace PeopleHub.Data.Providers;

public enum DbErrorKind
{
    Other = 0,
    /// <summary>Serialization failure or deadlock; the whole transaction can be retried.</summary>
    Retryable,
    UniqueViolation,
    ForeignKeyViolation,
    CheckViolation,
    /// <summary>SQL Server error 547: FK or CHECK violation (indistinguishable by number).</summary>
    ForeignKeyOrCheckViolation,
}

/// <summary>Classifies provider-specific database exceptions (unwrapping EF and inner exceptions).</summary>
public static class DbErrorClassifier
{
    public static DbErrorKind Classify(Exception? exception)
    {
        Exception? current = exception;
        for (int depth = 0; current is not null && depth < 10; depth++, current = current.InnerException)
        {
            DbErrorKind kind = current switch
            {
                PostgresException pg => ClassifyPostgres(pg.SqlState),
                SqlException sql => ClassifySqlServer(sql.Number),
                _ => DbErrorKind.Other,
            };
            if (kind != DbErrorKind.Other)
            {
                return kind;
            }
        }
        return DbErrorKind.Other;
    }

    public static bool IsRetryable(Exception? exception) => Classify(exception) == DbErrorKind.Retryable;

    public static bool IsUniqueViolation(Exception? exception) => Classify(exception) == DbErrorKind.UniqueViolation;

    /// <summary>True when the exception is a unique violation whose message/constraint names <paramref name="constraintName"/>.</summary>
    public static bool IsUniqueViolationOf(Exception? exception, string constraintName)
    {
        ArgumentException.ThrowIfNullOrEmpty(constraintName);
        Exception? current = exception;
        for (int depth = 0; current is not null && depth < 10; depth++, current = current.InnerException)
        {
            DbErrorKind kind = current switch
            {
                PostgresException pg => ClassifyPostgres(pg.SqlState),
                SqlException sql => ClassifySqlServer(sql.Number),
                _ => DbErrorKind.Other,
            };
            if (kind != DbErrorKind.UniqueViolation)
            {
                continue;
            }
            string? pgConstraint = (current as PostgresException)?.ConstraintName;
            if (string.Equals(pgConstraint, constraintName, StringComparison.OrdinalIgnoreCase)
                || current.Message.Contains(constraintName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    public static DbErrorKind ClassifyPostgres(string? sqlState) => sqlState switch
    {
        "40001" or "40P01" => DbErrorKind.Retryable,
        "23505" => DbErrorKind.UniqueViolation,
        "23503" => DbErrorKind.ForeignKeyViolation,
        "23514" => DbErrorKind.CheckViolation,
        _ => DbErrorKind.Other,
    };

    public static DbErrorKind ClassifySqlServer(int number) => number switch
    {
        1205 or 1222 or 3960 or 3961 => DbErrorKind.Retryable,
        2601 or 2627 => DbErrorKind.UniqueViolation,
        547 => DbErrorKind.ForeignKeyOrCheckViolation,
        _ => DbErrorKind.Other,
    };
}
