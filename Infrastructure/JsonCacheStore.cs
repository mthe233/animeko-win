using System.Text.Json;
using AnimekoWin.Contracts;

namespace AnimekoWin.Services;

/// <summary>本地 JSON 缓存实现，原子替换写入，失败不影响功能。</summary>
public sealed class JsonCacheStore : ICacheStore
{
    private static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AnimekoWin", "cache");

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    static JsonCacheStore() => Directory.CreateDirectory(Dir);

    private static string PathOf(string key) =>
        Path.Combine(Dir, string.Concat(key.Select(c => char.IsLetterOrDigit(c) ? c : '_')) + ".json");

    public async Task<T?> ReadAsync<T>(string key) where T : class
    {
        try
        {
            var path = PathOf(key);
            if (!File.Exists(path)) return null;
            await using var fs = File.OpenRead(path);
            return await JsonSerializer.DeserializeAsync<T>(fs, Json);
        }
        catch (Exception) { return null; }
    }

    public async Task WriteAsync<T>(string key, T value)
    {
        try
        {
            var path = PathOf(key);
            var tmp = path + ".tmp";
            await using (var fs = File.Create(tmp))
                await JsonSerializer.SerializeAsync(fs, value, Json);
            File.Move(tmp, path, true);
        }
        catch (Exception) { /* 缓存失败不影响功能 */ }
    }
}
