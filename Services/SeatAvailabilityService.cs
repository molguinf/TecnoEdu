using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TecnoEdu.Data;
using TecnoEdu.Models.Entities;

namespace TecnoEdu.Services;

public class SeatAvailabilityService : ISeatAvailabilityService
{
    private readonly TecnoEduDbContext _db;

    public SeatAvailabilityService(TecnoEduDbContext db) => _db = db;

    public async Task<int?> GetAvailableSeatsAsync(int offeringId, CancellationToken ct = default)
    {
        var offering = await _db.CourseOfferings.AsNoTracking()
            .Where(o => o.OfferingId == offeringId)
            .Select(o => new { o.TotalCapacity, o.Status })
            .SingleOrDefaultAsync(ct);

        if (offering is null || offering.Status != "Open") return null;

        var confirmedCount = await _db.Reservations.AsNoTracking().CountAsync(
            r => r.OfferingId == offeringId && r.Status == "Confirmed", ct);
        return Math.Max(0, offering.TotalCapacity - confirmedCount);
    }

    public async Task<ReservationResult> ReserveAsync(int offeringId, string userId,
        CancellationToken ct = default)
    {
        if (offeringId <= 0 || string.IsNullOrWhiteSpace(userId))
            return new(false, "Invalid offering or user.");

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        // The exclusive offering lock serializes requests across application instances.
        if (!await LockOfferingAsync(offeringId, ct))
            return new(false, "The offering is busy. Please try again.");

        var offering = await _db.CourseOfferings.AsNoTracking()
            .Where(o => o.OfferingId == offeringId)
            .Select(o => new { o.OfferingId, o.TotalCapacity, o.Status })
            .SingleOrDefaultAsync(ct);

        if (offering is null || offering.Status != "Open")
            return new(false, "This offering is not open for reservations.");

        if (await _db.Reservations.AnyAsync(r =>
            r.OfferingId == offeringId && r.UserId == userId &&
            (r.Status == "Pending" || r.Status == "Confirmed"), ct))
            return new(false, "You already have an active reservation for this offering.");

        var confirmedCount = await _db.Reservations.CountAsync(
            r => r.OfferingId == offeringId && r.Status == "Confirmed", ct);
        if (confirmedCount >= offering.TotalCapacity)
            return new(false, "No seats are currently available.");

        var reservation = new Reservation
        {
            OfferingId = offeringId,
            UserId = userId,
            RequestedAt = DateTime.UtcNow,
            Status = "Pending"
        };
        _db.Reservations.Add(reservation);

        try
        {
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new(true, "Reservation request submitted successfully. Your reservation is pending institute approval.", reservation.ReservationId);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            await tx.RollbackAsync(ct);
            return new(false, "You already have an active reservation for this offering.");
        }
    }

    public async Task<ReservationResult> CancelAsync(int reservationId, string userId,
        CancellationToken ct = default)
    {
        if (reservationId <= 0 || string.IsNullOrWhiteSpace(userId))
            return new(false, "Invalid reservation or user.");

        var reservationReference = await _db.Reservations.AsNoTracking()
            .Where(r => r.ReservationId == reservationId && r.UserId == userId)
            .Select(r => new { r.OfferingId })
            .SingleOrDefaultAsync(ct);
        if (reservationReference is null)
            return new(false, "No reservation was found for this user.");

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        if (!await LockOfferingAsync(reservationReference.OfferingId, ct))
            return new(false, "The offering is busy. Please try again.");

        var reservation = await _db.Reservations.SingleOrDefaultAsync(r =>
            r.ReservationId == reservationId && r.UserId == userId, ct);

        if (reservation is null || (reservation.Status != "Pending" && reservation.Status != "Confirmed"))
            return new(false, "This reservation is no longer active and cannot be cancelled.");

        reservation.Status = "Cancelled";
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(true, "Reservation cancelled successfully.", reservation.ReservationId);
    }

    public Task<ReservationResult> ApproveAsync(
        int reservationId, string ownerUserId, CancellationToken ct = default)
        => DecideAsync(reservationId, ownerUserId, true, ct);

    public Task<ReservationResult> RejectAsync(
        int reservationId, string ownerUserId, CancellationToken ct = default)
        => DecideAsync(reservationId, ownerUserId, false, ct);

    private async Task<ReservationResult> DecideAsync(
        int reservationId,
        string ownerUserId,
        bool approve,
        CancellationToken ct)
    {
        if (reservationId <= 0 || string.IsNullOrWhiteSpace(ownerUserId))
            return new(false, "Invalid reservation or user.");

        var reference = await _db.Reservations.AsNoTracking()
            .Where(r => r.ReservationId == reservationId)
            .Select(r => new { r.OfferingId })
            .SingleOrDefaultAsync(ct);

        if (reference is null)
            return new(false, "The reservation does not exist.");

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        if (!await LockOfferingAsync(reference.OfferingId, ct))
            return new(false, "The offering is busy. Please try again.");

        var offering = await _db.CourseOfferings.AsNoTracking()
            .Where(o => o.OfferingId == reference.OfferingId)
            .Select(o => new
            {
                o.TotalCapacity,
                o.Status,
                o.Course.InstituteId
            })
            .SingleOrDefaultAsync(ct);

        if (offering is null)
            return new(false, "The offering does not exist.");

        var isOwner = await _db.InstituteUsers.AsNoTracking()
            .AnyAsync(i =>
                i.InstituteId == offering.InstituteId &&
                i.UserId == ownerUserId &&
                i.IsActive &&
                i.InternalRole == "Owner", ct);

        if (!isOwner)
            return new(false, "You do not have permission to manage this reservation.");

        var reservation = await _db.Reservations
            .SingleOrDefaultAsync(r => r.ReservationId == reservationId, ct);

        if (reservation is null || reservation.Status != "Pending")
            return new(false, "This reservation has already been processed or cancelled.");

        if (approve)
        {
            if (offering.Status != "Open")
                return new(false, "The offering is not open.");

            var confirmedCount = await _db.Reservations.CountAsync(
                r => r.OfferingId == reference.OfferingId &&
                     r.Status == "Confirmed", ct);

            if (confirmedCount >= offering.TotalCapacity)
                return new(false, "No seats are available to approve this reservation.");
        }

        reservation.Status = approve ? "Confirmed" : "Rejected";

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return new(
            true,
            approve ? "Reservation approved successfully." :
                      "Reservation rejected successfully.",
            reservation.ReservationId);
    }
    private async Task<bool> LockOfferingAsync(int offeringId, CancellationToken ct)
    {
        // SQL Server sp_getapplock requires an open transaction with LockOwner=Transaction.
        // Result >= 0: lock acquired; negative: timeout/error/deadlock.
        var lockResult = new SqlParameter("@lockResult", SqlDbType.Int)
        {
            Direction = ParameterDirection.Output
        };
        var lockResource = new SqlParameter("@lockResource", SqlDbType.NVarChar, 255)
        {
            Value = $"TecnoEdu:Offering:{offeringId}"
        };

        await _db.Database.ExecuteSqlRawAsync(
            "EXEC @lockResult = sys.sp_getapplock " +
            "@Resource = @lockResource, @LockMode = 'Exclusive', " +
            "@LockOwner = 'Transaction', @LockTimeout = 10000",
            new object[] { lockResult, lockResource }, ct);

        return lockResult.Value is not DBNull &&
            lockResult.Value is not null && Convert.ToInt32(lockResult.Value) >= 0;
    }
}
