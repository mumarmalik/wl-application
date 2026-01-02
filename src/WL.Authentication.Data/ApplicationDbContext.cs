using Microsoft.EntityFrameworkCore;
using WL.Authentication.Models.Entities;

namespace WL.Authentication.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<User> Users { get; set; }
    public DbSet<Role> Roles { get; set; }
    public DbSet<UserRole> UserRoles { get; set; }
    public DbSet<Tenant> Tenants { get; set; }
    public DbSet<OTP> OTPs { get; set; }
    public DbSet<Permission> Permissions { get; set; }
    public DbSet<RolePermission> RolePermissions { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Tenant indexes
        modelBuilder.Entity<Tenant>()
            .HasIndex(t => t.Subdomain)
            .IsUnique();

        // User indexes
        modelBuilder.Entity<User>()
            .HasIndex(u => new { u.Email, u.TenantId })
            .IsUnique();

        modelBuilder.Entity<User>()
            .HasIndex(u => new { u.PhoneNumber, u.TenantId });

        // Role indexes
        modelBuilder.Entity<Role>()
            .HasIndex(r => new { r.Name, r.TenantId })
            .IsUnique();

        // OTP indexes
        modelBuilder.Entity<OTP>()
            .HasIndex(o => new { o.Identifier, o.Purpose, o.IsUsed });

        // Permission indexes
        modelBuilder.Entity<Permission>()
            .HasIndex(p => p.Name)
            .IsUnique();

        // Seed default roles
        SeedDefaultData(modelBuilder);
    }

    private void SeedDefaultData(ModelBuilder modelBuilder)
    {
        var superAdminRoleId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var customerRoleId = Guid.Parse("22222222-2222-2222-2222-222222222222");

        modelBuilder.Entity<Role>().HasData(
            new Role { Id = superAdminRoleId, Name = "SuperAdmin", Description = "Platform Super Administrator" },
            new Role { Id = customerRoleId, Name = "Customer", Description = "Customer role" }
        );
    }
}