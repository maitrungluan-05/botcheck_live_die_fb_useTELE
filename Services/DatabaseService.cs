using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using CheckLiveBot.Data;
using CheckLiveBot.Models;

namespace CheckLiveBot.Services
{
    /// <summary>
    /// Làm việc với SQLite cho từng bot (khởi tạo với dbPath riêng).
    /// </summary>
    public class DatabaseService
    {
        private readonly AppDbContext _ctx;

        public DatabaseService(string dbPath)
        {
            _ctx = new AppDbContext(dbPath);
        }

        public async Task InitializeDatabaseAsync()
        {
            await _ctx.Database.EnsureCreatedAsync();
            try { await _ctx.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;"); } catch { }
        }

        // ===================== USER APIs =====================

        public async Task<User?> GetUserByTelegramIdAsync(long telegramUserId)
        {
            return await _ctx.Users.FirstOrDefaultAsync(u => u.TelegramUserId == telegramUserId);
        }

        /// <summary>
        /// Tạo mới nếu chưa có (ExpiryDate = now + trialDays). Nếu đã có thì giữ nguyên.
        /// Tham số username hiện không lưu vì model User chưa có cột.
        /// </summary>
        public async Task<User> CreateOrUpdateUserAsync(long telegramUserId, string? username, int trialDays)
        {
            var user = await _ctx.Users.FirstOrDefaultAsync(u => u.TelegramUserId == telegramUserId);
            if (user == null)
            {
                user = new User
                {
                    TelegramUserId = telegramUserId,
                    ExpiryDate = DateTime.UtcNow.AddDays(Math.Max(0, trialDays))
                };
                _ctx.Users.Add(user);
                await _ctx.SaveChangesAsync();
            }
            return user;
        }

        public async Task<bool> IsUserActiveAsync(long telegramUserId)
        {
            var user = await _ctx.Users.FirstOrDefaultAsync(u => u.TelegramUserId == telegramUserId);
            return user != null && user.ExpiryDate >= DateTime.UtcNow;
        }

        public async Task<bool> ExtendUserAsync(long telegramUserId, int moreDays)
        {
            var user = await _ctx.Users.FirstOrDefaultAsync(u => u.TelegramUserId == telegramUserId);
            if (user == null) return false;
            var from = user.ExpiryDate < DateTime.UtcNow ? DateTime.UtcNow : user.ExpiryDate;
            user.ExpiryDate = from.AddDays(Math.Max(0, moreDays));
            await _ctx.SaveChangesAsync();
            return true;
        }

        // ===================== TRACKED UID: READ =====================

        public async Task<List<TrackedUid>> GetAllTrackedUidsAsync()
        {
            return await _ctx.TrackedUids
                .Include(x => x.User)
                .OrderBy(x => x.LastChecked)
                .ToListAsync();
        }

        public async Task<List<TrackedUid>> GetTrackedUidsAsync(long telegramUserId)
        {
            return await _ctx.TrackedUids
                .Include(x => x.User)
                .Where(x => x.User.TelegramUserId == telegramUserId)
                .OrderByDescending(x => x.LastChecked)
                .ToListAsync();
        }

        public async Task<TrackedUid?> GetTrackedUidAsync(long telegramUserId, string uid)
        {
            return await _ctx.TrackedUids
                .Include(x => x.User)
                .FirstOrDefaultAsync(x => x.User.TelegramUserId == telegramUserId && x.Uid == uid);
        }

        // ===================== TRACKED UID: WRITE =====================

        public async Task UpdateStatusAsync(int id, bool isLive, DateTime checkedAt, bool updateStatusChange)
        {
            var item = await _ctx.TrackedUids.FindAsync(id);
            if (item == null) return;

            item.IsLive = isLive;
            item.LastChecked = checkedAt;
            if (updateStatusChange) item.LastStatusChange = checkedAt;
            item.LastStatus = isLive ? "LIVE" : "DIE";

            await _ctx.SaveChangesAsync();
        }

        public async Task SetLastNotifiedStatusAsync(int id, bool status)
        {
            var item = await _ctx.TrackedUids.FindAsync(id);
            if (item == null) return;
            item.LastNotifiedStatus = status;
            await _ctx.SaveChangesAsync();
        }

        /// <summary>
        /// Thêm/sửa UID cho user. Trả (row, created?, previousIsLive).
        /// </summary>
        public async Task<(TrackedUid tracked, bool created, bool? previousIsLive)> UpsertTrackedUidAsync(
            long telegramUserId, string uid, string note, string price, bool isLiveNow)
        {
            var user = await _ctx.Users.FirstOrDefaultAsync(u => u.TelegramUserId == telegramUserId);
            if (user == null)
            {
                user = new User
                {
                    TelegramUserId = telegramUserId,
                    ExpiryDate = DateTime.UtcNow.AddYears(10)
                };
                _ctx.Users.Add(user);
                await _ctx.SaveChangesAsync();
            }

            var row = await _ctx.TrackedUids.FirstOrDefaultAsync(x => x.UserId == user.Id && x.Uid == uid);
            bool created = false;
            bool? prev = null;
            var now = DateTime.UtcNow;

            if (row == null)
            {
                row = new TrackedUid
                {
                    UserId = user.Id,
                    Uid = uid,
                    Note = note,
                    Price = price,
                    IsLive = isLiveNow,
                    LastChecked = now,
                    LastStatusChange = now,
                    LastStatus = isLiveNow ? "LIVE" : "DIE",
                    LastNotifiedStatus = null
                };
                _ctx.TrackedUids.Add(row);
                created = true;
            }
            else
            {
                prev = row.IsLive;
                row.Note = note;
                row.Price = price;

                if (row.IsLive != isLiveNow)
                {
                    row.IsLive = isLiveNow;
                    row.LastStatusChange = now;
                    row.LastStatus = isLiveNow ? "LIVE" : "DIE";
                }

                row.LastChecked = now;
            }

            await _ctx.SaveChangesAsync();
            await _ctx.Entry(row).Reference(r => r.User).LoadAsync();
            return (row, created, prev);
        }

        public async Task<bool> DeleteTrackedUidAsync(long telegramUserId, string uid)
        {
            var row = await GetTrackedUidAsync(telegramUserId, uid);
            if (row == null) return false;
            _ctx.TrackedUids.Remove(row);
            await _ctx.SaveChangesAsync();
            return true;
        }

        public async Task<bool> UpdateNotePriceAsync(long telegramUserId, string uid, string newNote, string newPrice)
        {
            var row = await GetTrackedUidAsync(telegramUserId, uid);
            if (row == null) return false;
            row.Note = newNote;
            row.Price = newPrice;
            await _ctx.SaveChangesAsync();
            return true;
        }
    }
}
