using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SecondHandMvc.Models;

namespace SecondHandMvc.Data;

/// <summary>
/// 数据上下文（EF Core Code First）
/// </summary>
public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Goods> Goods => Set<Goods>();
    public DbSet<GoodsImage> GoodsImages => Set<GoodsImage>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<Address> Addresses => Set<Address>();
    public DbSet<Favorite> Favorites => Set<Favorite>();
    public DbSet<Comment> Comments => Set<Comment>();
    public DbSet<Feedback> Feedbacks => Set<Feedback>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<Banner> Banners => Set<Banner>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Wanted> Wanteds => Set<Wanted>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // 商品-标签 多对多
        builder.Entity<Goods>()
            .HasMany(g => g.Tags)
            .WithMany(t => t.Goods);

        // 一个商品仅允许一个有效订单
        builder.Entity<Order>().HasIndex(o => o.GoodsId);

        builder.Entity<Category>().HasIndex(c => c.Name).IsUnique();
        builder.Entity<Tag>().HasIndex(t => t.Name).IsUnique();
    }
}
