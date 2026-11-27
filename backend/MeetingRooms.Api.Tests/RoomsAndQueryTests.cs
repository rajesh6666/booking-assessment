using System.Net;
using System.Net.Http.Json;

namespace MeetingRooms.Api.Tests;

public class RoomsAndQueryTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task ListRooms_ReturnsThreeSeededRooms()
    {
        var rooms = await Client.GetFromJsonAsync<List<RoomResponse>>("/api/rooms");

        Assert.Equal(["Room A", "Room B", "Room C"], rooms!.Select(r => r.Name));
    }

    [Fact]
    public async Task ListBookings_ReturnsActiveBookingsForThatDayOnly()
    {
        await Book(1, At("09:00"), At("10:00"), "Same day A");
        await Book(2, At("09:00"), At("10:00"), "Same day B");
        await Book(1, At("09:00", "2030-01-16"), At("10:00", "2030-01-16"), "Next day");
        var cancelled = await (await Book(3, At("12:00"), At("13:00"), "Cancelled"))
            .Content.ReadFromJsonAsync<BookingResponse>();
        await Client.PostAsync($"/api/bookings/{cancelled!.Id}/cancel", null);

        var day = await Client.GetFromJsonAsync<List<BookingResponse>>($"/api/bookings?date={Day}");
        var room1 = await Client.GetFromJsonAsync<List<BookingResponse>>($"/api/bookings?date={Day}&roomId=1");
        var withCancelled = await Client.GetFromJsonAsync<List<BookingResponse>>(
            $"/api/bookings?date={Day}&includeCancelled=true");

        Assert.Equal(["Same day A", "Same day B"], day!.Select(b => b.BookerName));
        Assert.Equal(["Same day A"], room1!.Select(b => b.BookerName));
        Assert.Equal(3, withCancelled!.Count);
    }

    [Fact]
    public async Task ListBookings_InvalidDate_Returns400()
    {
        var response = await Client.GetAsync("/api/bookings?date=15-01-2030");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>();
        Assert.Contains("date", problem!.Errors!.Keys);
    }

    [Fact]
    public async Task GetBooking_ReturnsBooking()
    {
        var created = await (await Book(1, At("09:00"), At("10:00"), "Alice"))
            .Content.ReadFromJsonAsync<BookingResponse>();

        var booking = await Client.GetFromJsonAsync<BookingResponse>($"/api/bookings/{created!.Id}");

        Assert.Equal(created, booking);
    }

    [Fact]
    public async Task GetBooking_Unknown_Returns404()
    {
        var response = await Client.GetAsync("/api/bookings/999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
