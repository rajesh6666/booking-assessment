using System.Globalization;
using MeetingRooms.Api.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MeetingRooms.Api.Bookings;

public static class Endpoints
{
    public static void MapBookingApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/rooms", async (AppDbContext db) =>
            await db.Rooms.OrderBy(r => r.Id).Select(r => RoomDto.From(r)).ToListAsync());

        api.MapGet("/bookings", ListBookings);
        api.MapGet("/bookings/{id:long}", GetBooking);
        api.MapPost("/bookings", CreateBooking);
        api.MapPost("/bookings/{id:long}/cancel", CancelBooking);
    }

    private static async Task<IResult> ListBookings(
        AppDbContext db, string? date, int? roomId, bool includeCancelled = false)
    {
        DateOnly day;
        if (date is null)
            day = DateOnly.FromDateTime(DateTime.UtcNow);
        else if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day))
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["date"] = ["Date must be in yyyy-MM-dd format."],
            });

        var from = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var to = from.AddDays(1);

        var query = db.Bookings.AsNoTracking().Where(b => b.StartUtc >= from && b.StartUtc < to);
        if (roomId is not null)
            query = query.Where(b => b.RoomId == roomId);
        if (!includeCancelled)
            query = query.Where(b => b.CancelledAtUtc == null);

        var bookings = await query.OrderBy(b => b.RoomId).ThenBy(b => b.StartUtc).ToListAsync();
        return Results.Ok(bookings.Select(BookingDto.From));
    }

    private static async Task<IResult> GetBooking(AppDbContext db, long id)
    {
        var booking = await db.Bookings.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id);
        return booking is null ? NotFound(id) : Results.Ok(BookingDto.From(booking));
    }

    private static async Task<IResult> CreateBooking(AppDbContext db, CreateBookingRequest request)
    {
        var (valid, errors) = BookingValidator.Validate(request);
        if (valid is null)
            return Results.ValidationProblem(errors);

        if (!await db.Rooms.AnyAsync(r => r.Id == valid.RoomId))
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["roomId"] = [$"Room {valid.RoomId} does not exist."],
            });

        for (var attempt = 1; ; attempt++)
        {
            var booking = new Booking
            {
                RoomId = valid.RoomId,
                BookerName = valid.BookerName,
                StartUtc = valid.StartUtc,
                EndUtc = valid.EndUtc,
                CreatedAtUtc = DateTime.UtcNow,
            };
            db.Bookings.Add(booking);

            try
            {
                await db.SaveChangesAsync();
                return Results.Created($"/api/bookings/{booking.Id}", BookingDto.From(booking));
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.ExclusionViolation,
                ConstraintName: AppDbContext.NoOverlapConstraint,
            })
            {
                db.ChangeTracker.Clear();
                return await Conflict(db, valid);
            }
            // Two inserts racing on the same exclusion constraint can each wait on the other's
            // uncommitted row; Postgres then aborts one with a deadlock instead of 23P01.
            // Retrying lets the loser see the winner's committed row and get a proper conflict.
            catch (DbUpdateException ex) when (attempt < MaxInsertAttempts && ex.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.DeadlockDetected,
            })
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    private const int MaxInsertAttempts = 3;

    private static async Task<IResult> CancelBooking(AppDbContext db, long id)
    {
        var updated = await db.Bookings
            .Where(b => b.Id == id && b.CancelledAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.CancelledAtUtc, DateTime.UtcNow));

        var booking = await db.Bookings.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id);
        if (booking is null)
            return NotFound(id);
        if (updated == 0)
            return Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Booking already cancelled",
                detail: $"Booking {id} was already cancelled.");

        return Results.Ok(BookingDto.From(booking));
    }

    private static async Task<IResult> Conflict(AppDbContext db, ValidBooking requested)
    {
        var room = await db.Rooms.AsNoTracking().FirstAsync(r => r.Id == requested.RoomId);
        var conflicts = await db.Bookings.AsNoTracking()
            .Where(b => b.RoomId == requested.RoomId
                        && b.CancelledAtUtc == null
                        && b.StartUtc < requested.EndUtc
                        && b.EndUtc > requested.StartUtc)
            .OrderBy(b => b.StartUtc)
            .ToListAsync();

        var detail = conflicts.Count == 0
            ? $"{room.Name} is already booked during the requested time."
            : $"{room.Name} is already booked " + string.Join(", ", conflicts.Select(c =>
                $"from {c.StartUtc:HH:mm} to {c.EndUtc:HH:mm} UTC by {c.BookerName}")) + ".";

        return Results.Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: "Room already booked",
            detail: detail,
            extensions: new Dictionary<string, object?>
            {
                ["conflicts"] = conflicts.Select(BookingDto.From).ToList(),
            });
    }

    private static IResult NotFound(long id) => Results.Problem(
        statusCode: StatusCodes.Status404NotFound,
        title: "Booking not found",
        detail: $"Booking {id} does not exist.");
}
