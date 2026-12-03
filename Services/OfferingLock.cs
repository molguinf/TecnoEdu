using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TecnoEdu.Data;

namespace TecnoEdu.Services;

public static class OfferingLock
{
    // Call inside a database transaction before changing an offering or its reservations.
    public static async Task<bool> AcquireAsync(
        TecnoEduDbContext db, int offeringId, CancellationToken ct = default)
    {
        var result = new SqlParameter("@lockResult", SqlDbType.Int)
        {
            Direction = ParameterDirection.Output
        };

        var resource = new SqlParameter("@lockResource", SqlDbType.NVarChar, 255)
        {
            Value = $"TecnoEdu:Offering:{offeringId}"
        };

        await db.Database.ExecuteSqlRawAsync(
            "EXEC @lockResult = sys.sp_getapplock " +
            "@Resource = @lockResource, @LockMode = 'Exclusive', " +
            "@LockOwner = 'Transaction', @LockTimeout = 10000",
            new object[] { result, resource }, ct);

        return result.Value is not null && result.Value is not DBNull &&
            Convert.ToInt32(result.Value) >= 0;
    }
}
