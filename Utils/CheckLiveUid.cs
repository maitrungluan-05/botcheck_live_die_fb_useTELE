using System.Net.Http;
using System.Threading.Tasks;

namespace CheckLiveBot
{
    /// <summary>
    /// Hàm check LIVE/DIE đơn giản qua graph.facebook (ảnh profile redirect=false).
    /// Trả về: "live" | "die" | "error" (KHÔNG trả null để tránh crash).
    /// </summary>
    public static class CheckLiveUid
    {
        public static async Task<string> CheckLiveAsync(string uid)
        {
            try
            {
                using var httpClient = new HttpClient();
                httpClient.DefaultRequestHeaders.Connection.Add("keep-alive");
                httpClient.DefaultRequestHeaders.Add("User-Agent",
                    "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/120 Safari/537.36");
                httpClient.DefaultRequestHeaders.Accept.ParseAdd(
                    "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");

                var resp = await httpClient.GetAsync($"https://graph.facebook.com/{uid}/picture?redirect=false");
                var body = await resp.Content.ReadAsStringAsync();

                if (!string.IsNullOrEmpty(body))
                {
                    // Heuristic: có height/width là còn ảnh -> coi là LIVE
                    return (body.Contains("height") && body.Contains("width")) ? "live" : "die";
                }
            }
            catch
            {
                // ignore network errors
            }

            return "error";
        }
    }
}
