using System.Text.Json;
using AnimekoWin.Contracts;
using AnimekoWin.Models;

namespace AnimekoWin.Services;

/// <summary>
/// 在线播放源。数据源来自原项目订阅 sub.creamycake.org/v1/css1.json 里的 girigiri 源
/// （通过 api.animeko.org/v1/subs/proxy 可取得订阅，这里直接固化其 JSON API 端点）。
/// 对外只暴露 ResolveAsync(条目) → 可直接播放的 MP4 直链列表，视图与具体站点完全解耦。
/// </summary>
public sealed class PlaybackSourceProvider : IPlaybackSourceProvider
{
    private const string Api = "https://m3u8.girigirilove.com/api.php/Vod";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultBufferSize = 64 * 1024,
    };

    private static readonly HttpClient Http = new(new SocketsHttpHandler
    {
        MaxConnectionsPerServer = 6,
        ConnectTimeout = TimeSpan.FromSeconds(5),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    })
    { Timeout = TimeSpan.FromSeconds(12) };

    private readonly ICacheStore _cache;

    public PlaybackSourceProvider(ICacheStore cache) => _cache = cache;

    public async Task<PlaySource?> ResolveAsync(SubjectItem subject, CancellationToken ct = default)
    {
        var cached = await _cache.ReadAsync<PlaySource>($"play_{subject.Id}");
        if (cached is { Episodes.Count: > 0 }) return cached;

        foreach (var keyword in Keywords(subject))
        {
            if (ct.IsCancellationRequested) return null;
            var rows = await SearchAsync(keyword, ct);
            var best = PickBest(rows, keyword);
            if (best is null) continue;

            var detail = await DetailAsync(best.VodId, ct);
            var source = Parse(detail, best.VodName);
            if (source is not { Episodes.Count: > 0 }) continue;

            await _cache.WriteAsync($"play_{subject.Id}", source);
            return source;
        }
        return null;
    }

    /// <summary>
    /// 中文名优先、日文名兜底。CMS 的 vod_name 是模糊匹配，长名会直接查不到，
    /// 所以再逐级截出「标点前的首段」「首段短前缀」「去季数后缀」做候选。
    /// PickBest 的阈值负责挡住误匹配（例如「欢迎光临」命中别的番）。
    /// </summary>
    private static IEnumerable<string> Keywords(SubjectItem s)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in new[] { s.NameCn, s.Name })
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var segments = raw.Split("//", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var main = segments.Length > 0 ? segments[0] : raw.Trim();
            var head = System.Text.RegularExpressions.Regex
                .Split(main, @"[!！\[\]【】（）()：:｜|～~\s]+")[0].Trim();
            var noSeason = System.Text.RegularExpressions.Regex
                .Split(main, @"\s+第?\s*[0-9一二三四五六七八九十]+\s*[季期部]")[0].Trim();

            var candidates = new List<string> { main };
            // "//" 后的副标题往往最能区分（例：BanG Dream! MyGO!!!!! // Ave Mujica）
            foreach (var seg in segments.Skip(1))
                if (seg.Length >= 3) candidates.Add(seg);
            if (noSeason.Length >= 3) candidates.Add(noSeason);
            if (head.Length >= 3) candidates.Add(head);
            if (head.Length > 6) candidates.Add(head[..6]);

            foreach (var n in candidates)
                if (n.Length >= 2 && seen.Add(n)) yield return n;
        }
    }

    private static async Task<List<VodRow>> SearchAsync(string keyword, CancellationToken ct)
    {
        var path = $"{Api}/get_list?offset=0&limit=24&vod_name={Uri.EscapeDataString(keyword)}";
        var resp = await Get<VodListResponse>(path, ct);
        return resp is { Info.Rows.Count: > 0 } ? resp.Info.Rows : new List<VodRow>();
    }

    private static async Task<VodDetail?> DetailAsync(int vodId, CancellationToken ct) =>
        (await Get<VodDetailResponse>($"{Api}/get_detail?vod_id={vodId}", ct)) is { Code: 1 } r ? r.Info : null;

    private static async Task<T?> Get<T>(string url, CancellationToken ct) where T : class
    {
        try
        {
            using var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!resp.IsSuccessStatusCode) return null;
            await using var stream = await resp.Content.ReadAsStreamAsync(ct);
            return await JsonSerializer.DeserializeAsync<T>(stream, Json, ct);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return null; }
    }

    /// <summary>归一化后的包含关系 + 字符集 Jaccard，避免匹配到同系列的别部作品。</summary>
    private static VodRow? PickBest(List<VodRow> rows, string keyword)
    {
        var key = Normalize(keyword);
        if (key.Length == 0 || rows.Count == 0) return null;
        VodRow? best = null;
        double bestScore = 0;
        foreach (var r in rows)
        {
            var name = Normalize(r.VodName);
            if (name.Length == 0) continue;
            double score;
            if (name.Contains(key, StringComparison.Ordinal) || key.Contains(name, StringComparison.Ordinal))
                score = 1.0 + 1.0 / (1 + Math.Abs(name.Length - key.Length)); // 包含且长度越接近越好
            else
            {
                var a = new HashSet<char>(key);
                var b = new HashSet<char>(name);
                score = (double)a.Intersect(b).Count() / a.Union(b).Count();
            }
            if (score > bestScore) { bestScore = score; best = r; }
        }
        return bestScore >= 0.55 ? best : null;
    }

    private static string Normalize(string s)
    {
        var sb = new System.Text.StringBuilder(s.Length);
        foreach (var c in s)
        {
            if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }

    /// <summary>苹果 CMS 播放串：线路以 $$$ 分隔，集数以 # 分隔，每集 "名称$直链"。</summary>
    private static PlaySource? Parse(VodDetail? detail, string matchedTitle)
    {
        if (detail is null || string.IsNullOrWhiteSpace(detail.PlayUrl)) return null;

        var channels = detail.PlayFrom.Split("$$$", StringSplitOptions.None);
        var groups = detail.PlayUrl.Split("$$$", StringSplitOptions.None);
        var index = Array.FindIndex(channels, c => c.Contains("chs", StringComparison.OrdinalIgnoreCase));
        if (index < 0 || index >= groups.Length) index = 0;
        if (index >= groups.Length) return null;

        var episodes = new List<PlayEpisode>();
        foreach (var part in groups[index].Split('#', StringSplitOptions.RemoveEmptyEntries))
        {
            var pos = part.IndexOf('$');
            if (pos <= 0) continue;
            var name = part[..pos].Trim();
            var url = part[(pos + 1)..].Trim();
            if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase)) continue;
            episodes.Add(new PlayEpisode
            {
                Sort = int.TryParse(name, out var n) ? n : episodes.Count + 1,
                Name = name,
                Url = url,
            });
        }
        if (episodes.Count == 0) return null;

        return new PlaySource
        {
            Provider = "在线源",
            Channel = index < channels.Length ? channels[index] : "",
            MatchedTitle = matchedTitle,
            Episodes = episodes.OrderBy(e => e.Sort).ToList(),
        };
    }
}
