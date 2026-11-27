using Microsoft.EntityFrameworkCore;

namespace MeetingRooms.Api.Data;

public static class SampleData
{
    public static async Task SeedBookingsAsync(AppDbContext db)
    {
        if (await db.Bookings.AnyAsync())
            return;

        var today = DateTime.UtcNow.Date;
        DateTime At(int hour, int minute = 0) => today.AddHours(hour).AddMinutes(minute);

        db.Bookings.AddRange(
            new Booking { RoomId = 1, BookerName = "Alice", StartUtc = At(9), EndUtc = At(10), CreatedAtUtc = DateTime.UtcNow },
            new Booking { RoomId = 1, BookerName = "Bob", StartUtc = At(10), EndUtc = At(11), CreatedAtUtc = DateTime.UtcNow },
            new Booking { RoomId = 2, BookerName = "Carol", StartUtc = At(10), EndUtc = At(11, 30), CreatedAtUtc = DateTime.UtcNow },
            new Booking { RoomId = 3, BookerName = "Dan", StartUtc = At(14), EndUtc = At(15), CreatedAtUtc = DateTime.UtcNow });

        await db.SaveChangesAsync();
    }
}
