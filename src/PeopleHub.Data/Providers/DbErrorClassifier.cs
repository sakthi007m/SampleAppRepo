using Microsoft.Data.SqlClient;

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

/// <summary>Classifies SQL Server database exceptions (unwrapping EF and inner exceptions).</summary>
public static class DbErrorClassifier
{
    public static DbErrorKind Classify(Exception? exception)
    {
        Exception? current = exception;
        for (int depth = 0; current is not null && depth < 10; depth++, current = current.InnerException)
        {
            if (current is SqlException sql)
            {
                DbErrorKind kind = ClassifySqlServer(sql.Number);
                if (kind != DbErrorKind.Other)
                {
                    return kind;
                }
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
            if (current is SqlException sql
                && ClassifySqlServer(sql.Number) == DbErrorKind.UniqueViolation
                && current.Message.Contains(constraintName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    public static DbErrorKind ClassifySqlServer(int number) => number switch
    {
        1205 or 1222 or 3960 or 3961 => DbErrorKind.Retryable,
        2601 or 2627 => DbErrorKind.UniqueViolation,
        547 => DbErrorKind.ForeignKeyOrCheckViolation,
        _ => DbErrorKind.Other,
    };
}
