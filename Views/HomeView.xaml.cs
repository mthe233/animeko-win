using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AnimekoWin.Models;
using AnimekoWin.Services;

namespace AnimekoWin.Views;

public partial class HomeView : UserControl, IView
{
    private static readonly string[] DayNames = { "周一", "周二", "周三", "周四", "周五", "周六", "周天" };
    private readonly MainWindow _window;
    private readonly ListBox[] _lists = new ListBox[7];
    private bool _initialized;
    private CancellationTokenSource? _refreshCts;

    public HomeView(MainWindow window)
    {
        InitializeComponent();
        _window = window;
        BuildColumns();
    }

    public void OnShown()
    {
        if (_initialized) return;
        _initialized = true;
        _ = LoadAsync(showCachedFirst: true);
    }

    private void BuildColumns()
    {
        for (var i = 0; i < 7; i++)
        {
            WeekHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var border = new Border
            {
                Background = (SolidColorBrush)FindResource("PanelBrush"),
                BorderBrush = (SolidColorBrush)FindResource("LineBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Margin = new Thickness(0, 0, i == 6 ? 0 : 8, 0),
            };
            var dock = new DockPanel();
            var header = new TextBlock
            {
                Text = DayNames[i],
                Style = (Style)FindResource("H2"),
                Margin = new Thickness(10, 8, 10, 8),
            };
            DockPanel.SetDock(header, Dock.Top);
            dock.Children.Add(header);

            var list = new ListBox
            {
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                Padding = new Thickness(6, 0, 6, 8),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
            VirtualizingStackPanel.SetIsVirtualizing(list, true);
            VirtualizingStackPanel.SetVirtualizationMode(list, VirtualizationMode.Recycling);
            dock.Children.Add(list);
            border.Child = dock;
            Grid.SetColumn(border, i);
            WeekHost.Children.Add(border);
            _lists[i] = list;
        }
    }

    private async Task LoadAsync(bool showCachedFirst)
    {
        _refreshCts?.Cancel();
        _refreshCts = new CancellationTokenSource();
        var ct = _refreshCts.Token;

        if (showCachedFirst)
        {
            var cached = await Cache.Read<SeasonResponse>("season");
            if (cached is { List.Count: > 0 })
            {
                Render(cached);
                Status.Text = "本地缓存 · 正在刷新";
            }
        }

        Status.Text = "加载中…";
        SeasonResponse? season = null;
        var latest = await AniApi.LatestSeasons(ct);
        if (latest?.List.Count > 0)
        {
            var id = latest.List[0].SeasonId?.Id;
            if (!string.IsNullOrEmpty(id)) season = await AniApi.Season(id, ct);
            if (season is null && latest.List[0].List.Count > 0)
                season = new SeasonResponse { SeasonId = latest.List[0].SeasonId, List = latest.List[0].List };
        }
        if (ct.IsCancellationRequested) return;

        if (season is { List.Count: > 0 })
        {
            Render(season);
            Status.Text = $"{season.List.Count} 部 · 已更新";
            await Cache.Write("season", season);
        }
        else
        {
            Status.Text = "网络不可用，显示本地缓存";
        }
    }

    private void Render(SeasonResponse season)
    {
        var sid = season.SeasonId;
        SeasonTitle.Text = sid is null ? "新番时间表" : $"{sid.Year} {TranslateSeason(sid.Season)} 新番时间表";
        var groups = new List<(TimeOnly Time, ScheduleItem Item)>[7];
        for (var i = 0; i < 7; i++) groups[i] = new();

        foreach (var item in season.List)
        {
            if (!DateTimeOffset.TryParse(item.Begin, out var begin)) continue;
            var local = begin.ToOffset(TimeSpan.FromHours(8));
            var day = ((int)local.DayOfWeek + 6) % 7; // 周一=0 … 周天=6
            groups[day].Add((TimeOnly.FromTimeSpan(local.TimeOfDay), item));
        }

        for (var i = 0; i < 7; i++)
        {
            var list = _lists[i];
            list.Items.Clear();
            foreach (var (time, item) in groups[i].OrderBy(x => x.Time))
            {
                var label = !string.IsNullOrEmpty(item.Name) ? item.Name : (item.Aliases.FirstOrDefault() ?? "未知条目");
                var btn = new Button
                {
                    Style = (Style)FindResource("Flat"),
                    Content = $"{time:HH:mm}  {label}",
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 0, 0, 5),
                    Padding = new Thickness(8, 5, 8, 5),
                    Tag = item.BangumiId,
                    ToolTip = item.Aliases.FirstOrDefault(),
                };
                btn.Click += OnItemClick;
                list.Items.Add(btn);
            }
        }
    }

    private static string TranslateSeason(string s) => s?.ToUpperInvariant() switch
    {
        "WINTER" => "冬季",
        "SPRING" => "春季",
        "SUMMER" => "夏季",
        "AUTUMN" => "秋季",
        _ => s ?? "",
    };

    private void OnItemClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int id } && id > 0) _window.OpenSubject(id);
    }

    private void OnRefresh(object sender, RoutedEventArgs e) => _ = LoadAsync(showCachedFirst: false);
}
