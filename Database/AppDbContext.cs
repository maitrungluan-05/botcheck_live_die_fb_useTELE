using System;
using Microsoft.EntityFrameworkCore;
using CheckLiveBot.Models;

namespace CheckLiveBot.Data
{
    public class AppDbContext : DbContext
    {
        private readonly string _dbPath;

        /// <summary>
        /// Khởi tạo DbContext với đường dẫn DB. Nếu truyền tương đối, tự ghép vào AppContext.BaseDirectory.
        /// </summary>
        public AppDbContext(string? dbPath = null)
        {
            if (string.IsNullOrWhiteSpace(dbPath))
            {
                _dbPath = System.IO.Path.Combine(AppContext.BaseDirectory, "checkLiveBot.db");
            }
            else
            {
                _dbPath = System.IO.Path.IsPathRooted(dbPath)
                    ? dbPath
                    : System.IO.Path.Combine(AppContext.BaseDirectory, dbPath);
            }
        }

        public DbSet<User> Users { get; set; } = null!;
        public DbSet<TrackedUid> TrackedUids { get; set; } = null!;

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.UseSqlite($"Data Source={_dbPath}");
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // User
            modelBuilder.Entity<User>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.HasIndex(e => e.TelegramUserId).IsUnique();
                entity.Property(e => e.ExpiryDate).IsRequired();
            });

            // TrackedUid
            modelBuilder.Entity<TrackedUid>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.HasIndex(e => new { e.UserId, e.Uid }).IsUnique();

                entity.Property(e => e.Uid).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Note).HasMaxLength(255);
                entity.Property(e => e.Price).HasMaxLength(100);
                entity.Property(e => e.LastStatus).HasMaxLength(10);

                entity.HasOne(e => e.User)
                      .WithMany(u => u.TrackedUids)
                      .HasForeignKey(e => e.UserId)
                      .OnDelete(DeleteBehavior.Cascade);
            });
        }
    }
}
