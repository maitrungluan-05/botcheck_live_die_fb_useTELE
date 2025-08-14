using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using CheckLiveBot.Services;

namespace CheckLiveBot
{
    internal class Program
    {
        private static ITelegramBotClient? _botClient;
        private static readonly string BotToken = "";
        private static DatabaseService? _databaseService;
        private static CancellationTokenSource _cts;

        static async Task Main(string[] args)
        {

            _databaseService = new DatabaseService();
            await _databaseService.InitializeDatabaseAsync();
            _botClient = new TelegramBotClient(BotToken);

            _cts = new CancellationTokenSource();
            var receiverOptions = new ReceiverOptions
            {
                AllowedUpdates = Array.Empty<UpdateType>() // Nhận tất cả loại update
            };

            _botClient.StartReceiving(
                HandleUpdateAsync,           // Hàm xử lý update
                HandlePollingErrorAsync,     // Hàm xử lý lỗi
                receiverOptions,
                _cts.Token
            );

            var me = await _botClient.GetMe();
            Console.WriteLine($"Bot @{me.Username} đã khởi động.");
            Console.ReadLine();

            _cts.Cancel();
        }

        private static async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
        {
            try
            {

                if (update.Type == UpdateType.Message && update.Message?.Text is { } messageText)
                {
                    await HandleMessageAsync(botClient, update.Message, cancellationToken);
                }
                else if (update.Type == UpdateType.CallbackQuery && update.CallbackQuery is { } callbackQuery)
                {
                    await HandleCallbackQueryAsync(botClient, callbackQuery, cancellationToken);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error handling update: {ex.Message}");
            }
        }

        private static async Task HandleMessageAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
        {
            var chatId = message.Chat.Id;
            var messageText = message.Text!;
            var user = message.From;

            Console.WriteLine($"Received message: '{messageText}' from {user?.FirstName} ({user?.Username}) in chat {chatId}");

            if (!await IsUserAuthorizedAsync(user?.Id ?? 0, user?.Username, user?.FirstName, user?.LastName))
            {
                await SendUnauthorizedMessageAsync(botClient, chatId, cancellationToken);
                return;
            }

            if (messageText.StartsWith("/start"))
            {
                await SendWelcomeMenuAsync(botClient, chatId, user?.FirstName ?? "User", cancellationToken);
            }
            else if (messageText.StartsWith("/stats"))
            {
                await SendUserStatsAsync(botClient, chatId, user?.Id ?? 0, cancellationToken);
            }

            else if (messageText.StartsWith("/history"))
            {
                await SendUserHistoryAsync(botClient, chatId, user?.Id ?? 0, cancellationToken);
            }
            else if (messageText.StartsWith("/add "))
            {
                await HandleAddSingleUidAsync(botClient, chatId, telegramUserId: user?.Id ?? 0, messageText, cancellationToken);
            }

            else if (messageText.StartsWith("/addlist"))
            {
                await botClient.SendMessage(chatId, "📋 Gửi danh sách UID mỗi dòng 1 UID | ghi chú | giá", cancellationToken: cancellationToken);

            }

            else if (messageText.StartsWith("/list"))
            {
                await HandleViewUidListAsync(botClient, chatId, telegramUserId: user?.Id ?? 0, cancellationToken);
            }

            else if (messageText.StartsWith("/help"))
            {
                await SendUidHelpMessageAsync(botClient, chatId, cancellationToken);
            }
            else
            {
                await botClient.SendMessage(
                    chatId: chatId,
                    text: "❌ Sử dụng không đúng lệnh. Dùng /start để xem menu.",
                    cancellationToken: cancellationToken);
            }
        }
        private static async Task SendUidHelpMessageAsync(ITelegramBotClient botClient, long chatId, CancellationToken cancellationToken)
        {
            var text = "📖 <b>Hướng dẫn quản lý UID</b>\n\n" +
                       "• /add <code>UID ghi chú | giá</code> - Thêm UID đơn lẻ\n" +
                       "  Ví dụ: /add 100012345678901 VIP khách | 50000\n\n" +
                       "• /addlist - Thêm danh sách UID (mỗi dòng 1 UID | ghi chú | giá)\n" +
                       "• /list - Xem danh sách UID đang theo dõi\n" +
                       "• /help - Xem hướng dẫn này\n";

            await botClient.SendMessage(chatId, text, parseMode: ParseMode.Html, cancellationToken: cancellationToken);
        }
        private static async Task HandleAddSingleUidAsync(
      ITelegramBotClient botClient,
      long chatId,
      long telegramUserId,
      string messageText,
      CancellationToken cancellationToken)
        {
            try
            {
                var content = messageText.Substring(5).Trim();


                var parts = content.Split('|', StringSplitOptions.RemoveEmptyEntries)
                                   .Select(p => p.Trim())
                                   .ToArray();

                if (parts.Length < 2)
                {
                    await botClient.SendMessage(chatId,
                        "❌ Sai định dạng. Ví dụ:\n<code>/add 100012345678901 VIP khách | 50000</code>",
                        parseMode: ParseMode.Html,
                        cancellationToken: cancellationToken);
                    return;
                }

                var firstPart = parts[0];
                var firstSpaceIndex = firstPart.IndexOf(' ');

                if (firstSpaceIndex == -1)
                {
                    await botClient.SendMessage(chatId,
                        "❌ Thiếu ghi chú. Ví dụ:\n<code>/add 100012345678901 VIP khách | 50000</code>",
                        parseMode: ParseMode.Html,
                        cancellationToken: cancellationToken);
                    return;
                }

                var uidPart = firstPart.Substring(0, firstSpaceIndex).Trim();
                var notePart = firstPart.Substring(firstSpaceIndex + 1).Trim();
                var pricePart = parts[1];

                var isLive = await CheckLiveUid.CheckLiveAsync(uidPart) == "live";

                await _databaseService.SaveOrUpdateTrackedUidAsync(
                    telegramUserId, uidPart, notePart, pricePart, isLive);

                await botClient.SendMessage(chatId,
                    $"✅ Đã thêm UID <code>{uidPart}</code> với ghi chú \"{notePart}\" và giá {pricePart}",
                    parseMode: ParseMode.Html,
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in HandleAddSingleUidAsync: {ex.Message}");
                await botClient.SendMessage(chatId, "❌ Lỗi khi thêm UID.", cancellationToken: cancellationToken);
            }
        }

        private static async Task HandleViewUidListAsync(ITelegramBotClient botClient, long chatId, long telegramUserId, CancellationToken cancellationToken)
        {
            var list = await _databaseService.GetTrackedUidsAsync(telegramUserId);

            if (list.Count == 0)
            {
                await botClient.SendMessage(chatId, "📭 Chưa có UID nào được theo dõi.", cancellationToken: cancellationToken);
                return;
            }

            var text = "📋 <b>Danh sách UID đang theo dõi</b>\n\n";
            int i = 1;
            foreach (var item in list)
            {
                var status = item.IsLive ? "✅ LIVE" : "❌ DEAD";
                text += $"{i++}. 🆔 <code>{item.Uid}</code> - {status}\n   📝 {item.Note} | 💰 {item.Price} | ⏱ {item.LastChecked:MM/dd HH:mm}\n";
            }

            await botClient.SendMessage(chatId, text, parseMode: ParseMode.Html, cancellationToken: cancellationToken);
        }

        private static async Task<bool> IsUserAuthorizedAsync(long telegramUserId, string? username, string? firstName, string? lastName)
        {

            if (_databaseService == null || telegramUserId == 0) return false;

            var user = await _databaseService.GetUserByTelegramIdAsync(telegramUserId);

            if (user == null)
            {
                // Lần đầu dùng → tạo user với trial 5 ngày
                await _databaseService.CreateOrUpdateUserAsync(telegramUserId, username, 5);
                return true; 
            }
            else
            {
                // Cập nhật info nếu cần
                //await _databaseService.CreateOrUpdateUserAsync(telegramUserId, username, firstName, lastName);
                return await _databaseService.IsUserActiveAsync(telegramUserId);
            }
        }

        private static async Task SendUnauthorizedMessageAsync(ITelegramBotClient botClient, long chatId, CancellationToken cancellationToken)
        {
            var text = "🚫 <b>Hết hạn truy cập</b>\n\n" +
           "Liên hệ admin để gia hạn quyền sử dụng bot.\n\n" +
           "📞 Contact: @imhiendev";

            await botClient.SendMessage(
                chatId: chatId,
                text: text,
                parseMode: ParseMode.Html,
                cancellationToken: cancellationToken);
        }

        private static async Task HandleCallbackQueryAsync(ITelegramBotClient botClient, CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var chatId = callbackQuery.Message!.Chat.Id;
            var telegramUserId = callbackQuery.From.Id;

            await botClient.AnswerCallbackQuery(callbackQuery.Id, cancellationToken: cancellationToken);

            switch (callbackQuery.Data)
            {
                case "add_uid":
                    await botClient.SendMessage(
                        chatId: chatId,
                        text: "📝 Hãy nhập theo định dạng:\n<code>/add UID | ghi chú | giá</code>\n\nVí dụ:\n<code>/add 100012345678901 VIP khách | 50000</code>",
                        parseMode: ParseMode.Html,
                        cancellationToken: cancellationToken);
                    break;

                case "list_uids":
                    await HandleViewUidListAsync(botClient, chatId, telegramUserId, cancellationToken);
                    break;

                case "stats":
                    await SendUserStatsAsync(botClient, chatId, telegramUserId, cancellationToken);
                    break;

                case "help":
                    await SendHelpMessageAsync(botClient, chatId, cancellationToken);
                    break;

                case "back_to_menu":
                    await SendWelcomeMenuAsync(botClient, chatId, callbackQuery.From.FirstName ?? "User", cancellationToken);
                    break;
            }
        }

        private static async Task SendWelcomeMenuAsync(ITelegramBotClient botClient, long chatId, string userName, CancellationToken cancellationToken)
        {
            var welcomeText =
                $"🎯 <b>Chào mừng {System.Net.WebUtility.HtmlEncode(userName)}!</b>\n\n" +
                "Bot này giúp bạn <b>theo dõi trạng thái UID Facebook</b>.\n" +
                "Bạn có thể thêm UID và xem trạng thái LIVE/DEAD được cập nhật tự động.\n\n" +
                "📱 <b>Tính năng:</b>\n" +
                "• Thêm UID vào danh sách theo dõi\n" +
                "• Xem danh sách UID đang theo dõi\n" +
                "• Xem thống kê LIVE/DEAD\n" +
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

            await botClient.SendMessage(
                chatId: chatId,
                text: welcomeText,
                parseMode: ParseMode.Html,
                replyMarkup: keyboard,
                cancellationToken: cancellationToken);
        }

        private static async Task SendHelpMessageAsync(ITelegramBotClient botClient, long chatId, CancellationToken cancellationToken)
        {
            var helpText =
                "📖 <b>Hướng dẫn sử dụng bot theo dõi UID</b>\n\n" +
                "➕ <b>Thêm UID:</b>\n" +
                "• Lệnh: <code>/add UID | ghi chú | giá</code>\n" +
                "• Ví dụ: <code>/add 100012345678901 VIP khách | 50000</code>\n\n" +
                "📋 <b>Danh sách UID:</b>\n" +
                "• Lệnh: <code>/list</code>\n" +
                "• Xem tất cả UID đang theo dõi và trạng thái LIVE/DEAD mới nhất\n\n" +
                "📊 <b>Thống kê:</b>\n" +
                "• Lệnh: <code>/stats</code>\n" +
                "• Xem tổng UID, số LIVE, số DEAD và ngày hết hạn sử dụng bot\n\n" +
                "💡 <b>Lưu ý:</b>\n" +
                "• UID phải là số, dài 10–20 ký tự\n" +
                "• Trạng thái được cập nhật tự động theo lịch\n" +
                "• Bạn có thể recheck thủ công bằng lệnh <code>/recheck</code>\n";

            var keyboard = new InlineKeyboardMarkup(new[]
            {
        new[]
        {
            InlineKeyboardButton.WithCallbackData("🔙 Quay lại Menu", "back_to_menu"),
        }
    });

            await botClient.SendMessage(
                chatId: chatId,
                text: helpText,
                parseMode: ParseMode.Html,
                replyMarkup: keyboard,
                cancellationToken: cancellationToken);
        }


        private static async Task SendUserStatsAsync(ITelegramBotClient botClient, long chatId, long telegramUserId, CancellationToken cancellationToken)
        {
            if (_databaseService == null) return;

            var user = await _databaseService.GetUserByTelegramIdAsync(telegramUserId);
            var tracked = await _databaseService.GetTrackedUidsAsync(telegramUserId);

            var expiryInfo = user != null
                ? $"📅 <b>Hết hạn:</b> {user.ExpiryDate:yyyy-MM-dd HH:mm} UTC\n" +
                  $"⏰ <b>Còn lại:</b> {Math.Max(0, (user.ExpiryDate - DateTime.UtcNow).Days)} ngày\n\n"
                : "";

            var statsText =
                "📊 <b>Thống kê của bạn</b>\n\n" +
                expiryInfo +
                $"🔢 <b>Tổng UID đang theo dõi:</b> {tracked.Count}";

            await botClient.SendMessage(
                chatId: chatId,
                text: statsText,
                parseMode: ParseMode.Html,
                cancellationToken: cancellationToken);
        }


        private static async Task SendUserHistoryAsync(ITelegramBotClient botClient, long chatId, long telegramUserId, CancellationToken cancellationToken)
        {
            if (_databaseService == null) return;

            var history = await _databaseService.GetTrackedUidsAsync(telegramUserId);

            var historyText = "📜 <b>Lịch sử kiểm tra gần đây</b> (10 lần gần nhất)\n\n";

            if (history.Count == 0)
            {
                historyText += "Chưa có dữ liệu. Hãy bắt đầu kiểm tra Facebook ID để thấy lịch sử tại đây!";
            }
            else
            {
                foreach (var check in history)
                {
                    var status = check.IsLive ? "✅ LIVE" : "❌ DEAD";
                    var date = check.LastChecked.ToString("MM/dd HH:mm");
                    historyText += $"🆔 <code>{System.Net.WebUtility.HtmlEncode(check.Uid)}</code> - {status} - {date}\n";
                }
            }

            var keyboard = new InlineKeyboardMarkup(new[]
            {
        new[]
        {
            InlineKeyboardButton.WithCallbackData("🔙 Quay lại Menu", "back_to_menu"),
        }
    });

            await botClient.SendMessage(
                chatId: chatId,
                text: historyText,
                parseMode: ParseMode.Html,
                replyMarkup: keyboard,
                cancellationToken: cancellationToken);
        }


        private static Task HandlePollingErrorAsync(ITelegramBotClient botClient, Exception exception, CancellationToken cancellationToken)
        {
            Console.WriteLine($"Polling error: {exception.Message}");
            return Task.CompletedTask;
        }
    }
}