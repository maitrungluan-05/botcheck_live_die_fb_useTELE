using System;
using System.Linq;
using System.Net;                    // WebUtility.HtmlEncode
using System.Threading;              // Mutex
using System.Threading.Tasks;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using CheckLiveBot.Services;

namespace CheckLiveBot
{
    internal class Program
    {
<<<<<<< HEAD
        private static ITelegramBotClient? _botClient;
        private static CancellationTokenSource? _cts;
        private static DatabaseService? _databaseService;
        private static AuthorizationService? _authService;
        private static MessageHandler? _messageHandler;
        private static CallbackQueryHandler? _callbackHandler;

        private static readonly string BotToken = "Nhập Token ở đây nè ô cố";
=======
        private static Mutex? _singleton; // chặn mở trùng app
>>>>>>> 6a6f056 (WIP)

        // ===== Điền token thật vào đây =====
        private static readonly string[] Tokens = new[]
        {
            "8451612974:AAEQxBreo1LSTYFjdWaH5aJLjtGxlav94IA",
            "7800093477:AAEIWI_Wk7JAaPupZ7Zkhvgf7HetOFESkrY",
            "8381363700:AAFBSNfM5rv0zdRNBLvIGh3OhdwlpXtPy4o",
            "7161920088:AAHbueHOVCdNsBSa1Cs6HaLgN102vueMTFs",
            "8136069788:AAGYWzrzbJy4Cl5N5YXqZZO1Lb1CXVF3UL8",
            "8181541532:AAGRuF5EPtn3PJIN8Ul5_r_KPeb4QXhKoRM",
            "8348298540:AAHLeDC4blWRx19G_kkmn1dBHu8kNw62oWw",
            "8471376808:AAHbaLkEIk38jNp_J_6xGGMEVoQAixw4OGw",
            "8210968543:AAFnPSElIPHC3l2adaS4aCP9YolutGAJ7oU"
        };

        static async Task Main(string[] args)
        {
            // Chặn double-run toàn app (tránh getUpdates conflict khi lỡ chạy 2 lần)
            bool createdNew;
            _singleton = new Mutex(initiallyOwned: true, name: "Global\\CheckLiveDieBot_Singleton", createdNew: out createdNew);
            if (!createdNew)
            {
                Console.WriteLine("Another instance is already running. Exit.");
                return;
            }

            // Tạo & chạy từng bot song song
            var runners = Tokens.Select(RunBotAsync).ToArray();
            await Task.WhenAll(runners);
        }

