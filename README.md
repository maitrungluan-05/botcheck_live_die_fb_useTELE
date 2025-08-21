# 🤖 CheckLiveBot — Facebook UID Tracker

Bot Telegram giúp theo dõi trạng thái **LIVE / DEAD** của Facebook UID nhanh gọn, hỗ trợ nhập **ID / username / link** và quản lý danh sách theo dõi một cách linh hoạt.

![.NET 9](https://img.shields.io/badge/.NET-9.0-purple)
![Telegram Bot](https://img.shields.io/badge/Telegram-Bot-blue)
![SQLite](https://img.shields.io/badge/Database-SQLite-green)
![C#](https://img.shields.io/badge/Language-C%23-orange)

---

## ✨ Tính năng nổi bật

- 🔎 **Kiểm tra trạng thái** UID theo thời gian thực (LIVE/DEAD)
- ➕ **Quản lý danh sách**: thêm UID kèm ghi chú & giá; xem danh sách, lịch sử, thống kê
- 🧠 **Nhập linh hoạt**: chấp nhận **ID**, **username**, hoặc **link Facebook**
  - Ví dụ hợp lệ:
    - `100035955261664`
    - `maitrungluann` hoặc `@maitrungluann`
    - `https://www.facebook.com/maitrungluann`
    - `https://www.facebook.com/100035955261664`
    - `https://m.facebook.com/profile.php?id=61`
    - `https://www.facebook.com/people/ABC/61/`
- 📈 **Thống kê rõ ràng**: hiển thị **“Đã dùng: … (từ …)”** thay cho đếm ngược thời hạn
- 🧩 **Kiến trúc tách lớp**: `Services` / `Handlers` / `Utils` dễ mở rộng & bảo trì

---

## 🧰 Tech stack

| Công nghệ                 | Mục đích                 |
| ------------------------- | ------------------------ |
| **.NET 9 / C# 12**        | Nền tảng & ngôn ngữ      |
| **Telegram.Bot**          | Kết nối Telegram Bot API |
| **Entity Framework Core** | ORM                      |
| **SQLite**                | CSDL nhẹ, self-contained |

---

## 📦 Cấu trúc dự án

## CheckLiveBot/
├── Database/ # DbContext, cấu hình SQLite
├── Handlers/ # MessageHandler, CallbackQueryHandler, CommandHandler
├── Models/ # User, TrackedUid
├── Services/ # DatabaseService, AuthorizationService (tùy chọn)
├── Utils/ # CheckLiveUid (Graph API checker)
├── Program.cs # Entry point
└── CheckLiveBot.csproj

---

## 🚀 Bắt đầu nhanh

### 1) Chuẩn bị

- Cài .NET SDK 9.x  
  Kiểm tra:
  ```bash
  dotnet --version
  ```

## 2. Lấy token Telegram bot

Vào @BotFather
→ /newbot → nhận token dạng 123456789:AA...

## 3. Cấu hình token

Chọn một trong hai cách:
## Cách A — Hard-code (nhanh nhất)

// Program.cs
private static readonly string BotToken = "123456789:AA....";

## Cách B — Biến môi trường (khuyên dùng khi public)

$env:TELEGRAM_BOT_TOKEN = "123456789:AA...."
dotnet run

Muốn dùng biến môi trường, cập nhật Program.cs để đọc:
Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN")

4. Chạy bot
   dotnet restore
   dotnet build
   dotnet run

Khi thành công sẽ thấy log:
Bot @YourBotName đã khởi động.

Cách dùng (Commands)

/start – mở menu chính

/add INPUT ghi_chú | giá

INPUT có thể là ID / username / link (xem ví dụ phía trên)

Ví dụ: /add https://www.facebook.com/maitrungluann VIP | 50000

/addlist – thêm nhiều dòng (mỗi dòng: INPUT | ghi chú | giá)

/list – xem danh sách đang theo dõi

/stats – xem thống kê (Đã dùng … từ …)

/help – hướng dẫn

🔍 Cách kiểm tra UID

Utils/CheckLiveUid.cs sử dụng Graph API ảnh đại diện:

var res = await httpClient.GetAsync($"https://graph.facebook.com/{uidOrUsername}/picture?redirect=false");
var json = await res.Content.ReadAsStringAsync();
return json.Contains("height") && json.Contains("width") ? "live" : "die";

Gợi ý: với một số trường hợp username, nên bổ sung Access Token hoặc quy đổi username → numeric ID để tăng độ chính xác.

Nhập linh hoạt (ID / username / link)

Hàm tách “khóa Facebook” từ input (đã tích hợp trong CommandHandler):

Nhận diện link facebook.com, m.facebook.com, profile.php?id=..., people/.../ID, v.v.

Ưu tiên numeric ID (nếu có), nếu không sẽ dùng username

Hỗ trợ cả trường hợp số rất ngắn như 61

☁️ Deploy chạy 24/7 (gợi ý)

Render.com, Railway.app, Fly.io, Koyeb: kết nối GitHub, đặt biến môi trường, lệnh chạy dotnet run

Hoặc publish self-contained (Windows): dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
Ghi chú bảo mật

KHÔNG commit bot token lên repo public

Dùng biến môi trường hoặc dotnet user-secrets khi cần publish

Hạn chế in log nhạy cảm (token, cookie, access token)

📞 Liên hệ

Developer

Telegram: @maitrungluanteno

GitHub: @maitrungluan-05

Support

Nhắn Telegram trực tiếp hoặc mở issue trên GitHub

Made with ❤️ by @maitrungluanteno

Nếu project hữu ích, hãy để lại ⭐ giúp repo phát triển!
