using System.Collections.Concurrent;
using System.Windows;
using System.Windows.Media.Imaging;

namespace AnimekoWin.Services;

/// <summary>
/// 封面异步加载：并发闸门 + 3 秒硬超时 + 内存缓存 + 失败 host 熔断。
/// 时间表一次要渲染上百张缩略图，不做限流会打满连接池拖慢首屏。
/// </summary>
public static class ImageLoader
{
    private static readonly HttpClient Http = new(new SocketsHttpHandler
    {
        MaxConnectionsPerServer = 6,
        ConnectTimeout = TimeSpan.FromSeconds(2),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    })
    { Timeout = TimeSpan.FromSeconds(5) };

    // 同时最多 6 张在下载，其余排队；避免 100+ 张封面同时发起请求
    private static readonly SemaphoreSlim Gate = new(6, 6);

    private static readonly ConcurrentDictionary<string, BitmapImage?> Memory = new();
    private static readonly ConcurrentDictionary<string, byte> FailedHosts = new();

    public static async Task<BitmapImage?> GetAsync(string? url, int decodeWidth = 180, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return null;
        if (FailedHosts.ContainsKey(uri.Host)) return null;
        if (Memory.TryGetValue(url, out var cached)) return cached;

        byte[] bytes;
        await Gate.WaitAsync(ct);
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(3));
            bytes = await Http.GetByteArrayAsync(uri, cts.Token);
            if (bytes.Length == 0 || bytes.Length > 4 * 1024 * 1024)
            {
                Memory[url] = null;
                return null;
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            FailedHosts[uri.Host] = 0;
            Memory[url] = null;
            return null;
        }
        catch (OperationCanceledException) { return null; }
        catch (Exception)
        {
            FailedHosts[uri.Host] = 0;
            Memory[url] = null;
            return null;
        }
        finally
        {
            Gate.Release();
        }

        try
        {
            var image = await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                var bmp = new BitmapImage();
                using var ms = new MemoryStream(bytes);
                bmp.BeginInit();
                bmp.StreamSource = ms;
                bmp.DecodePixelWidth = decodeWidth;
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            });
            Memory[url] = image;
            return image;
        }
        catch (Exception)
        {
            Memory[url] = null;
            return null;
        }
    }
}
