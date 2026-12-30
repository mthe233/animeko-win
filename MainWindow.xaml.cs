using System.Windows;
using System.Windows.Controls;
using AnimekoWin.Contracts;
using AnimekoWin.Models;
using AnimekoWin.Views;

namespace AnimekoWin;

/// <summary>主窗口：实现导航接口 + 页面缓存。视图只认 INavigationService。</summary>
public partial class MainWindow : Window, INavigationService
{
    private readonly Dictionary<string, UserControl> _cache = new();
    private string _current = "";

    public MainWindow()
    {
        InitializeComponent();
        AppServices.Instance.Navigation = this;
        Navigate("Home");
    }

    public void SetStatus(string text) => TopStatus.Text = text;

    public void Navigate(string view)
    {
        if (_current == view) return;
        _current = view;
        if (!_cache.TryGetValue(view, out var control))
        {
            control = view switch
            {
                "Home" => new HomeView(this),
                "Search" => new SearchView(this),
                "Subject" => new SubjectView(this),
                "Player" => new PlayerView(this),
                "History" => new HistoryView(this),
                _ => new HomeView(this),
            };
            _cache[view] = control;
        }
        Host.Content = control;
        PageTitle.Text = view switch
        {
            "Home" => "新番时间表",
            "Search" => "搜索",
            "Subject" => "条目详情",
            "Player" => "播放",
            "History" => "观看历史",
            _ => "Animeko",
        };
        if (control is IView viewImpl) viewImpl.OnShown();
        FooterStatus.Text = "本地轻量版 · 无登录 · 无弹幕";
    }

    private void OnNavigate(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string tag) Navigate(tag);
    }

    /// <summary>导航到条目详情，带 Bangumi 条目 ID。</summary>
    public void OpenSubject(int subjectId)
    {
        if (_cache.TryGetValue("Subject", out var c) && c is SubjectView sv) sv.Load(subjectId);
        else
        {
            var view = new SubjectView(this);
            _cache["Subject"] = view;
            view.Load(subjectId);
        }
        Navigate("Subject");
    }

    /// <summary>导航到播放页，from 决定返回按钮落点。</summary>
    public void OpenPlayer(PlayRequest request, string from = "Subject")
    {
        if (!_cache.TryGetValue("Player", out var c) || c is not PlayerView pv)
        {
            pv = new PlayerView(this);
            _cache["Player"] = pv;
        }
        pv.Load(request, from);
        Navigate("Player");
    }
}

public interface IView
{
    void OnShown();
}
