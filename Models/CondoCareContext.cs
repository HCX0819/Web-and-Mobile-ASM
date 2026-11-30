using Microsoft.EntityFrameworkCore;

namespace CondoCare.Models;

// Tables, keys, indexes and relationships are all defined with data annotations
// on the entity classes, so no Fluent API configuration is needed here.
// Primary keys are named <ClassName>Id (e.g. UserId), which EF Core picks up by convention.
public class CondoCareContext(DbContextOptions<CondoCareContext> options) : DbContext(options)
{
    // Module 1-3: Security, users, units, announcements, messaging
    public DbSet<User> Users { get; set; }
    public DbSet<Unit> Units { get; set; }
    public DbSet<TokenRecord> TokenRecords { get; set; }
    public DbSet<Announcement> Announcements { get; set; }
    public DbSet<Message> Messages { get; set; }

    // Module 4-6: Facilities, bookings, community board
    public DbSet<Facility> Facilities { get; set; }
    public DbSet<BlockedSlot> BlockedSlots { get; set; }
    public DbSet<Booking> Bookings { get; set; }
    public DbSet<CommunityPost> CommunityPosts { get; set; }
    public DbSet<CommunityComment> CommunityComments { get; set; }

    // Module 7-9: Complaints, services, parking
    public DbSet<Complaint> Complaints { get; set; }
    public DbSet<Service> Services { get; set; }
    public DbSet<ServiceRequest> ServiceRequests { get; set; }
    public DbSet<ParkingLot> ParkingLots { get; set; }
    public DbSet<ParkingRental> ParkingRentals { get; set; }

    // Module 10-12: Visitors, billing
    public DbSet<VisitorPass> VisitorPasses { get; set; }
    public DbSet<Invoice> Invoices { get; set; }
    public DbSet<Payment> Payments { get; set; }
}
