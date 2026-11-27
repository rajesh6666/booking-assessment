using MeetingRooms.Api.Data;

namespace MeetingRooms.Api.Bookings;

public record RoomDto(int Id, string Name, int Capacity)
{
    public static RoomDto From(Room r) => new(r.Id, r.Name, r.Capacity);
}

public record BookingDto(
    long Id,
    int RoomId,
    string BookerName,
    DateTime StartUtc,
    DateTime EndUtc,
    DateTime CreatedAtUtc,
    DateTime? CancelledAtUtc)
{
    public static BookingDto From(Booking b) =>
        new(b.Id, b.RoomId, b.BookerName, b.StartUtc, b.EndUtc, b.CreatedAtUtc, b.CancelledAtUtc);
}

// Times are strings so the API can reject values without an explicit UTC designator
// instead of silently interpreting them in the server's local time zone.
public record CreateBookingRequest(int? RoomId, string? BookerName, string? StartUtc, string? EndUtc);
