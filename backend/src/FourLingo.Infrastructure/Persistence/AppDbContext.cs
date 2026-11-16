using FourLingo.Domain.Users;
using FourLingo.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FourLingo.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<AppUser>(user =>
        {
            user.Property(item => item.Level).HasDefaultValue(1);
        });

        builder.Entity<RefreshToken>(token =>
        {
            token.ToTable("RefreshTokens");
            token.HasKey(item => item.Id);
            token.Property(item => item.TokenHash)
                .IsRequired()
                .HasMaxLength(64);
            token.Property(item => item.ReplacedByTokenHash)
                .HasMaxLength(64);
            token.HasIndex(item => item.TokenHash).IsUnique();
            token.HasIndex(item => item.UserId);
        });
    }
}
