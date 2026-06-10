using Microsoft.EntityFrameworkCore;

namespace VoiceAgent.Models;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<FeedbackCall> FeedbackCalls => Set<FeedbackCall>();
    public DbSet<Feedback> Feedbacks => Set<Feedback>();
    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Customer>(entity =>
        {
            entity.ToTable("customers");
            entity.Property(e => e.Name).HasMaxLength(255).IsRequired();
            entity.Property(e => e.PhoneNumber).HasMaxLength(20).IsRequired();
            entity.Property(e => e.Email).HasMaxLength(255);
            entity.Property(e => e.Company).HasMaxLength(255);
        });

        modelBuilder.Entity<FeedbackCall>(entity =>
        {
            entity.ToTable("feedback_calls");
            entity.Property(e => e.CallSid).HasMaxLength(100);
            entity.Property(e => e.Status).HasMaxLength(50);
        });

        modelBuilder.Entity<Feedback>(entity =>
        {
            entity.ToTable("feedbacks");
            entity.Property(e => e.Sentiment).HasMaxLength(50);
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.ToTable("orders");
            entity.Property(e => e.CustomerPhone).HasMaxLength(20).IsRequired();
            entity.Property(e => e.CustomerName).HasMaxLength(255);
            entity.Property(e => e.CallSid).HasMaxLength(100);
            entity.Property(e => e.ItemName).HasMaxLength(255).IsRequired();
            entity.Property(e => e.Unit).HasMaxLength(50);
            entity.Property(e => e.Status).HasMaxLength(50);
        });
    }
}
