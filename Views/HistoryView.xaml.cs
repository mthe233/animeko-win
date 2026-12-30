using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AnimekoWin.Contracts;
using AnimekoWin.Models;

namespace AnimekoWin.Views;

/// <summary>观看历史页：读取本地文件记录，支持续播、单条删除与清空。</summary>
public partial class HistoryView : UserControl, IView
{
    private readonly INavigationService _window;

    public HistoryView(INavigationService window)
    {
        InitializeComponent();
        _window = window;
        VirtualizingStackPanel.SetIsVirtualizing(Records, true);
        VirtualizingStackPanel.SetVirtualizationMode(Records, VirtualizationMode.Recycling);
    }

    public void OnShown() => Reload();

    private async void Reload()
    {
        // 文件 IO 放到线程池，避免记录较多时阻塞 UI 线程
        var list = await Task.Run(() => AppServices.Instance.History.All());
        Records.Items.Clear();
        foreach (var rec in list) Records.Items.Add(BuildRow(rec));
        Status.Text = list.Count == 0 ? "" : $"{list.Count} 条";
        if (list.Count == 0)
            Records.Items.Add(new TextBlock
            {
                Text = "还没有观看记录。搜索或在新番时间表中打开条目，填写视频源后即可播放。",
                Style = (Style)FindResource("Muted"),
                Margin = new Thickness(4, 12, 0, 0),
            });
    }

    private Border BuildRow(WatchRecord rec)
    {
        var panel = new DockPanel();

        var del = new Button
        {
            Style = (Style)FindResource("Link"),
            Content = "删除",
            Tag = rec.Key,
            Margin = new Thickness(10, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        del.Click += OnDelete;
        DockPanel.SetDock(del, Dock.Right);
        panel.Children.Add(del);

        var resume = new Button
        {
            Style = (Style)FindResource("Flat"),
            Content = "续播",
            Width = 68,
            Tag = rec,
            Margin = new Thickness(0, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        resume.Click += OnResume;
        DockPanel.SetDock(resume, Dock.Right);
        panel.Children.Add(resume);

        var stack = new StackPanel();
        stack.Children.Add(new TextBlock
        {
            Text = $"{rec.Title} · 第 {rec.Ep} 集",
            Style = (Style)FindResource("H2"),
        });
        stack.Children.Add(new TextBlock
        {
            Text = $"{rec.ProgressText}  ·  {ShortSource(rec.Source)}",
            Style = (Style)FindResource("Muted"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            ToolTip = rec.Source,
        });
        panel.Children.Add(stack);

        return new Border
        {
            Background = (SolidColorBrush)FindResource("PanelBrush"),
            BorderBrush = (SolidColorBrush)FindResource("LineBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12, 9, 12, 9),
            Margin = new Thickness(0, 0, 0, 6),
            Child = panel,
        };
    }

    private static string ShortSource(string source)
    {
        if (string.IsNullOrEmpty(source)) return "";
        return source.Length > 72 ? source[..72] + "…" : source;
    }

    private void OnResume(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: WatchRecord rec }) return;
        _window.OpenPlayer(new PlayRequest
        {
            SubjectId = rec.SubjectId,
            Title = rec.Title,
            Ep = rec.Ep,
            Source = rec.Source,
            ResumeAt = rec.Position,
        }, "History");
    }

    private void OnDelete(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string key }) return;
        AppServices.Instance.History.Delete(key);
        Reload();
    }

    private void OnClear(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show("确定清空全部观看历史？", "Animeko",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        AppServices.Instance.History.Clear();
        Reload();
    }
}
