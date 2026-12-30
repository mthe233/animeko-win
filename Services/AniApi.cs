using System.Net;
using System.Net.Http;
using System.Text.Json;
using AnimekoWin.Models;

namespace AnimekoWin.Services;

/// <summary>Ani 服务端匿名接口。单例 HttpClient + 连接池，全部异步并支持取消。</summary>
public static class AniApi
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

    public static Task<LatestSeasonsResponse?> LatestSeasons(CancellationToken ct = default) =>
        Get<LatestSeasonsResponse>("/v1/schedule/seasons/latest", ct);

    public static Task<SeasonResponse?> Season(string seasonId, CancellationToken ct = default) =>
        Get<SeasonResponse>($"/v1/schedule/season/{Uri.EscapeDataString(seasonId)}", ct);

    public static Task<TrendsResponse?> Trends(CancellationToken ct = default) =>
        Get<TrendsResponse>("/v1/trends", ct);

    public static Task<SearchResponse?> Search(string q, CancellationToken ct = default) =>
        Get<SearchResponse>($"/v2/subjects/search?q={Uri.EscapeDataString(q)}&limit=40", ct);

    public static Task<SubjectItem?> Subject(int id, CancellationToken ct = default) =>
        Get<SubjectItem>($"/v2/subjects/{id}", ct);
}
