using System;
using System.ComponentModel.DataAnnotations;

namespace CheckLiveBot.Models
{
    public class TrackedUid
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int UserId { get; set; }

        [Required]
        [MaxLength(50)] // nới lên để đủ cho UID/username dài
        public string Uid { get; set; } = string.Empty;

        public string? Note { get; set; }
        public string? Price { get; set; }

        [Required]
        public bool IsLive { get; set; }

        public DateTime LastChecked { get; set; } = DateTime.UtcNow;

        // Trạng thái dạng text hiển thị (LIVE/DIE/unknown)
        [MaxLength(10)]
        public string LastStatus { get; set; } = "unknown";

        // ✅ lần cuối đổi trạng thái (LIVE<->DIE)
        public DateTime? LastStatusChange { get; set; }

        // ✅ lần cuối đã gửi thông báo với trạng thái nào (null = chưa gửi)
        public bool? LastNotifiedStatus { get; set; }

        public User User { get; set; } = null!;
    }
}
