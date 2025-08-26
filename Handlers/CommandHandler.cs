using CheckLiveBot.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;                 // WebUtility.HtmlEncode
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace CheckLiveBot
{
    public static class CommandHandler
    {
        // ========== MENU / HELP ==========
        public static async Task SendWelcomeMenuAsync(ITelegramBotClient bot, long chatId, string userName, CancellationToken ct)
        {
            var welcomeText =
                $"🎯 <b>Chào mừng {WebUtility.HtmlEncode(userName)}!</b>\n\n" +
                "Bot này giúp bạn <b>theo dõi trạng thái UID Facebook</b>.\n" +
                "Bạn có thể thêm UID và xem trạng thái LIVE/DIE được cập nhật tự động.\n\n" +
                "📱 <b>Tính năng:</b>\n" +
                "• Thêm UID vào danh sách theo dõi\n" +
                "• Xem danh sách UID đang theo dõi\n" +
                "• Xem thống kê LIVE/DIE\n" +
                "• Xem hướng dẫn sử dụng\n\n" +
                "Hãy chọn một tùy chọn bên dưới để bắt đầu:";

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("➕ Thêm UID", "add_uid"),
                    InlineKeyboardButton.WithCallbackData("📋 Danh sách UID", "list_uids"),
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📊 Thống kê", "stats"),
                    InlineKeyboardButton.WithCallbackData("❓ Hướng dẫn", "help"),
                }
            });

            await bot.SendMessage(chatId, welcomeText, parseMode: ParseMode.Html, replyMarkup: keyboard, cancellationToken: ct);
        }

        public static async Task SendUidHelpMessageAsync(ITelegramBotClient bot, long chatId, CancellationToken ct)
        {
            var text = "📖 <b>Hướng dẫn quản lý UID</b>\n\n" +
                       "• /add <code>INPUT ghi chú | giá</code> - Thêm UID đơn lẻ\n" +
                       "  INPUT có thể là <b>ID</b> (1000...), <b>username</b> (maitrungluan) hoặc <b>link</b>\n" +
                       "  Ví dụ:\n" +
                       "   • <code>/add 100012345678901 VIP khách | 50000</code>\n" +
                       "   • <code>/add maitrungluan VIP khách | 50000</code>\n" +
                       "   • <code>/add https://www.facebook.com/maitrungluan VIP khách | 50000</code>\n\n" +
                       "• /addlist - Thêm danh sách UID (mỗi dòng 1 \"INPUT | ghi chú | giá\")\n" +
                       "• /list - Xem danh sách UID đang theo dõi\n" +
                       "• /help - Xem hướng dẫn này\n";

            await bot.SendMessage(chatId, text, parseMode: ParseMode.Html, cancellationToken: ct);
        }

        // ========== TIỆN ÍCH HIỂN THỊ ==========
        private static string BuildFbLink(string key)
        {
            // Hỗ trợ cả id số và username
            return Regex.IsMatch(key ?? "", @"^\d+$")
                ? $"https://www.facebook.com/profile.php?id={key}"
                : $"https://www.facebook.com/{key}";
        }

        private static string FormatDuration(TimeSpan t)
        {
            if (t.TotalMinutes < 1) return "vừa xong";
            var parts = new List<string>();
            if (t.Days > 0) parts.Add($"{t.Days} ngày");
            if (t.Hours > 0) parts.Add($"{t.Hours} giờ");
            if (t.Minutes > 0) parts.Add($"{t.Minutes} phút");
            return string.Join(" ", parts);
        }

        /// <summary>
        /// Gửi thông báo khi UID chuyển từ DIE → LIVE (hồi sinh).
        /// </summary>
        private static async Task SendDieToLiveNoticeAsync(
            ITelegramBotClient bot,
            long chatId,
            string uid,
            string note,
            string price,
            DateTime? lastStatusChangeUtc,
            CancellationToken ct)
        {
            var fbLink = BuildFbLink(uid);
            // Lưu ý: nếu DB set LastStatusChange tại THỜI ĐIỂM đổi trạng thái,
            // phép trừ dưới đây sẽ ~ "vừa xong". Muốn biết "đã DIE trong bao lâu"
            // thì cần lưu thêm mốc bắt đầu DIE.
            var diedFor = lastStatusChangeUtc.HasValue
                ? FormatDuration(DateTime.UtcNow - lastStatusChangeUtc.Value)
                : "không rõ";

            var text =
                $"💚 <b>UID <a href=\"{fbLink}\">{WebUtility.HtmlEncode(uid)}</a> đã HỒI SINH (LIVE)!</b>\n\n" +
                $"📝 <b>Ghi chú:</b> {WebUtility.HtmlEncode(note ?? "")}\n" +
                $"💰 <b>Giá:</b> {WebUtility.HtmlEncode(price ?? "")}\n" +
                $"📡 <b>Trạng thái:</b> ❌ DIE ➜ ✅ <b>LIVE</b>\n" +
                $"⌛️ <b>Đã DIE trong:</b> {diedFor}\n" +
                $"⏱ <b>Hồi sinh lúc:</b> {DateTime.UtcNow:MM/dd HH:mm} UTC\n" +
                $"🔗 <i>Nhấn vào UID để mở Facebook</i>";

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithUrl("🔗 Mở Facebook", fbLink),
                    InlineKeyboardButton.WithCallbackData("🔁 Recheck", $"recheck:{uid}")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("✏️ Sửa ghi chú/giá", $"edit:{uid}"),
                    InlineKeyboardButton.WithCallbackData("🗑 Xoá UID", $"del:{uid}")
                }
            });

            await bot.SendMessage(chatId, text, parseMode: ParseMode.Html, replyMarkup: keyboard, cancellationToken: ct);
        }

        /// <summary>
        /// Gửi thông báo khi UID chuyển từ LIVE → DIE.
        /// </summary>
        private static async Task SendLiveToDieNoticeAsync(
            ITelegramBotClient bot,
            long chatId,
            string uid,
            string note,
            string price,
            DateTime? lastStatusChangeUtc,
            CancellationToken ct)
        {
            var fbLink = BuildFbLink(uid);
            var liveFor = lastStatusChangeUtc.HasValue
                ? FormatDuration(DateTime.UtcNow - lastStatusChangeUtc.Value)
                : "không rõ";

            var text =
                $"🖤 <b>UID <a href=\"{fbLink}\">{WebUtility.HtmlEncode(uid)}</a> vừa BỊ DIE!</b>\n\n" +
                $"📝 <b>Ghi chú:</b> {WebUtility.HtmlEncode(note ?? "")}\n" +
                $"💰 <b>Giá:</b> {WebUtility.HtmlEncode(price ?? "")}\n" +
                $"📡 <b>Trạng thái:</b> ✅ LIVE ➜ ❌ <b>DIE</b>\n" +
                $"⌛️ <b>Đã LIVE trong:</b> {liveFor}\n" +
                $"⏱ <b>Bị DIE lúc:</b> {DateTime.UtcNow:MM/dd HH:mm} UTC\n" +
                $"🔗 <i>Nhấn vào UID để mở Facebook</i>";

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithUrl("🔗 Mở Facebook", fbLink),
                    InlineKeyboardButton.WithCallbackData("🔁 Recheck", $"recheck:{uid}")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🧹 Gỡ khỏi danh sách", $"del:{uid}"),
                    InlineKeyboardButton.WithCallbackData("✏️ Sửa ghi chú/giá", $"edit:{uid}")
                }
            });

            await bot.SendMessage(chatId, text, parseMode: ParseMode.Html, replyMarkup: keyboard, cancellationToken: ct);
        }

        // ========== PARSER INPUT ==========
        private static string ExtractFacebookKey(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;
            var s = input.Trim().Trim('/');

            if (s.StartsWith("@")) s = s[1..];

            if (!s.StartsWith("http", StringComparison.OrdinalIgnoreCase) &&
                s.Contains("facebook.com", StringComparison.OrdinalIgnoreCase))
            {
                s = "https://" + s;
            }

            if (!Uri.TryCreate(s, UriKind.Absolute, out var uri))
                return s;

            var host = uri.Host.ToLowerInvariant();
            bool isFb = host.Contains("facebook.com") || host.Equals("fb.com") || host.EndsWith(".facebook.com");
            if (!isFb) return s;

            var qId = Regex.Match(uri.Query, @"[?&]id=(\d+)");
            if (qId.Success) return qId.Groups[1].Value;

            var segs = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segs.Length == 0) return s;

            var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "people","profile.php","posts","photos","videos","watch",
                "permalink.php","story.php","share","events","groups",
                "pages","pg","home.php","n"
            };

            var filtered = segs.Where(seg => !reserved.Contains(seg)).ToList();
            if (filtered.Count == 0) filtered = segs.ToList();

            var longNums = filtered.Where(seg => Regex.IsMatch(seg, @"^\d{9,}$")).ToList();
            if (longNums.Count > 0) return longNums.Last();

            if (segs.Length == 1 && Regex.IsMatch(segs[0], @"^\d+$"))
                return segs[0];

            for (int i = segs.Length - 1; i >= 1; i--)
            {
                if (segs[i - 1].Equals("people", StringComparison.OrdinalIgnoreCase) &&
                    Regex.IsMatch(segs[i], @"^\d+$"))
                {
                    return segs[i];
                }
            }

            var allNums = filtered.Where(seg => Regex.IsMatch(seg, @"^\d+$"))
                                  .OrderByDescending(seg => seg.Length)
                                  .ToList();
            if (allNums.Count > 0) return allNums[0];

            return filtered.Last();
        }

        // ========== LỆNH ==========
        public static async Task HandleAddSingleUidAsync(ITelegramBotClient bot, long chatId, long telegramUserId, string messageText, DatabaseService db, CancellationToken ct)
        {
            try
            {
                var content = messageText.Substring(5).Trim();
                var parts = content.Split('|', StringSplitOptions.RemoveEmptyEntries)
                                   .Select(p => p.Trim())
                                   .ToArray();

                if (parts.Length < 2)
                {
                    await bot.SendMessage(chatId,
                        "❌ Sai định dạng. Ví dụ:\n<code>/add 100012345678901 VIP khách | 50000</code>\n" +
                        "Hoặc dùng username/link: <code>/add https://www.facebook.com/maitrungluan VIP | 50000</code>",
                        parseMode: ParseMode.Html, cancellationToken: ct);
                    return;
                }

                var firstPart = parts[0];
                var firstSpaceIndex = firstPart.IndexOf(' ');

                if (firstSpaceIndex == -1)
                {
                    await bot.SendMessage(chatId,
                        "❌ Thiếu ghi chú. Ví dụ:\n<code>/add 100012345678901 VIP khách | 50000</code>",
                        parseMode: ParseMode.Html, cancellationToken: ct);
                    return;
                }

                // Lấy "INPUT" (id/username/link) rồi chuẩn hoá
                var rawInput = firstPart[..firstSpaceIndex].Trim();
                var uidPart = ExtractFacebookKey(rawInput);

                if (string.IsNullOrEmpty(uidPart))
                {
                    await bot.SendMessage(chatId, "❌ Không lấy được UID/username từ input bạn gửi.", cancellationToken: ct);
                    return;
                }

                var notePart = firstPart[(firstSpaceIndex + 1)..].Trim();
                var pricePart = parts[1];

                // ✅ Check live ngay và upsert để lưu + biết trạng thái trước đó
                var statusStr = await CheckLiveUid.CheckLiveAsync(uidPart);
                var isLive = string.Equals(statusStr, "live", StringComparison.OrdinalIgnoreCase);

                var (tracked, created, previousIsLive) = await db.UpsertTrackedUidAsync(
                    telegramUserId, uidPart, notePart, pricePart, isLive);

                var statusText = isLive ? "✅ <b>LIVE</b>" : "❌ <b>DIE</b>";
                var newOrUpdate = created ? "thêm mới" : "cập nhật";

                await bot.SendMessage(chatId,
                    $"✅ Đã {newOrUpdate} <code>{WebUtility.HtmlEncode(uidPart)}</code>\n" +
                    $"📝 {WebUtility.HtmlEncode(notePart)} | 💰 {WebUtility.HtmlEncode(pricePart)}\n" +
                    $"📡 Trạng thái hiện tại: {statusText}",
                    parseMode: ParseMode.Html, cancellationToken: ct);

                // 🔔 Nếu vừa chuyển DIE → LIVE thì báo hồi sinh
                if (previousIsLive.HasValue && previousIsLive.Value == false && isLive)
                {
                    await SendDieToLiveNoticeAsync(
                        bot,
                        chatId,
                        tracked.Uid,
                        tracked.Note ?? "",
                        tracked.Price ?? "",
                        tracked.LastStatusChange,   // thường là "vừa xong"
                        ct);
                }

                // 🔔 Nếu vừa chuyển LIVE → DIE thì báo DIE
                if (previousIsLive.HasValue && previousIsLive.Value == true && !isLive)
                {
                    await SendLiveToDieNoticeAsync(
                        bot,
                        chatId,
                        tracked.Uid,
                        tracked.Note ?? "",
                        tracked.Price ?? "",
                        tracked.LastStatusChange,   // thường là "vừa xong"
                        ct);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in HandleAddSingleUidAsync: {ex.Message}");
                await bot.SendMessage(chatId, "❌ Lỗi khi thêm UID.", cancellationToken: ct);
            }
        }

        public static async Task HandleViewUidListAsync(ITelegramBotClient bot, long chatId, long telegramUserId, DatabaseService db, CancellationToken ct)
        {
            var list = await db.GetTrackedUidsAsync(telegramUserId);

            if (list.Count == 0)
            {
                await bot.SendMessage(chatId, "📭 Chưa có UID nào được theo dõi.", cancellationToken: ct);
                return;
            }

            var text = "📋 <b>Danh sách UID đang theo dõi</b>\n\n";
            int i = 1;
            foreach (var item in list)
            {
                var status = item.IsLive ? "✅ LIVE" : "❌ DIE";
                var changed = item.LastStatusChange.HasValue ? $" | 🔁 {item.LastStatusChange.Value:MM/dd HH:mm}" : "";
                text += $"{i++}. 🆔 <code>{item.Uid}</code> - {status}\n   📝 {WebUtility.HtmlEncode(item.Note)} | 💰 {WebUtility.HtmlEncode(item.Price)} | ⏱ {item.LastChecked:MM/dd HH:mm}{changed}\n";
            }

            await bot.SendMessage(chatId, text, parseMode: ParseMode.Html, cancellationToken: ct);
        }

        public static async Task SendHelpMessageAsync(ITelegramBotClient bot, long chatId, CancellationToken ct)
        {
            var helpText =
                "📖 <b>Hướng dẫn sử dụng bot theo dõi UID</b>\n\n" +
                "➕ <b>Thêm UID:</b>\n" +
                "• Lệnh: <code>/add INPUT | ghi chú | giá</code>\n" +
                "• INPUT có thể là ID (1000...), username (maitrungluan) hoặc link facebook\n" +
                "• Ví dụ: <code>/add https://www.facebook.com/maitrungluan VIP | 50000</code>\n\n" +
                "📋 <b>Danh sách UID:</b>\n" +
                "• Lệnh: <code>/list</code>\n" +
                "• Xem tất cả UID đang theo dõi và trạng thái LIVE/DIE mới nhất\n\n" +
                "📊 <b>Thống kê:</b>\n" +
                "• Lệnh: <code>/stats</code>\n" +
                "• Xem tổng UID, số LIVE, số DIE\n\n" +
                "💡 <b>Lưu ý:</b>\n" +
                "• UID phải là số hoặc username hợp lệ; link facebook sẽ được tự tách\n" +
                "• Trạng thái được cập nhật tự động theo lịch\n" +
                "• Bạn có thể recheck thủ công bằng lệnh <code>/recheck</code>\n";

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[] { InlineKeyboardButton.WithCallbackData("🔙 Quay lại Menu", "back_to_menu") }
            });

            await bot.SendMessage(chatId, helpText, parseMode: ParseMode.Html, replyMarkup: keyboard, cancellationToken: ct);
        }

        public static async Task SendUserStatsAsync(ITelegramBotClient bot, long chatId, long telegramUserId, DatabaseService db, CancellationToken ct)
        {
            var tracked = await db.GetTrackedUidsAsync(telegramUserId);

            DateTime? v = tracked.Count > 0
                ? tracked.Min(x => (DateTime?)x.LastChecked)
                : null;
            DateTime? firstUseUtc = v;
            string usedFor = "";
            if (firstUseUtc.HasValue)
            {
                var span = DateTime.UtcNow - firstUseUtc.Value;
                if (span < TimeSpan.Zero) span = TimeSpan.Zero;

                string Format(TimeSpan t)
                {
                    if (t.TotalMinutes < 1) return "vừa xong";
                    var parts = new List<string>();
                    if (t.Days > 0) parts.Add($"{t.Days} ngày");
                    if (t.Hours > 0) parts.Add($"{t.Hours} giờ");
                    if (t.Minutes > 0) parts.Add($"{t.Minutes} phút");
                    return string.Join(" ", parts);
                }

                usedFor = $"🕒 <b>Đã dùng:</b> {Format(span)} (từ {firstUseUtc.Value:yyyy-MM-dd HH:mm} UTC)\n\n";
            }

            var statsText =
                "📊 <b>Thống kê của bạn</b>\n\n" +
                usedFor +
                $"🔢 <b>Tổng UID đang theo dõi:</b> {tracked.Count}";

            await bot.SendMessage(chatId, statsText, parseMode: ParseMode.Html, cancellationToken: ct);
        }

        public static async Task SendUserHistoryAsync(ITelegramBotClient bot, long chatId, long telegramUserId, DatabaseService db, CancellationToken ct)
        {
            var history = await db.GetTrackedUidsAsync(telegramUserId);
            var historyText = "📜 <b>Lịch sử kiểm tra gần đây</b> (10 lần gần nhất)\n\n";

            if (history.Count == 0)
            {
                historyText += "Chưa có dữ liệu. Hãy bắt đầu kiểm tra Facebook ID để thấy lịch sử tại đây!";
            }
            else
            {
                foreach (var check in history.Take(10))
                {
                    var status = check.IsLive ? "✅ LIVE" : "❌ DIE";
                    var date = check.LastChecked.ToString("MM/dd HH:mm");
                    historyText += $"🆔 <code>{WebUtility.HtmlEncode(check.Uid)}</code> - {status} - {date}\n";
                }
            }

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[] { InlineKeyboardButton.WithCallbackData("🔙 Quay lại Menu", "back_to_menu") }
            });

            await bot.SendMessage(chatId, historyText, parseMode: ParseMode.Html, replyMarkup: keyboard, cancellationToken: ct);
        }
    }
}
