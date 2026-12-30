using AnimekoWin.Contracts;
using AnimekoWin.Models;

namespace AnimekoWin.Services;

/// <summary>
/// 时间表领域服务：调 /v1/schedule/airing（与原项目同一接口），把「按日期」的服务端数据
/// 转成「按周一到周天」的领域模型。视图只负责渲染，不做解析、分组或缓存。
/// </summary>
public sealed class ScheduleService : IScheduleService
{
    private const string CacheKey = "airing";
    private static readonly TimeSpan BeijingOffset = TimeSpan.FromHours(8);

    private readonly IAniApi _api;
    private readonly ICacheStore _cache;

    public ScheduleService(IAniApi api, ICacheStore cache)
    {
        _api = api;
        _cache = cache;
    }

    /// <summary>cachedFirst=true 时只读缓存（启动首屏零网络等待）。</summary>
    public async Task<WeekSchedule?> GetAsync(bool cachedFirst, CancellationToken ct = default)
    {
        if (cachedFirst)
            return await _cache.ReadAsync<WeekSchedule>(CacheKey);

        var today = DateTimeOffset.UtcNow.ToOffset(BeijingOffset).ToString("yyyy-MM-dd");
        var resp = await _api.AiringAsync(today, "Asia/Shanghai", ct);
        if (ct.IsCancellationRequested || resp is not { List.Count: > 0 }) return null;

        var week = ToWeek(resp);
        await _cache.WriteAsync(CacheKey, week);
        return week;
    }

    private static WeekSchedule ToWeek(AiringResponse resp)
    {
        var week = new WeekSchedule();
        var buckets = new List<(DateTimeOffset At, ScheduleEntry Entry)>[7];
        for (var i = 0; i < 7; i++) buckets[i] = new();

        var dates = new List<DateOnly>();
        foreach (var day in resp.List)
        {
            if (!DateOnly.TryParse(day.Date, out var date)) continue;
            dates.Add(date);
            var column = ((int)date.DayOfWeek + 6) % 7; // 周一=0 … 周天=6

            foreach (var e in day.List)
            {
                var s = e.Subject;
                var ep = e.Episode;
                var title = !string.IsNullOrWhiteSpace(s.NameCn) ? s.NameCn : s.Name; // 中文名优先
                var epNo = !string.IsNullOrWhiteSpace(ep.Ep) ? ep.Ep : ep.Sort;
                var episodeLabel = int.TryParse(epNo, out _) ? $"第 {epNo} 集" : "";
                if (episodeLabel.Length == 0 && !string.IsNullOrWhiteSpace(ep.NameCn)) episodeLabel = ep.NameCn;

                var at = DateTimeOffset.TryParse(e.AiringTime, out var parsed)
                    ? parsed.ToOffset(BeijingOffset)
                    : new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), BeijingOffset);

                var timeLabel = e.TimeKnown ? $"{date:MM-dd} {at:HH:mm}" : $"{date:MM-dd}";
                buckets[column].Add((at, new ScheduleEntry
                {
                    SubjectId = s.SubjectId,
                    Title = title,
                    Cover = s.ImageLarge,
                    EpisodeLabel = episodeLabel,
                    TimeLabel = timeLabel,
                }));
            }
        }

        for (var i = 0; i < 7; i++)
            week.Days[i].AddRange(buckets[i].OrderBy(x => x.At).Select(x => x.Entry));

        if (dates.Count > 0)
        {
            dates.Sort();
            week = new WeekSchedule
            {
                Days = week.Days,
                Range = $"{dates[0]:MM-dd} ~ {dates[^1]:MM-dd}",
                Title = $"近期播出 · {dates[0]:MM-dd} ~ {dates[^1]:MM-dd}",
            };
        }
        return week;
    }
}
