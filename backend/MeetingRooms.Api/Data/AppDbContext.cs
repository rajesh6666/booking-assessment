using Microsoft.EntityFrameworkCore;

namespace MeetingRooms.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public const string NoOverlapConstraint = "bookings_no_overlap";

    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<Booking> Bookings => Set<Booking>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("btree_gist");

        modelBuilder.Entity<Room>(e =>
        {
            e.ToTable("rooms");
            e.Property(r => r.Id).HasColumnName("id");
            e.Property(r => r.Name).HasColumnName("name").HasMaxLength(100);
            e.Property(r => r.Capacity).HasColumnName("capacity");
            e.HasIndex(r => r.Name).IsUnique();
            e.HasData(
                new Room { Id = 1, Name = "Room A", Capacity = 4 },
                new Room { Id = 2, Name = "Room B", Capacity = 8 },
                new Room { Id = 3, Name = "Room C", Capacity = 12 });
        });

        modelBuilder.Entity<Booking>(e =>
        {
            e.ToTable("bookings", t => t.HasCheckConstraint("bookings_end_after_start", "end_utc > start_utc"));
            e.Property(b => b.Id).HasColumnName("id");
            e.Property(b => b.RoomId).HasColumnName("room_id");
            e.Property(b => b.BookerName).HasColumnName("booker_name").HasMaxLength(100);
            e.Property(b => b.StartUtc).HasColumnName("start_utc");
            e.Property(b => b.EndUtc).HasColumnName("end_utc");
            e.Property(b => b.CreatedAtUtc).HasColumnName("created_at_utc");
            e.Property(b => b.CancelledAtUtc).HasColumnName("cancelled_at_utc");
            e.HasOne(b => b.Room).WithMany().HasForeignKey(b => b.RoomId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(b => new { b.RoomId, b.StartUtc });
        });
    }
}
