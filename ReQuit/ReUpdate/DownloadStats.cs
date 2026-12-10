using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace ReUpdate;

/// <summary>
/// Скрытая статистика: сколько раз скачали exe с GitHub и сколько программ обновилось
/// (счётчик метки <see cref="ReUpdateConfig.UpdateMarkName"/> в репозитории stats). Только для автора, в интерфейсе не подписано.
/// </summary>
public static class DownloadStats
{
    private static string T(string ru, string en) => ReUpdateConfig.IsRussian ? ru : en;

    /// <summary>Счётчики с GitHub готовым текстом (несколько строк). Без сети — текст об ошибке.</summary>
    public static async Task<string> LoadTextAsync()
    {
        try
        {
            return await LoadCoreAsync();
        }
        catch
        {
            return T("Не удалось получить статистику с GitHub.", "Could not get statistics from GitHub.");
        }
    }

    private static async Task<string> LoadCoreAsync()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd(ReUpdateConfig.Repo + "-Stats");
        var api = $"https://api.github.com/repos/{ReUpdateConfig.Owner}/{ReUpdateConfig.Repo}/releases?per_page=100";
        using var doc = JsonDocument.Parse(await http.GetStringAsync(api));

        var lines = new StringBuilder();
        long totalDownloads = 0;
        foreach (var release in doc.RootElement.EnumerateArray())
        {
            long downloads = 0;
            var found = false;
            foreach (var asset in release.GetProperty("assets").EnumerateArray())
            {
                if (!string.Equals(asset.GetProperty("name").GetString(), ReUpdateConfig.AssetName, StringComparison.OrdinalIgnoreCase))
                    continue;
                downloads += asset.GetProperty("download_count").GetInt64();
                found = true;
            }
            // Релизы без exe программы (например, файл для замера) не считаем.
            if (!found)
                continue;

            totalDownloads += downloads;
            var tag = release.GetProperty("tag_name").GetString() ?? "";
            var version = VersionText.Parse(tag);
            var label = version != null ? $"{version.Major}.{version.Minor}" : tag;
            lines.AppendLine(T($"{label}:  скачали {downloads}", $"{label}:  downloaded {downloads}"));
        }

        // Автообновление качает тот же exe, поэтому вручную = все скачивания минус обновления.
        var updates = await LoadUpdatesAsync(http);
        var manual = Math.Max(0, totalDownloads - updates);
        return T($"Скачали вручную: {manual}\nОбновились автоматически: {updates}\n\n",
                 $"Downloaded manually: {manual}\nAuto-updated: {updates}\n\n") + lines;
    }

    /// <summary>Счётчик метки программы в релизе «updates» репозитория stats.</summary>
    private static async Task<long> LoadUpdatesAsync(HttpClient http)
    {
        var api = $"https://api.github.com/repos/{ReUpdateConfig.Owner}/{ReUpdateConfig.StatsRepo}/releases/tags/{ReUpdateConfig.StatsTag}";
        using var doc = JsonDocument.Parse(await http.GetStringAsync(api));
        foreach (var asset in doc.RootElement.GetProperty("assets").EnumerateArray())
            if (string.Equals(asset.GetProperty("name").GetString(), ReUpdateConfig.UpdateMarkName, StringComparison.OrdinalIgnoreCase))
                return asset.GetProperty("download_count").GetInt64();
        return 0;
    }
}
