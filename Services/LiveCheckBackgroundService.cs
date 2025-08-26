using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;

using CheckLiveBot.Data;      // AppDbContext
using CheckLiveBot.Models;    // TrackedUid
using CheckLiveBot;           // CheckLiveUid

namespace CheckLiveBot.Services
{
    /// <summary>
    /// Nhiệm vụ nền: quét UID định kỳ, cập nhật trạng thái và gửi thông báo khi có thay đổi.
    /// Lưu ý: nếu bạn đã chạy CronLoop trong Program.cs thì không cần service này.
    /// </summary>
    public class LiveCheckBackgroundService : BackgroundService
    {
        private readonly ITelegramBotClient _bot;
        private readonly ILogger<LiveCheckBackgroundService> _logger;
        private readonly TimeSpan _interval = TimeSpan.FromMinutes(5);

        public LiveCheckBackgroundService(
            ITelegramBotClient bot,
            ILogger<LiveCheckBackgroundService> logger)
        {
            _bot = bot;
            _logger = logger;
        }

        // ===== helpers để format thời gian & tin nhắn =====
        private static string FormatVnTime(DateTime utc)
        {
            try
            {
                // Trên Windows: "SE Asia Standard Time" = UTC+7 (VN)
                var tz = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
                var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), tz);
                return local.ToString("dd/MM HH:mm");
            }
            catch
            {
                // fallback: ghi kèm UTC
                return utc.ToString("dd/MM HH:mm") + " UTC";
            }
        }

        private static string BuildDetailMessage(TrackedUid item)
        {
            var uid   = System.Net.WebUtility.HtmlEncode(item.Uid);
            var note  = System.Net.WebUtility.HtmlEncode(item.Note ?? "");
            var price = System.Net.WebUtility.HtmlEncode(item.Price ?? "");
            var icon  = item.IsLive ? "✅ LIVE" : "❌ DIE";

            var checkedAt = FormatVnTime(item.LastChecked);
            var changedAt = item.LastStatusChange.HasValue ? FormatVnTime(item.LastStatusChange.Value) : null;

            var msg = $"✅ Đã cập nhật <code>{uid}</code>\n" +
                      $"📝 {note} | 💰 {price}\n" +
                      $"📡 Trạng thái hiện tại: {icon}\n" +
                      $"⏱ Lúc: {checkedAt} (UTC+7)";

            if (changedAt != null)
                msg += $"\n🔁 Đổi trạng thái: {changedAt} (UTC+7)";

            return msg;
        }
        // ===================================================

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("LiveCheckBackgroundService started.");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var db = new AppDbContext();

                    // lấy batch nhỏ, ưu tiên cái lâu chưa check
                    var batch = await db.TrackedUids
                        .Include(x => x.User)
                        .OrderBy(x => x.LastChecked)
                        .Take(50)
                        .ToListAsync(stoppingToken);

                    foreach (var item in batch)
                    {
                        if (stoppingToken.IsCancellationRequested) break;

                        string statusStr;
                        try
                        {
                            statusStr = await CheckLiveUid.CheckLiveAsync(item.Uid);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "CheckLive failed for {Uid}", item.Uid);
                            continue;
                        }

                        bool? isLiveNow =
                            statusStr?.Equals("live", StringComparison.OrdinalIgnoreCase) == true ? true :
                            statusStr?.Equals("die",  StringComparison.OrdinalIgnoreCase) == true ? false :
                            (bool?)null;

                        if (isLiveNow is null)
                        {
                            // "error"/không rõ -> bỏ qua để không báo sai
                            continue;
                        }

                        bool changed = item.IsLive != isLiveNow.Value;

                        item.IsLive = isLiveNow.Value;
                        item.LastChecked = DateTime.UtcNow;
                        if (changed)
                        {
                            item.LastStatusChange = item.LastChecked;
                            item.LastStatus = isLiveNow.Value ? "LIVE" : "DIE";

                            // 👉 Gửi tin nhắn chi tiết theo format bạn yêu cầu
                            var msg = BuildDetailMessage(item);

                            try
                            {
                                await _bot.SendMessage(item.User.TelegramUserId, msg,
                                    parseMode: ParseMode.Html,
                                    cancellationToken: stoppingToken);
                                item.LastNotifiedStatus = isLiveNow.Value;
                            }
                            catch (Telegram.Bot.Exceptions.ApiRequestException apiEx)
                            {
                                _logger.LogWarning(apiEx, "Notify failed to chat {ChatId} for {Uid}", item.User.TelegramUserId, item.Uid);
                            }
                        }

                        await db.SaveChangesAsync(stoppingToken);
                        await Task.Delay(150, stoppingToken); // tránh spam
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Cron sweep error");
                }

                try { await Task.Delay(_interval, stoppingToken); } catch { /* ignore */ }
            }
        }
    }
}
