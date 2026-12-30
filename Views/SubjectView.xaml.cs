using System.Windows;
using System.Windows.Controls;
using AnimekoWin.Contracts;
using AnimekoWin.Models;
using AnimekoWin.Services;
using Microsoft.Win32;

namespace AnimekoWin.Views;

/// <summary>
/// 条目详情。播放源由 IPlaybackSourceProvider 自动解析，点集数直接播放，不再要求手填直链。
/// 手动直链/本地文件仅作为在线源不可用时的回退。
/// </summary>
public partial class SubjectView : UserControl, IView
{
    private readonly INavigationService _window;
    private SubjectItem? _subject;
    private List<EpisodeItem> _eps = new();
    private List<int> _episodeSorts = new();
    private PlaySource? _playSource;
    private int _resolvedId;
    private int _shown;
    private int _selectedEp;
    private CancellationTokenSource? _cts;

    public SubjectView(INavigationService window)
    {
        InitializeComponent();
        _window = window;
    }

    public void OnShown() { }

    public void Load(int id)
    {
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        _subject = null;
        _playSource = null;
        _resolvedId = 0;
        _episodeSorts = new List<int>();
        Episodes.Items.Clear();
        Status.Text = "加载中…";
        _ = LoadAsync(id, ct);
    }

    private async Task LoadAsync(int id, CancellationToken ct)
    {
        var cached = await AppServices.Instance.Cache.ReadAsync<SubjectItem>($"subject_{id}");
        if (cached is not null && !ct.IsCancellationRequested) Render(cached);

        var detail = await AppServices.Instance.AniApi.SubjectAsync(id, ct);
        if (ct.IsCancellationRequested) return;
        if (detail is null)
        {
            if (_subject is not null) _ = ResolveSourceAsync(_subject, ct);
            else Status.Text = "详情获取失败";
            return;
        }
        Render(detail);
        await AppServices.Instance.Cache.WriteAsync($"subject_{id}", detail);
    }

    private void Render(SubjectItem item)
    {
        _subject = item;
        Title.Text = item.Title;
        OriginalName.Text = item.Name != item.Title ? item.Name : "";
        // 只保留正片：OP/ED/SPECIAL 与 MAIN 共用 sort，混进来会出现重复集数
        _eps = item.Episodes
            .Where(e => e.Type == "MAIN" && int.TryParse(e.Sort, out var n) && n > 0)
            .OrderBy(e => int.Parse(e.Sort))
            .ToList();
        _episodeSorts = _eps.Select(e => int.Parse(e.Sort)).ToList();
        var meta = string.Join(" · ", new[] {
            item.AirDate, !string.IsNullOrEmpty(item.Score) ? $"评分 {item.Score}" : "",
            item.Rank > 0 ? $"排名 #{item.Rank}" : "", $"{_eps.Count} 集正片" }
            .Where(s => !string.IsNullOrEmpty(s)));
        Meta.Text = meta;
        Summary.Text = item.Summary?.Replace("\r", "").Replace("\n", " ") ?? "";

        Tags.Children.Clear();
        foreach (var t in item.Tags.Take(8))
            Tags.Children.Add(new Border
            {
                Background = (System.Windows.Media.SolidColorBrush)FindResource("AccentSoftBrush"),
                CornerRadius = new CornerRadius(3),
                Margin = new Thickness(0, 0, 6, 4),
                Child = new TextBlock
                {
                    Text = t.Name,
                    Foreground = (System.Windows.Media.SolidColorBrush)FindResource("AccentBrush"),
                    FontSize = 12,
                    Margin = new Thickness(7, 1, 7, 1),
                },
            });

        _shown = 0;
        _selectedEp = 0;
        Episodes.Items.Clear();
        AppendEpisodes();

        _ = LoadCover(item.Cover);
        _ = LoadSourceTemplate(item.Id);
        if (_cts is not null) _ = ResolveSourceAsync(item, _cts.Token);
    }

