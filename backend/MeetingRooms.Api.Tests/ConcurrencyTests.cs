using System.Net;

namespace MeetingRooms.Api.Tests;

public class ConcurrencyTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task TwoConcurrentOverlappingRequests_ExactlyOneSucceeds()
    {
        const int rounds = 25;

        for (var i = 0; i < rounds; i++)
        {
            var day = new DateOnly(2030, 2, 1).AddDays(i).ToString("yyyy-MM-dd");
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            Task<HttpResponseMessage> Send(string start, string end, string name) => Task.Run(async () =>
            {
                await gate.Task;
                return await Book(1, At(start, day), At(end, day), name);
            });

            var first = Send("10:00", "11:00", "First");
            var second = Send("10:30", "11:30", "Second");
            gate.SetResult();
            var responses = await Task.WhenAll(first, second);

            var statuses = responses.Select(r => r.StatusCode).Order().ToList();
            Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], statuses);
        }

        var rows = await AllBookingsInDb();
        Assert.Equal(rounds, rows.Count);
        Assert.Equal(rounds, rows.Select(b => b.StartUtc.Date).Distinct().Count());
    }
}
