using System.Text.Json.Serialization;

namespace AnimekoWin.Models;

// ---------- Ani 服务端 DTO ----------

public sealed class TagItem
{
    public string Name { get; set; } = "";
    public int Count { get; set; }
}

public sealed class EpisodeItem
{
    [JsonPropertyName("episodeId")] public int EpisodeId { get; set; }
    public string Sort { get; set; } = "";
    public string Type { get; set; } = "";
    public string Name { get; set; } = "";
    public string NameCn { get; set; } = "";

    [JsonIgnore]
    public string Display => !string.IsNullOrWhiteSpace(NameCn) ? NameCn :
        (!string.IsNullOrWhiteSpace(Name) ? Name : $"第 {Sort} 集");
}

public sealed class SubjectItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string NameCn { get; set; } = "";
    public string Summary { get; set; } = "";
    public string AirDate { get; set; } = "";
    public string Score { get; set; } = "";
    public int Rank { get; set; }
    public string ImageLarge { get; set; } = "";
    public string ImageThumb { get; set; } = "";
    public List<TagItem> Tags { get; set; } = new();
    public List<string> MetaTags { get; set; } = new();
    public List<EpisodeItem> Episodes { get; set; } = new();

    [JsonIgnore]
    public string Title => !string.IsNullOrWhiteSpace(NameCn) ? NameCn : Name;

    [JsonIgnore]
    public string Cover => !string.IsNullOrWhiteSpace(ImageLarge) ? ImageLarge : ImageThumb;
}

public sealed class SearchResponse
{
    public List<SubjectItem> Items { get; set; } = new();
}

/// <summary>/v1/schedule/airing 的当日播出表响应。</summary>
public sealed class AiringResponse
{
    public List<AiringDay> List { get; set; } = new();
}

public sealed class AiringDay
{
    public string Date { get; set; } = "";
    public List<AiringEntry> List { get; set; } = new();
}

public sealed class AiringEntry
{
    public AiringSubject Subject { get; set; } = new();
    public AiringEpisode Episode { get; set; } = new();
    public string AiringTime { get; set; } = "";
    public bool TimeKnown { get; set; }
}

public sealed class AiringSubject
{
    [JsonPropertyName("subjectId")] public int SubjectId { get; set; }
    public string Name { get; set; } = "";
    public string NameCn { get; set; } = "";
    public string ImageLarge { get; set; } = "";
}

public sealed class AiringEpisode
{
    [JsonPropertyName("episodeId")] public int EpisodeId { get; set; }
    public string Name { get; set; } = "";
    public string NameCn { get; set; } = "";
    public string AirDate { get; set; } = "";
    public int Type { get; set; }
    public string Sort { get; set; } = "";
    public string Ep { get; set; } = "";
}

// ---------- 领域模型（视图只消费这些，不碰网络与 JSON） ----------

public sealed class ScheduleEntry
{
    public int SubjectId { get; init; }
    public string Title { get; init; } = "";
    public string Cover { get; init; } = "";
    public string EpisodeLabel { get; init; } = "";
    public string TimeLabel { get; init; } = "";

    [JsonIgnore]
    public string Subtitle => string.Join(" · ", new[] { TimeLabel, EpisodeLabel }.Where(s => !string.IsNullOrEmpty(s)));
}

/// <summary>按周一到周天分好组的播出表，ScheduleService 产出，HomeView 直接渲染。</summary>
public sealed class WeekSchedule
{
    public string Title { get; init; } = "";
    public string Range { get; init; } = "";
    public List<ScheduleEntry>[] Days { get; init; } = Enumerable.Range(0, 7).Select(_ => new List<ScheduleEntry>()).ToArray();

    [JsonIgnore]
    public int Total => Days.Sum(d => d.Count);
}

/// <summary>可播放的一集：一条 MediaElement 能吃下的直链。</summary>
public sealed class PlayEpisode
{
    public int Sort { get; init; }
    public string Name { get; init; } = "";
    public string Url { get; init; } = "";
}

/// <summary>某个在线源解析出的完整剧集线路。</summary>
public sealed class PlaySource
{
    public string Provider { get; init; } = "";
    public string Channel { get; init; } = "";
    public string MatchedTitle { get; init; } = "";
    public List<PlayEpisode> Episodes { get; init; } = new();
}

/// <summary>在线视频源（苹果 CMS VOD API）返回体，仅 Infrastructure 层使用。</summary>
public sealed class VodListResponse
{
    public int Code { get; set; }
    public VodListInfo Info { get; set; } = new();
}

public sealed class VodListInfo
{
    public int Total { get; set; }
    public List<VodRow> Rows { get; set; } = new();
}

public sealed class VodRow
{
    [JsonPropertyName("vod_id")] public int VodId { get; set; }
    [JsonPropertyName("vod_name")] public string VodName { get; set; } = "";
    [JsonPropertyName("vod_remarks")] public string VodRemarks { get; set; } = "";
}

public sealed class VodDetailResponse
{
    public int Code { get; set; }
    public VodDetail Info { get; set; } = new();
}

public sealed class VodDetail
{
    [JsonPropertyName("vod_id")] public int VodId { get; set; }
    [JsonPropertyName("vod_name")] public string VodName { get; set; } = "";
    [JsonPropertyName("vod_play_from")] public string PlayFrom { get; set; } = "";
    [JsonPropertyName("vod_play_url")] public string PlayUrl { get; set; } = "";
}

// ---------- 播放与历史 ----------

public sealed class PlayRequest
{
    public int SubjectId { get; set; }
    public string Title { get; set; } = "";
    public int Ep { get; set; }
    public string Source { get; set; } = "";
    public double ResumeAt { get; set; }
}

public sealed class WatchRecord
{
    public string Key { get; set; } = "";
    public int SubjectId { get; set; }
    public string Title { get; set; } = "";
    public int Ep { get; set; }
    public string Source { get; set; } = "";
    public double Position { get; set; }
    public double Duration { get; set; }
    public double UpdatedAt { get; set; }

    public string ProgressText => Duration > 0
        ? $"{Math.Min(100, (int)(Position / Duration * 100))}% · {DateTimeOffset.FromUnixTimeSeconds((long)UpdatedAt).ToLocalTime():MM-dd HH:mm}"
        : DateTimeOffset.FromUnixTimeSeconds((long)UpdatedAt).ToLocalTime().ToString("MM-dd HH:mm");
}
