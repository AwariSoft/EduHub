using Microsoft.Data.SqlClient;

namespace EduHub.Services.Common;

/// <summary>Recognises SQL Server unique-constraint violations so only those are converted to conflicts.</summary>
public static class SqlErrors
{
    // 2601: unique index violation. 2627: unique constraint violation.
    public static bool IsUniqueNumber(int number) => number is 2601 or 2627;

    /// <summary>True only when the exception chain contains a SQL Server unique violation. Other database failures are not matched.</summary>
    public static bool IsUniqueViolation(Exception ex)
    {
        for (Exception? current = ex; current is not null; current = current.InnerException)
        {
            if (current is SqlException sql && IsUniqueNumber(sql.Number))
                return true;
        }
        return false;
    }
}
