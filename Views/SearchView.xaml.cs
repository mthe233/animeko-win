using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using AnimekoWin.Contracts;
using AnimekoWin.Models;

namespace AnimekoWin.Views;

public partial class SearchView : UserControl, IView
{
    private readonly INavigationService _window;
    private CancellationTokenSource? _cts;
    private CancellationTokenSource? _debounce;
    private string _last = "";

    public SearchView(INavigationService window)
    {
        InitializeComponent();
        _window = window;
        VirtualizingStackPanel.SetIsVirtualizing(Results, true);
        VirtualizingStackPanel.SetVirtualizationMode(Results, VirtualizationMode.Recycling);
    }

    public void OnShown() { }

    private async void OnQueryChanged(object sender, TextChangedEventArgs e)
    {
        var q = Query.Text.Trim();
        if (q == _last) return;
        _last = q;
        _cts?.Cancel();
        _debounce?.Cancel();
        _debounce = new CancellationTokenSource();
        try { await Task.Delay(220, _debounce.Token); } catch (OperationCanceledException) { return; }
        await RunSearch(q);
    }

    private async Task RunSearch(string q)
    {
        Results.Items.Clear();
        if (q.Length == 0) { Status.Text = ""; return; }
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        Status.Text = "搜索中…";
        var sw = Stopwatch.StartNew();
        var result = await AppServices.Instance.AniApi.SearchAsync(q, ct);
        if (ct.IsCancellationRequested) return;
        sw.Stop();
        if (result is null) { Status.Text = "搜索失败，检查网络"; return; }

        foreach (var item in result.Items)
        {
            var btn = new Button
            {
                Style = (Style)FindResource("Flat"),
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 0, 0, 6),
                Padding = new Thickness(12, 8, 12, 8),
                Tag = item.Id,
            };
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = item.Title,
                Style = (Style)FindResource("H2"),
            });
            var meta = string.Join(" · ", new[] { item.AirDate, !string.IsNullOrEmpty(item.Score) ? $"评分 {item.Score}" : "", item.Name != item.Title ? item.Name : "" }
                .Where(s => !string.IsNullOrEmpty(s)));
            if (meta.Length > 0)
                stack.Children.Add(new TextBlock { Text = meta, Style = (Style)FindResource("Muted") });
            var summary = item.Summary?.Replace("\r", " ").Replace("\n", " ");
            if (!string.IsNullOrWhiteSpace(summary))
                stack.Children.Add(new TextBlock
                {
                    Text = summary.Length > 110 ? summary[..110] + "…" : summary,
                    Style = (Style)FindResource("Muted"),
                    TextWrapping = TextWrapping.Wrap,
                });
            btn.Content = stack;
            btn.Click += OnItemClick;
            Results.Items.Add(btn);
        }
        Status.Text = $"{result.Items.Count} 条 · {sw.ElapsedMilliseconds}ms";
        _window.SetStatus(Status.Text);
    }

    private void OnItemClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int id } && id > 0) _window.OpenSubject(id);
    }
}