    /// <summary>按中文名自动匹配在线源并拿到每集 MP4 直链，结果按条目缓存。</summary>
    private async Task ResolveSourceAsync(SubjectItem item, CancellationToken ct)
    {
        if (_resolvedId == item.Id) return;
        _resolvedId = item.Id;
        Status.Text = "正在查找在线播放源…";

        var src = await AppServices.Instance.Playback.ResolveAsync(item, ct);
        if (ct.IsCancellationRequested || _subject?.Id != item.Id) return;

        if (src is { Episodes.Count: > 0 })
        {
            _playSource = src;
            _episodeSorts = src.Episodes.Select(e => e.Sort).Distinct().OrderBy(n => n).ToList();
            _shown = 0;
            Episodes.Items.Clear();
            AppendEpisodes();
            Status.Text = $"在线源：{src.MatchedTitle} · {src.Episodes.Count} 集（点集数直接播放）";
        }
        else
        {
            Status.Text = "未找到在线源，可手动填写直链或本地文件";
        }
    }

    /// <summary>上次用过的播放源模板按条目缓存，避免每次重复输入。</summary>
    private async Task LoadSourceTemplate(int id)
    {
        var tpl = await AppServices.Instance.Cache.ReadAsync<string>($"source_{id}");
        if (!string.IsNullOrEmpty(tpl) && _subject is not null && _subject.Id == id && SourceInput.Text.Length == 0)
            SourceInput.Text = tpl;
    }

    private async Task LoadCover(string url)
    {
        Cover.Source = null;
        var bmp = await ImageLoader.GetAsync(url, 300);
        if (bmp is not null && _subject is not null && url == _subject.Cover)
        {
            Cover.Source = bmp;
            CoverPlaceholder.Visibility = Visibility.Collapsed;
        }
    }

    private void AppendEpisodes()
    {
        const int batch = 60;
        foreach (var n in _episodeSorts.Skip(_shown).Take(batch))
        {
            var btn = new Button
            {
                Style = (Style)FindResource("Flat"),
                Content = $"第 {n} 集",
                Width = 88,
                Margin = new Thickness(0, 0, 6, 6),
                Padding = new Thickness(4, 5, 4, 5),
                Tag = n,
            };
            btn.Click += OnEpisodeClick;
            Episodes.Items.Add(btn);
        }
        _shown = Math.Min(_episodeSorts.Count, _shown + batch);
        MoreEpisodes.Visibility = _shown < _episodeSorts.Count ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnMoreEpisodes(object sender, RoutedEventArgs e) => AppendEpisodes();

    private void OnEpisodeClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: int n } btn) return;
        _selectedEp = n;
        foreach (var child in Episodes.Items.OfType<Button>())
            child.Background = (System.Windows.Media.SolidColorBrush)FindResource("PanelBrush");
        btn.Background = (System.Windows.Media.SolidColorBrush)FindResource("AccentSoftBrush");
        StartPlay();
    }

    private string? GetSource()
    {
        var s = SourceInput.Text.Trim();
        if (s.Length == 0) return null;
        if (s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            s.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || File.Exists(s))
            return s;
        return null;
    }

    private void OnPlay(object sender, RoutedEventArgs e) => StartPlay();

    private void StartPlay()
    {
        if (_subject is null) { Status.Text = "条目尚未加载"; return; }
        if (_selectedEp == 0) _selectedEp = 1;

        // 在线源命中该集 → 直接播，无需任何输入
        var online = _playSource?.Episodes.FirstOrDefault(e => e.Sort == _selectedEp);
        if (online is not null)
        {
            _window.OpenPlayer(new PlayRequest
            {
                SubjectId = _subject.Id,
                Title = _subject.Title,
                Ep = _selectedEp,
                Source = online.Url,
            });
            return;
        }

        // 回退：手动直链（支持 {ep} 模板）或本地文件
        var template = GetSource();
        if (template is null)
        {
            Status.Text = _resolvedId == _subject.Id
                ? "在线源暂无该集，可手动填写直链或本地文件"
                : "正在查找在线播放源，请稍候重试";
            return;
        }
        var source = template.Replace("{ep}", _selectedEp.ToString(), StringComparison.OrdinalIgnoreCase);
        _ = AppServices.Instance.Cache.WriteAsync($"source_{_subject.Id}", template);
        _window.OpenPlayer(new PlayRequest
        {
            SubjectId = _subject.Id,
            Title = _subject.Title,
            Ep = _selectedEp,
            Source = source,
        });
    }

    private void OnPickFile(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Filter = "视频文件|*.mp4;*.mkv;*.webm;*.m4v;*.avi;*.ts|所有文件|*.*",
            CheckFileExists = true,
        };
        if (dlg.ShowDialog() == true) SourceInput.Text = dlg.FileName;
    }

    private void OnBack(object sender, RoutedEventArgs e) => _window.Navigate("Search");
}
