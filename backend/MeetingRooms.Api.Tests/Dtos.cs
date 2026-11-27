namespace MeetingRooms.Api.Tests;

public record RoomResponse(int Id, string Name, int Capacity);

public record BookingResponse(
    long Id,
    int RoomId,
    string BookerName,
    DateTime StartUtc,
    DateTime EndUtc,
    DateTime CreatedAtUtc,
    DateTime? CancelledAtUtc);

public record ProblemResponse(int Status, string Title, string? Detail, Dictionary<string, string[]>? Errors);
