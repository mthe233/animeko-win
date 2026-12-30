using System.Text.Json;
using AnimekoWin.Contracts;
using AnimekoWin.Models;

namespace AnimekoWin.Services;

/// <summary>观看历史：启动时读入内存，写入原子替换。组合根保证单例。</summary>
public sealed class HistoryStore : IHistoryStore
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AnimekoWin", "history.json");

    private readonly object _gate = new();
    private readonly Dictionary<string, WatchRecord> _records = new();
    private bool _loaded;

    public IReadOnlyList<WatchRecord> All()
    {
        EnsureLoaded();
        lock (_gate)
            return _records.Values.OrderByDescending(r => r.UpdatedAt).ToList();
    }

    private void EnsureLoaded()
    {
        if (_loaded) return;
        lock (_gate)
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                if (!File.Exists(FilePath)) return;
                var list = JsonSerializer.Deserialize<List<WatchRecord>>(File.ReadAllText(FilePath));
                if (list is null) return;
                foreach (var r in list)
                    if (!string.IsNullOrEmpty(r.Key)) _records[r.Key] = r;
            }
            catch (Exception) { /* 损坏文件不阻塞启动 */ }
        }
    }

    public WatchRecord Upsert(PlayRequest req, double position, double duration)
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
        lock (_gate) { _records[rec.Key] = rec; Flush(); }
        return rec;
    }

    public void Delete(string key)
    {
        EnsureLoaded();
        lock (_gate) { if (_records.Remove(key)) Flush(); }
    }

    public void Clear()
    {
        EnsureLoaded();
        lock (_gate) { if (_records.Count > 0) { _records.Clear(); Flush(); } }
    }

    private void Flush()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(_records.Values.ToList()));
            File.Move(tmp, FilePath, true);
        }
        catch (Exception) { /* 写失败不影响播放 */ }
    }
}
