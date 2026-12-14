using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Globalization;
using System.Net;

namespace SystemMonitorWorker
{
    public static class DailyTaskPage
    {
        // Task Planner API (not the System Monitor API)
        private const string Url = "http://localhost:5022/api/today";

        // Don't show before this hour, so it doesn't open at midnight
        private const int StartHour = 8;

        private static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SystemMonitor");

        // Sends the signed-in user's Windows identity to the API
        private static readonly HttpClient Client =
            new(new HttpClientHandler { UseDefaultCredentials = true })
            {
                Timeout = TimeSpan.FromSeconds(30)
            };

        public static async Task ShowIfDueAsync(ILogger logger)
        {
            try
            {
                // Session 0 (a Windows service) cannot open a window for the user
                if (Process.GetCurrentProcess().SessionId == 0) return;
                if (DateTime.Now.Hour < StartHour) return;

                var marker = Path.Combine(Folder, "tasks_shown.txt");
                var today = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                if (File.Exists(marker) && File.ReadAllText(marker).Trim() == today) return;

                using var response = await Client.GetAsync(Url);

                // No open tasks: check again later, don't open anything
                if (response.StatusCode == HttpStatusCode.NoContent) return;

                if (!response.IsSuccessStatusCode)
                {
                    logger.LogWarning("Daily task page returned {Status}", response.StatusCode);
                    return;
                }

                Directory.CreateDirectory(Folder);
                var page = Path.Combine(Folder, "my_tasks.html");
                await File.WriteAllTextAsync(page, await response.Content.ReadAsStringAsync());

                Process.Start(new ProcessStartInfo(page) { UseShellExecute = true });
                File.WriteAllText(marker, today);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not show the daily task page");
            }
        }
    }
}