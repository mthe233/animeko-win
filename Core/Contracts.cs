using AnimekoWin.Models;

namespace AnimekoWin.Contracts;

/// <summary>视图只依赖这个接口，不再持有 MainWindow 实例。</summary>
public interface INavigationService
{
    void Navigate(string view);
    void OpenSubject(int subjectId);
    void OpenPlayer(PlayRequest request, string from = "Subject");
    void SetStatus(string text);
}

/// <summary>Ani 服务端匿名接口。全部异步、支持取消。</summary>
public interface IAniApi
{
    Task<AiringResponse?> AiringAsync(string today, string timeZone, CancellationToken ct = default);
    Task<SubjectItem?> SubjectAsync(int id, CancellationToken ct = default);
    Task<SearchResponse?> SearchAsync(string q, CancellationToken ct = default);
}

/// <summary>泛型本地 JSON 缓存，启动先读缓存、后台再刷新。</summary>
public interface ICacheStore
{
    Task<T?> ReadAsync<T>(string key) where T : class;
    Task WriteAsync<T>(string key, T value);
}

/// <summary>观看历史本地文件，启动时读入，写入原子替换。</summary>
public interface IHistoryStore
{
    IReadOnlyList<WatchRecord> All();
    WatchRecord Upsert(PlayRequest req, double position, double duration);
    void Delete(string key);
    void Clear();
}

/// <summary>把服务端 airing 数据转换成按周分组的领域模型，视图不做任何数据加工。</summary>
public interface IScheduleService
{
    Task<WeekSchedule?> GetAsync(bool cachedFirst, CancellationToken ct = default);
}

/// <summary>可插拔播放源：视图只问「这个条目能播哪些集」，不关心数据来自在线源还是本地文件。</summary>
public interface IPlaybackSourceProvider
{
    Task<PlaySource?> ResolveAsync(SubjectItem subject, CancellationToken ct = default);
}
