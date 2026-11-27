using System.Net.Http.Json;
using MeetingRooms.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace MeetingRooms.Api.Tests;

public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", _db.GetConnectionString());
        builder.UseSetting("SeedSampleBookings", "false");
    }

    public Task InitializeAsync() => _db.StartAsync();

    Task IAsyncLifetime.DisposeAsync() => _db.DisposeAsync().AsTask();
}

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}

[Collection(ApiCollection.Name)]
public abstract class ApiTestBase(ApiFactory factory) : IAsyncLifetime
{
    protected const string Day = "2030-01-15";
    protected readonly HttpClient Client = factory.CreateClient();

    public async Task InitializeAsync()
    {
        await WithDb(db => db.Database.ExecuteSqlRawAsync("TRUNCATE bookings RESTART IDENTITY"));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    protected async Task<T> WithDb<T>(Func<AppDbContext, Task<T>> query)
    {
        using var scope = factory.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    protected static string At(string hhmm, string day = Day) => $"{day}T{hhmm}:00Z";

    protected Task<HttpResponseMessage> Book(int roomId, string start, string end, string name = "Alice") =>
        Client.PostAsJsonAsync("/api/bookings", new { roomId, bookerName = name, startUtc = start, endUtc = end });

    protected Task<List<Booking>> AllBookingsInDb() =>
        WithDb(db => db.Bookings.AsNoTracking().OrderBy(b => b.Id).ToListAsync());
}
