using System.Net;
using System.Net.Http.Json;

namespace MeetingRooms.Api.Tests;

public class CreateBookingTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Create_Valid_Returns201AndPersists()
    {
        var response = await Book(1, At("10:00"), At("11:00"), "  Alice  ");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<BookingResponse>();
        Assert.Equal($"/api/bookings/{body!.Id}", response.Headers.Location!.ToString());

        var saved = Assert.Single(await AllBookingsInDb());
        Assert.Equal(1, saved.RoomId);
        Assert.Equal("Alice", saved.BookerName);
        Assert.Equal(new DateTime(2030, 1, 15, 10, 0, 0, DateTimeKind.Utc), saved.StartUtc);
        Assert.Equal(new DateTime(2030, 1, 15, 11, 0, 0, DateTimeKind.Utc), saved.EndUtc);
        Assert.Null(saved.CancelledAtUtc);
    }

    [Theory]
    [InlineData("10:30", "11:30")] // overlaps the end
    [InlineData("09:30", "10:30")] // overlaps the start
    [InlineData("10:15", "10:45")] // inside
    [InlineData("09:00", "12:00")] // surrounds
    [InlineData("10:00", "11:00")] // identical
    public async Task Create_OverlappingSameRoom_Returns409AndIsNotSaved(string start, string end)
    {
        await Book(1, At("10:00"), At("11:00"), "Alice");

        var response = await Book(1, At(start), At(end), "Bob");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>();
        Assert.Equal("Room A is already booked from 10:00 to 11:00 UTC by Alice.", problem!.Detail);

        var saved = Assert.Single(await AllBookingsInDb());
        Assert.Equal("Alice", saved.BookerName);
    }

    [Fact]
    public async Task Create_AdjacentBookings_AreAllowed()
    {
        await Book(1, At("10:00"), At("11:00"), "Middle");

        var after = await Book(1, At("11:00"), At("12:00"), "After");
        var before = await Book(1, At("09:00"), At("10:00"), "Before");

        Assert.Equal(HttpStatusCode.Created, after.StatusCode);
        Assert.Equal(HttpStatusCode.Created, before.StatusCode);
        Assert.Equal(["Middle", "After", "Before"], (await AllBookingsInDb()).Select(b => b.BookerName));
    }

    [Fact]
    public async Task Create_SameTimeDifferentRooms_AreAllowed()
    {
        var a = await Book(1, At("10:00"), At("11:00"));
        var b = await Book(2, At("10:00"), At("11:00"));
        var c = await Book(3, At("10:00"), At("11:00"));

        Assert.All([a, b, c], r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        Assert.Equal([1, 2, 3], (await AllBookingsInDb()).Select(x => x.RoomId));
    }

    [Theory]
    [InlineData("2030-01-15T11:00:00Z", "2030-01-15T11:00:00Z", "endUtc")]       // end == start
    [InlineData("2030-01-15T11:00:00Z", "2030-01-15T10:00:00Z", "endUtc")]       // end < start
    [InlineData("2030-01-15T23:00:00Z", "2030-01-16T01:00:00Z", "endUtc")]       // spans two days
    [InlineData("2030-01-15T10:00:00", "2030-01-15T11:00:00Z", "startUtc")]      // no UTC designator
    [InlineData("2030-01-15T10:00:00Z", "2030-01-15T13:00:00+02:00", "endUtc")]  // non-UTC offset
    [InlineData("not-a-date", "2030-01-15T11:00:00Z", "startUtc")]
    [InlineData("", "2030-01-15T11:00:00Z", "startUtc")]
    public async Task Create_InvalidTimes_Returns400AndIsNotSaved(string start, string end, string field)
    {
        var response = await Book(1, start, end);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>();
        Assert.Contains(field, problem!.Errors!.Keys);
        Assert.Empty(await AllBookingsInDb());
    }

    [Fact]
    public async Task Create_EndingAtMidnight_IsAllowed()
    {
        var response = await Book(1, At("23:00"), At("00:00", "2030-01-16"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Single(await AllBookingsInDb());
    }

    [Fact]
    public async Task Create_MissingNameAndUnknownRoom_Returns400()
    {
        var noName = await Book(1, At("10:00"), At("11:00"), "   ");
        var noRoom = await Book(42, At("10:00"), At("11:00"));

        Assert.Contains("bookerName", (await noName.Content.ReadFromJsonAsync<ProblemResponse>())!.Errors!.Keys);
        Assert.Contains("roomId", (await noRoom.Content.ReadFromJsonAsync<ProblemResponse>())!.Errors!.Keys);
        Assert.Empty(await AllBookingsInDb());
    }
}
