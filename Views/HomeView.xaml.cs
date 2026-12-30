using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AnimekoWin.Contracts;
using AnimekoWin.Models;
using AnimekoWin.Services;

namespace AnimekoWin.Views;

/// <summary>
/// 周一到周天新番时间表。数据由 IScheduleService 分好组，这里只负责渲染：
/// 左边封面缩略图，右边中文名 + 播出时间/集数。
/// </summary>
public partial class HomeView : UserControl, IView
{
    private static readonly string[] DayNames = { "周一", "周二", "周三", "周四", "周五", "周六", "周天" };
    private readonly INavigationService _window;
    private readonly ListBox[] _lists = new ListBox[7];
    private bool _initialized;
    private CancellationTokenSource? _cts;

    public HomeView(INavigationService window)
    {
        InitializeComponent();
        _window = window;
        BuildColumns();
    }

    public void OnShown()
    {
        if (_initialized) return;
        _initialized = true;
        _ = LoadAsync();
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

    /// <summary>缓存优先：首屏不等网络，随后后台刷新并覆盖。</summary>
    private async Task LoadAsync()
    {
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        var service = AppServices.Instance.Schedule;

        var cached = await service.GetAsync(cachedFirst: true, ct);
        if (cached is { Total: > 0 } && !ct.IsCancellationRequested)
        {
            Render(cached, ct);
            Status.Text = "本地缓存 · 正在刷新";
        }

        Status.Text = "加载中…";
        var week = await service.GetAsync(cachedFirst: false, ct);
        if (ct.IsCancellationRequested) return;
        if (week is { Total: > 0 })
        {
            Render(week, ct);
            Status.Text = $"{week.Total} 条 · 已更新";
        }
        else if (cached is { Total: > 0 })
        {
            Status.Text = "网络不可用，显示本地缓存";
        }
        else
        {
            Status.Text = "时间表加载失败";
        }
    }

    private void Render(WeekSchedule week, CancellationToken ct)
    {
        SeasonTitle.Text = string.IsNullOrEmpty(week.Title) ? "新番时间表" : week.Title;
        for (var i = 0; i < 7; i++)
        {
            var list = _lists[i];
            list.Items.Clear();
            foreach (var entry in week.Days[i])
                list.Items.Add(BuildRow(entry, ct));
        }
    }

    /// <summary>一行：左 48x64 封面缩略图，右中文名 + 时间/集数。</summary>
    private Button BuildRow(ScheduleEntry entry, CancellationToken ct)
    {
        var image = new Image
        {
            Width = 48,
            Height = 64,
            Stretch = Stretch.UniformToFill,
        };
        var cover = new Grid
        {
            Width = 48,
            Height = 64,
            Margin = new Thickness(0, 0, 8, 0),
            ClipToBounds = true,
        };
        cover.Children.Add(new Border
        {
            Background = (SolidColorBrush)FindResource("AccentSoftBrush"),
            CornerRadius = new CornerRadius(4),
        });
        cover.Children.Add(image);
        DockPanel.SetDock(cover, Dock.Left);

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock
        {
            Text = entry.Title,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = (SolidColorBrush)FindResource("TextBrush"),
            TextWrapping = TextWrapping.Wrap,
            MaxHeight = 38,
            ToolTip = entry.Title,
        });
        if (!string.IsNullOrEmpty(entry.Subtitle))
            text.Children.Add(new TextBlock
            {
                Text = entry.Subtitle,
                Style = (Style)FindResource("Muted"),
                Margin = new Thickness(0, 3, 0, 0),
            });

        var panel = new DockPanel();
        panel.Children.Add(cover);
        panel.Children.Add(text);

        var btn = new Button
        {
            Style = (Style)FindResource("Flat"),
            Content = panel,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 0, 0, 6),
            Padding = new Thickness(6, 6, 6, 6),
            Tag = entry.SubjectId,
        };
        btn.Click += OnItemClick;
        _ = LoadCover(image, entry.Cover, ct);
        return btn;
    }

    private static async Task LoadCover(Image image, string url, CancellationToken ct)
    {
        var bmp = await ImageLoader.GetAsync(url, 48, ct);
        if (bmp is BitmapImage && !ct.IsCancellationRequested)
            image.Source = bmp;
    }

    private void OnItemClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int id } && id > 0) _window.OpenSubject(id);
    }

    private void OnRefresh(object sender, RoutedEventArgs e) => _ = LoadAsync();
}
