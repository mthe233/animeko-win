using AnimekoWin.Contracts;
using AnimekoWin.Models;
using AnimekoWin.Services;

namespace AnimekoWin;

/// <summary>
/// 组合根（轻量 DI）。全项目唯一 new 具体实现的地方；视图只认 Contracts 里的接口。
/// 用 Lazy 延迟到首次访问才装配，启动路径上不做任何网络或文件 IO。
/// </summary>
public sealed class AppServices
{
    private static readonly Lazy<AppServices> Lazy = new(() => new AppServices());

    public static AppServices Instance => Lazy.Value;

    public IAniApi AniApi { get; }
    public ICacheStore Cache { get; }
    public IHistoryStore History { get; }
    public IScheduleService Schedule { get; }
    public IPlaybackSourceProvider Playback { get; }

    /// <summary>MainWindow 构造时注册自己，视图只通过接口导航。</summary>
    public INavigationService Navigation { get; set; } = NullNavigation.Instance;

    private AppServices()
    {
        AniApi = new AniApi();
        Cache = new JsonCacheStore();
        History = new HistoryStore();
        Schedule = new ScheduleService(AniApi, Cache);
        Playback = new PlaybackSourceProvider(Cache);
    }

    private sealed class NullNavigation : INavigationService
    {
        public static readonly NullNavigation Instance = new();
        public void Navigate(string view) { }
        public void OpenSubject(int subjectId) { }
        public void OpenPlayer(PlayRequest request, string from = "Subject") { }
        public void SetStatus(string text) { }
    }
}
