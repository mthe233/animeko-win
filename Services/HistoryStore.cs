using System.Text.Json;
using AnimekoWin.Models;

namespace AnimekoWin.Services;

/// <summary>观看历史本地 JSON 文件，启动时读入内存，写入原子替换。</summary>
public static class HistoryStore
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AnimekoWin", "history.json");

    private static readonly object Gate = new();
    private static readonly Dictionary<string, WatchRecord> Records = new();
    private static bool _loaded;

    public static IReadOnlyList<WatchRecord> All()
    {
        EnsureLoaded();
        lock (Gate)
            return Records.Values.OrderByDescending(r => r.UpdatedAt).ToList();
    }

    private static void EnsureLoaded()
    {
        if (_loaded) return;
        lock (Gate)
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                if (!File.Exists(FilePath)) return;
                var list = JsonSerializer.Deserialize<List<WatchRecord>>(File.ReadAllText(FilePath));
                if (list is null) return;
                foreach (var r in list)
                    if (!string.IsNullOrEmpty(r.Key)) Records[r.Key] = r;
            }
            catch (Exception) { /* 损坏文件不阻塞启动 */ }
        }
    }

    public static WatchRecord Upsert(PlayRequest req, double position, double duration)
    {
        EnsureLoaded();
        var rec = new WatchRecord
        {
            Key = $"{req.SubjectId}:{req.Ep}:{req.Source}",
            SubjectId = req.SubjectId,
            Title = req.Title,
            Ep = req.Ep,
            Source = req.Source,
            Position = Math.Round(position, 2),
            Duration = Math.Round(duration, 2),
            UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        };
        lock (Gate) { Records[rec.Key] = rec; Flush(); }
        return rec;
    }

    public static void Delete(string key)
    {
        EnsureLoaded();
        lock (Gate) { if (Records.Remove(key)) Flush(); }
    }

    public static void Clear()
    {
        EnsureLoaded();
        lock (Gate) { if (Records.Count > 0) { Records.Clear(); Flush(); } }
    }

    private static void Flush()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(Records.Values.ToList()));
            File.Move(tmp, FilePath, true);
        }
        catch (Exception) { /* 写失败不影响播放 */ }
    }
}
