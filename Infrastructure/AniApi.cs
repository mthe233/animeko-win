using System.Net;
using System.Text.Json;
using AnimekoWin.Contracts;
using AnimekoWin.Models;

namespace AnimekoWin.Services;

/// <summary>Ani 服务端匿名接口实现。单例 HttpClient + 连接池 + 取消。</summary>
public sealed class AniApi : IAniApi
{
    private const string Base = "https://api.animeko.org";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultBufferSize = 64 * 1024,
    };

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var handler = new SocketsHttpHandler
        {
            MaxConnectionsPerServer = 8,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
            ConnectTimeout = TimeSpan.FromSeconds(6),
        };
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(12) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("AnimekoWin/1.0");
        client.DefaultRequestHeaders.AcceptEncoding.ParseAdd("gzip");
        return client;
    }

    private static async Task<T?> Get<T>(string path, CancellationToken ct) where T : class
    {
        try
        {
            using var resp = await Http.GetAsync(Base + path, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!resp.IsSuccessStatusCode) return null;
            await using var stream = await resp.Content.ReadAsStreamAsync(ct);
            return await JsonSerializer.DeserializeAsync<T>(stream, Json, ct);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return null; }
    }

    public Task<AiringResponse?> AiringAsync(string today, string timeZone, CancellationToken ct = default) =>
        Get<AiringResponse>($"/v1/schedule/airing?today={Uri.EscapeDataString(today)}&timeZone={Uri.EscapeDataString(timeZone)}", ct);

    public Task<SubjectItem?> SubjectAsync(int id, CancellationToken ct = default) =>
        Get<SubjectItem>($"/v2/subjects/{id}", ct);

    public Task<SearchResponse?> SearchAsync(string q, CancellationToken ct = default) =>
        Get<SearchResponse>($"/v2/subjects/search?q={Uri.EscapeDataString(q)}&limit=40", ct);
}
