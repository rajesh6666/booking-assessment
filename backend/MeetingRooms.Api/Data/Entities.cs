namespace MeetingRooms.Api.Data;

public class Room
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public int Capacity { get; set; }
}

public class Booking
{
    public long Id { get; set; }
    public int RoomId { get; set; }
    public Room? Room { get; set; }
    public required string BookerName { get; set; }
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
}
