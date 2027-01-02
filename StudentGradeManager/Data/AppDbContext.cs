using Microsoft.EntityFrameworkCore;
using StudentGradeManager.Models;

namespace StudentGradeManager.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(user => user.Id);
            entity.Property(user => user.Username)
                .IsRequired()
                .HasMaxLength(100)
                .UseCollation("NOCASE");
            entity.HasIndex(user => user.Username).IsUnique();
            entity.Property(user => user.PasswordHash).IsRequired();
            entity.Property(user => user.PasswordSalt).IsRequired();
            entity.Property(user => user.RecoveryCodeHash);
            entity.Property(user => user.RecoveryCodeSalt);
            entity.Property(user => user.RecoveryFailedAttempts)
                .IsRequired()
                .HasDefaultValue(0);
            entity.Property(user => user.RecoveryLockedUntilUtc);
            entity.Property(user => user.PinHash);
            entity.Property(user => user.PinSalt);
            entity.Property(user => user.PinFailedAttempts)
                .IsRequired()
                .HasDefaultValue(0);
            entity.Property(user => user.PinLockedUntilUtc);
            entity.Property(user => user.IsActive).IsRequired();
            entity.Property(user => user.CreatedAt).IsRequired();
        });
    }
}
