using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Lunaris.Api.Common;

internal static class DbErrors
{
    // 2601: duplicate key in unique index, 2627: unique constraint violation.
    public static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
