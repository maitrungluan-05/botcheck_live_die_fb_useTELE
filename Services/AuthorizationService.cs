using System.Threading.Tasks;
using CheckLiveBot.Services;

namespace CheckLiveBot
{
    /// <summary>
    /// Kiểm tra quyền dùng bot. Nếu user chưa có thì tạo user với trial 5 ngày.
    /// </summary>
    public class AuthorizationService
    {
        private readonly DatabaseService _db;

        public AuthorizationService(DatabaseService db) => _db = db;

        public async Task<bool> IsUserAuthorizedAsync(
            long telegramUserId, string? username, string? firstName, string? lastName)
        {
            if (telegramUserId <= 0) return false;

            // Tìm user
            var user = await _db.GetUserByTelegramIdAsync(telegramUserId);

            // Chưa có -> tạo mới (trial 5 ngày)
            if (user == null)
            {
                var display = username ?? firstName ?? lastName; // hiện model User chưa có cột lưu tên
                await _db.CreateOrUpdateUserAsync(telegramUserId, display, trialDays: 5);
                return true;
            }

            // Có rồi -> kiểm tra còn hạn
            return await _db.IsUserActiveAsync(telegramUserId);
        }
    }
}
