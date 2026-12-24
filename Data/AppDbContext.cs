using System.Security.Claims;
using MagazineServer.Models;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MagazineServer.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Magazine> Magazines => Set<Magazine>();
    public DbSet<Issue> Issues => Set<Issue>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void ConfigureConventions(ModelConfigurationBuilder c) =>
        c.Properties<decimal>().HavePrecision(18, 2);

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>().HasIndex(u => u.Email).IsUnique();
        b.Entity<Review>().HasIndex(r => new { r.UserId, r.MagazineId }).IsUnique();
        Link<Magazine, Category>(b, "CategoryId");
        Link<Issue, Magazine>(b, "MagazineId");
        Link<Order, User>(b, "UserId");
        Link<OrderItem, Order>(b, "OrderId");
        Link<OrderItem, Issue>(b, "IssueId");
        Link<OrderItem, Magazine>(b, "MagazineId");
        Link<Review, User>(b, "UserId");
        Link<Review, Magazine>(b, "MagazineId");
    }

    // Foreign key that blocks deleting a record still in use.
    static void Link<TChild, TParent>(ModelBuilder b, string key) where TChild : class where TParent : class =>
        b.Entity<TChild>().HasOne<TParent>().WithMany().HasForeignKey(key).OnDelete(DeleteBehavior.Restrict);
}

public static class UserExtensions
{
    public static int Id(this ClaimsPrincipal user) => int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
