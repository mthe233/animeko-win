using System.Text.Json.Serialization;

namespace AnimekoWin.Models;

public sealed class SeasonId
{
    public int Year { get; set; }
    public string Season { get; set; } = "";
    public string Id { get; set; } = "";
}

public sealed class Recurrence
{
    [JsonPropertyName("startTime")] public string StartTime { get; set; } = "";
    [JsonPropertyName("intervalMillis")] public long IntervalMillis { get; set; }
}

public sealed class ScheduleItem
{
    [JsonPropertyName("bangumiId")] public int BangumiId { get; set; }
    public string Name { get; set; } = "";
    public List<string> Aliases { get; set; } = new();
    public string Begin { get; set; } = "";
    public Recurrence? Recurrence { get; set; }
}

public sealed class SeasonEntry
{
    public SeasonId? SeasonId { get; set; }
    public List<ScheduleItem> List { get; set; } = new();
}

public sealed class LatestSeasonsResponse
{
    public List<SeasonEntry> List { get; set; } = new();
}

public sealed class SeasonResponse
{
    public SeasonId? SeasonId { get; set; }
    public List<ScheduleItem> List { get; set; } = new();
}

public sealed class TrendItem
{
    [JsonPropertyName("bangumiId")] public int BangumiId { get; set; }
    public string NameCn { get; set; } = "";
    public string ImageLarge { get; set; } = "";
}

public sealed class TrendsResponse
{
    public List<TrendItem> TrendingSubjects { get; set; } = new();
}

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

public sealed class PlayRequest
{
    public int SubjectId { get; set; }
    public string Title { get; set; } = "";
    public int Ep { get; set; }
    public string Source { get; set; } = "";
    public double ResumeAt { get; set; }
}
