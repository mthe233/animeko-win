using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using AnimekoWin.Contracts;
using AnimekoWin.Models;
using AnimekoWin.Services;

namespace AnimekoWin.Views;

/// <summary>
/// 播放页。用 MediaElement 手动模式，避免自动播放与后台残留声音。
/// 进度上报节流 5 秒，跳转去抖 160ms，减少频繁 Seek 造成的解码卡顿。
/// </summary>
public partial class PlayerView : UserControl, IView
{
    private readonly INavigationService _window;
    private readonly DispatcherTimer _clock;
    private readonly DispatcherTimer _seekDebounce;

    private PlayRequest? _request;
    private string _returnView = "Subject";
    private TimeSpan _duration;
    private bool _durationKnown;
    private bool _playing;
    private bool _ended;
    private bool _resumePending;
    private bool _syncing;
    private DateTime _lastSave;

    public PlayerView(INavigationService window)
    {
        InitializeComponent();
        _window = window;

        _clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _clock.Tick += OnClockTick;

        _seekDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
        _seekDebounce.Tick += OnSeekCommitted;

        Unloaded += OnUnloaded;
    }

    public void OnShown()
    {
        if (_request is null) return;
        _clock.Start();
        if (_durationKnown && !_ended && !_playing)
        {
            Player.Play();
            _playing = true;
            PlayPause.Content = "暂停";
        }
    }

    /// <summary>由 MainWindow.OpenPlayer 调用，加载一个新的播放源。</summary>
    public void Load(PlayRequest request, string from = "Subject")
    {
        _clock.Stop();
        _seekDebounce.Stop();
        SaveHistory(force: true);

        _request = request;
        _returnView = from;
        _durationKnown = false;
        _playing = false;
        _ended = false;
        _resumePending = request.ResumeAt > 0;
        _lastSave = DateTime.UtcNow;
        _duration = TimeSpan.Zero;

        Title.Text = $"{request.Title} · 第 {request.Ep} 集";
        Status.Text = _resumePending ? $"准备续播 {Fmt(TimeSpan.FromSeconds(request.ResumeAt))}…" : "准备中…";
        TimeText.Text = "00:00 / 00:00";
        PlayPause.Content = "暂停";
        _syncing = true;
        Seek.Minimum = 0;
        Seek.Maximum = 100;
        Seek.Value = 0;
        _syncing = false;

        if (!TryCreateSourceUri(request.Source, out var uri))
        {
            Status.Text = "视频源无效：需要 http(s) 直链或存在的本地文件";
            Player.Source = null;
            return;
        }

        try
        {
            Player.Source = uri;
        }
        catch (Exception ex)
        {
            Status.Text = "打开视频源失败：" + ex.Message;
        }
    }

    private static bool TryCreateSourceUri(string source, out Uri? uri)
    {
        uri = null;
        if (string.IsNullOrWhiteSpace(source)) return false;
        if (source.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            source.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return Uri.TryCreate(source, UriKind.Absolute, out uri);
        if (File.Exists(source))
            return Uri.TryCreate(Path.GetFullPath(source), UriKind.Absolute, out uri);
        return false;
    }

    private void OnMediaOpened(object sender, RoutedEventArgs e)
    {
        _durationKnown = Player.NaturalDuration.HasTimeSpan;
        _duration = _durationKnown ? Player.NaturalDuration.TimeSpan : TimeSpan.Zero;

        if (_durationKnown && _duration.TotalSeconds > 0)
        {
            _syncing = true;
            Seek.Maximum = _duration.TotalSeconds;
            _syncing = false;
        }

        if (_resumePending && _durationKnown)
        {
            var target = TimeSpan.FromSeconds(_request?.ResumeAt ?? 0);
            if (target > _duration - TimeSpan.FromSeconds(2)) target = TimeSpan.Zero;
            if (target > TimeSpan.Zero) Player.Position = target;
            _resumePending = false;
        }

        Player.Play();
        _playing = true;
        PlayPause.Content = "暂停";
        Status.Text = "播放中";
        _clock.Start();
    }

    private void OnMediaFailed(object sender, ExceptionRoutedEventArgs e)
    {
        _clock.Stop();
        _playing = false;
        PlayPause.Content = "播放";
        Status.Text = "无法解码该视频源（MediaElement 依赖系统解码器）";
    }

    private void OnMediaEnded(object sender, RoutedEventArgs e)
    {
        _ended = true;
        _playing = false;
        _clock.Stop();
        PlayPause.Content = "播放";
        Status.Text = "播放结束";
        SaveHistory(force: true);
    }

    private void OnPlayPause(object sender, RoutedEventArgs e)
    {
        if (_request is null || !_durationKnown) return;
        if (_playing)
        {
            Player.Pause();
            _playing = false;
            PlayPause.Content = "播放";
            Status.Text = "已暂停";
            SaveHistory(force: true);
        }
        else
        {
            if (_ended) { Player.Position = TimeSpan.Zero; _ended = false; }
            Player.Play();
            _playing = true;
            PlayPause.Content = "暂停";
            Status.Text = "播放中";
            _clock.Start();
        }
    }

    private void OnClockTick(object? sender, EventArgs e)
    {
        if (_request is null || !_durationKnown || !_playing) return;
        var pos = Player.Position;
        _syncing = true;
        Seek.Value = Math.Min(pos.TotalSeconds, Seek.Maximum);
        _syncing = false;
        TimeText.Text = $"{Fmt(pos)} / {Fmt(_duration)}";
        SaveHistory();
    }

    private void OnSeekChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_syncing || _request is null) return;
        // 拖动时只更新文字预览，不立即 Seek，避免连续解码造成卡顿
        TimeText.Text = $"{Fmt(TimeSpan.FromSeconds(e.NewValue))} / {Fmt(_duration)}";
        _seekDebounce.Stop();
        _seekDebounce.Start();
    }

    private void OnSeekCommitted(object? sender, EventArgs e)
    {
        _seekDebounce.Stop();
        if (_request is null || !_durationKnown || _syncing) return;
        var target = Math.Max(0, Math.Min(Seek.Value, _duration.TotalSeconds - 0.2));
        try { Player.Position = TimeSpan.FromSeconds(target); }
        catch (Exception) { /* 部分流不支持跳转 */ }
        SaveHistory(force: true);
    }

    private void SaveHistory(bool force = false)
    {
        if (_request is null || !_durationKnown) return;
        var now = DateTime.UtcNow;
        if (!force && (now - _lastSave).TotalSeconds < 5) return;
        _lastSave = now;
        AppServices.Instance.History.Upsert(_request, Player.Position.TotalSeconds, _duration.TotalSeconds);
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _clock.Stop();
        _seekDebounce.Stop();
        SaveHistory(force: true);
        if (_playing) { Player.Pause(); _playing = false; PlayPause.Content = "播放"; }
    }

    private void OnBack(object sender, RoutedEventArgs e) => _window.Navigate(_returnView);

    private static string Fmt(TimeSpan t)
    {
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        return t.TotalHours >= 1
            ? $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}"
            : $"{t.Minutes:00}:{t.Seconds:00}";
    }
}