        private static async Task RunBotAsync(string botToken)
        {
            var bot = new TelegramBotClient(botToken);
            var cts = new CancellationTokenSource();

            // Lấy username bot để đặt DB riêng (mỗi bot 1 file → không đụng nhau)
            var me = await bot.GetMe();
            var botKey = me.Username ?? "bot";
            var dbPath = $"checkLiveBot_{botKey}.db";

            var db = new DatabaseService(dbPath);
            await db.InitializeDatabaseAsync();

            var auth = new AuthorizationService(db);
            var msgHandler = new MessageHandler(db, auth);
            var cbHandler = new CallbackQueryHandler(db, auth);

            bot.StartReceiving(
                async (client, update, ct) =>
                {
                    try
                    {
                        if (update.Type == UpdateType.Message && update.Message?.Text != null)
                        {
                            await msgHandler.ProcessAsync(client, update.Message, ct);
                        }
                        else if (update.Type == UpdateType.CallbackQuery && update.CallbackQuery != null)
                        {
                            await cbHandler.ProcessAsync(client, update.CallbackQuery, ct);
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[{botKey}] Handle update error: {ex.Message}");
                    }
                },
                (client, ex, ct) =>
                {
                    Console.WriteLine($"[{botKey}] Polling error: {ex.Message}");
                    return Task.CompletedTask;
                },
                new ReceiverOptions { AllowedUpdates = Array.Empty<UpdateType>() },
                cts.Token
            );

            Console.WriteLine($"[{botKey}] Bot started. DB: {dbPath}");

            // Cron loop riêng cho từng bot
            _ = Task.Run(() => CronLoop(botKey, bot, db, cts.Token));

            // Giữ bot này sống
            await Task.Delay(Timeout.Infinite, cts.Token);
        }

        // ========= Cron per-bot: quét & gửi khi đổi trạng thái =========
        private static async Task CronLoop(string botKey, ITelegramBotClient bot, DatabaseService db, CancellationToken ct)
        {
            var interval = TimeSpan.FromMinutes(5);

            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var all = await db.GetAllTrackedUidsAsync();
                    var now = DateTime.UtcNow;

                    foreach (var item in all)
                    {
                        if (ct.IsCancellationRequested) break;

                        string statusStr;
                        try
                        {
                            statusStr = await CheckLiveUid.CheckLiveAsync(item.Uid);
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"[{botKey}] Cron item error ({item.Uid}): {ex.Message}");
                            continue;
                        }

                        bool? isLiveNow =
                            string.Equals(statusStr, "live", StringComparison.OrdinalIgnoreCase) ? true :
                            string.Equals(statusStr, "die",  StringComparison.OrdinalIgnoreCase) ? false :
                            (bool?)null;

                        if (isLiveNow is null)
                        {
                            // "error" hoặc không xác định -> bỏ qua để tránh báo sai
                            continue;
                        }

                        bool stateChanged = isLiveNow.Value != item.IsLive;

                        // Cập nhật DB
                        await db.UpdateStatusAsync(item.Id, isLiveNow.Value, now, updateStatusChange: stateChanged);

                        // Chỉ gửi khi THỰC SỰ đổi trạng thái
                        if (stateChanged)
                        {
                            // Tạo preview để format card (khỏi reload)
                            var preview = item;
                            preview.IsLive = isLiveNow.Value;
                            preview.LastChecked = now;
                            preview.LastStatusChange = now;
                            preview.LastStatus = isLiveNow.Value ? "LIVE" : "DIE";

                            var msg = BuildDetailMessage(preview);

                            try
                            {
                                await bot.SendMessage(item.User.TelegramUserId, msg,
                                    parseMode: ParseMode.Html, cancellationToken: ct);
                                try { await db.SetLastNotifiedStatusAsync(item.Id, isLiveNow.Value); } catch { /* optional */ }
                            }
                            catch (Telegram.Bot.Exceptions.ApiRequestException apiEx)
                            {
                                Console.WriteLine($"[{botKey}] Notify failed to chat {item.User.TelegramUserId}: {apiEx.Message}");
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[{botKey}] Cron sweep error: {ex.Message}");
                }

                try { await Task.Delay(interval, ct); } catch { /* ignore */ }
            }
        }

        // ===== Helpers hiển thị (UTC+7) =====
        private static string FormatVnTime(DateTime utc)
        {
            try
            {
                // Windows: "SE Asia Standard Time" = UTC+7
                var tz = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
                var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), tz);
                return local.ToString("dd/MM HH:mm");
            }
            catch { return utc.ToString("dd/MM HH:mm") + " UTC"; }
        }

        private static string BuildDetailMessage(Models.TrackedUid item)
        {
            var uid   = WebUtility.HtmlEncode(item.Uid);
            var note  = WebUtility.HtmlEncode(item.Note ?? "");
            var price = WebUtility.HtmlEncode(item.Price ?? "");
            var icon  = item.IsLive ? "✅ LIVE" : "❌ DIE";

            var checkedAt = FormatVnTime(item.LastChecked);
            var changedAt = item.LastStatusChange.HasValue ? FormatVnTime(item.LastStatusChange.Value) : null;

            var msg = $"✅ Đã cập nhật <code>{uid}</code>\n" +
                      $"📝 {note} | 💰 {price}\n" +
                      $"📡 Trạng thái hiện tại: {icon}\n" +
                      $"⏱ Lúc: {checkedAt} (UTC+7)";
            if (changedAt != null) msg += $"\n🔁 Đổi trạng thái: {changedAt} (UTC+7)";
            return msg;
        }
    }
<<<<<<< HEAD

=======
>>>>>>> 6a6f056 (WIP)
}
