using System.Globalization;

namespace MeetingRooms.Api.Bookings;

public record ValidBooking(int RoomId, string BookerName, DateTime StartUtc, DateTime EndUtc);

public static class BookingValidator
{
    public const int MaxNameLength = 100;

    public static (ValidBooking? Booking, Dictionary<string, string[]> Errors) Validate(CreateBookingRequest req)
    {
        var errors = new Dictionary<string, string[]>();

        if (req.RoomId is null)
            errors["roomId"] = ["Room is required."];

        var name = req.BookerName?.Trim();
        if (string.IsNullOrEmpty(name))
            errors["bookerName"] = ["Name is required."];
        else if (name.Length > MaxNameLength)
            errors["bookerName"] = [$"Name must be at most {MaxNameLength} characters."];

        var start = ParseUtc(req.StartUtc, "Start time", "startUtc", errors);
        var end = ParseUtc(req.EndUtc, "End time", "endUtc", errors);

        if (start is not null && end is not null)
        {
            if (end <= start)
                errors["endUtc"] = ["End time must be after start time."];
            else if (end > start.Value.Date.AddDays(1))
                errors["endUtc"] = ["A booking must start and end on the same UTC calendar day."];
        }

        return errors.Count > 0
            ? (null, errors)
            : (new ValidBooking(req.RoomId!.Value, name!, start!.Value, end!.Value), errors);
    }

    private static DateTime? ParseUtc(string? value, string label, string field, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors[field] = [$"{label} is required."];
            return null;
        }

        if (!DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var kindProbe)
            || !DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            errors[field] = [$"{label} must be an ISO 8601 date-time, e.g. 2026-01-31T10:00:00Z."];
            return null;
        }

        if (kindProbe.Kind == DateTimeKind.Unspecified || parsed.Offset != TimeSpan.Zero)
        {
            errors[field] = [$"{label} must be in UTC (use a 'Z' suffix)."];
            return null;
        }

        return parsed.UtcDateTime;
    }
}
