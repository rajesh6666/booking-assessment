using System.Net;
using System.Net.Http.Json;

namespace MeetingRooms.Api.Tests;

public class CancelBookingTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Cancel_MarksBookingCancelled()
    {
        var created = await (await Book(1, At("10:00"), At("11:00")))
            .Content.ReadFromJsonAsync<BookingResponse>();

        var response = await Client.PostAsync($"/api/bookings/{created!.Id}/cancel", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<BookingResponse>();
        Assert.NotNull(body!.CancelledAtUtc);
        Assert.NotNull(Assert.Single(await AllBookingsInDb()).CancelledAtUtc);
    }

    [Fact]
    public async Task BookingACancelledSlot_Succeeds()
    {
        var first = await (await Book(1, At("10:00"), At("11:00"), "Alice"))
            .Content.ReadFromJsonAsync<BookingResponse>();
        await Client.PostAsync($"/api/bookings/{first!.Id}/cancel", null);

        var rebook = await Book(1, At("10:00"), At("11:00"), "Bob");

        Assert.Equal(HttpStatusCode.Created, rebook.StatusCode);
        var rows = await AllBookingsInDb();
        Assert.Equal(2, rows.Count);
        Assert.Equal("Bob", Assert.Single(rows, b => b.CancelledAtUtc is null).BookerName);
    }

    [Fact]
    public async Task Cancel_AlreadyCancelled_Returns409()
    {
        var created = await (await Book(1, At("10:00"), At("11:00")))
            .Content.ReadFromJsonAsync<BookingResponse>();
        await Client.PostAsync($"/api/bookings/{created!.Id}/cancel", null);

        var again = await Client.PostAsync($"/api/bookings/{created.Id}/cancel", null);

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Cancel_Unknown_Returns404()
    {
        var response = await Client.PostAsync("/api/bookings/999/cancel", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
