using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Starward.Core;
using Starward.Core.DeviceFp;
using Starward.Core.GameRecord;
using Starward.Core.GameRecord.Genshin;
using Starward.Core.GameRecord.Genshin.DailyNote;
using Starward.Core.GameRecord.StarRail;
using Starward.Core.GameRecord.StarRail.DailyNote;
using Starward.Core.GameRecord.ZZZ;
using Starward.Core.GameRecord.ZZZ.DailyNote;
using Starward.Linux.Data;
using Starward.Core.GameRecord.Genshin.SpiralAbyss;
using Starward.Core.GameRecord.StarRail.ForgottenHall;
using Starward.Core.GameRecord.ZZZ.ShiyuDefense;

namespace Starward.Linux.GameRecord;

/// <summary>
/// Raised when the record API answers with a non-zero retcode.
/// </summary>
/// <remarks>
/// The message the API sends is already user-facing ("请先登录", "登录已过期"), so it is carried through instead
/// of being replaced by a generic failure text.
/// </remarks>
public sealed class GameRecordException : Exception
{
    public GameRecordException(int returnCode, string? message, Exception? inner = null)
        // The API already puts the code in brackets inside its message; appending it again reads as a typo.
        : base(message is { Length: > 0 } ? message : $"接口返回 {returnCode}", inner)
    {
        ReturnCode = returnCode;
    }

    public int ReturnCode { get; }
}


/// <summary>
/// Reads a player's battle records through the game's own record APIs.
/// </summary>
/// <remarks>
/// <para>
/// All of the protocol lives in <c>Starward.Core.GameRecord</c>; this type only picks the right client for the
/// region, hands it a device fingerprint and remembers the language. Nothing here is Windows-specific, which is
/// why the feature needs no rewriting — only a page.
/// </para>
/// <para>
/// The device fingerprint is generated locally and kept in the settings table: the API rejects requests without
/// one, and regenerating it on every call would look like a new device each time.
/// </para>
/// </remarks>
public sealed class GameRecordService
{
    internal const string DeviceInfoKey = "GameRecord.DeviceInfo";

    private readonly HyperionGenshinClient _hyperionGenshin;
    private readonly HoyolabGenshinClient _hoyolabGenshin;
    private readonly HyperionStarRailClient _hyperionStarRail;
    private readonly HoyolabStarRailClient _hoyolabStarRail;
    private readonly HyperionZZZClient _hyperionZZZ;
    private readonly HoyolabZZZClient _hoyolabZZZ;
    private readonly DeviceFpClient _deviceFp;
    private readonly Func<string?> _readDeviceJson;
    private readonly Action<string> _writeDeviceJson;

    public GameRecordService(HttpClient? http = null)
        : this(http, ReadStoredDevice, WriteStoredDevice)
    {
    }

    /// <param name="readDeviceJson">Supplies the stored fingerprint; null when the table has none yet.</param>
    /// <param name="writeDeviceJson">Persists a freshly produced fingerprint.</param>
    internal GameRecordService(HttpClient? http, Func<string?> readDeviceJson, Action<string> writeDeviceJson)
    {
        ArgumentNullException.ThrowIfNull(readDeviceJson);
        ArgumentNullException.ThrowIfNull(writeDeviceJson);

        var handler = new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All };
        HttpClient client = http ?? new HttpClient(handler) { DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrHigher };

        _hyperionGenshin = new HyperionGenshinClient(client);
        _hoyolabGenshin = new HoyolabGenshinClient(client);
        _hyperionStarRail = new HyperionStarRailClient(client);
        _hoyolabStarRail = new HoyolabStarRailClient(client);
        _hyperionZZZ = new HyperionZZZClient(client);
        _hoyolabZZZ = new HoyolabZZZClient(client);
        _deviceFp = new DeviceFpClient(client);
        _readDeviceJson = readDeviceJson;
        _writeDeviceJson = writeDeviceJson;
    }

    private AndroidDeviceInfo? _miHoYoDevice;
    private AndroidDeviceInfo? _hoyoverseDevice;


    /// <summary>Whether this game has a record API at all.</summary>
    public static bool Supports(GameBiz biz) => biz.Game is "hk4e" or "hkrpg" or "nap";


    /// <summary>
    /// Roles bound to the cookie, for the region the game belongs to.
    /// </summary>
    public async Task<IReadOnlyList<GameRecordRole>> GetRolesAsync(GameBiz biz, string cookie, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(biz);
        if (string.IsNullOrWhiteSpace(cookie))
        {
            throw new ArgumentException("需要 Cookie 才能读取战绩", nameof(cookie));
        }

        IGameRecordClient client = await ClientForAsync(biz, ct).ConfigureAwait(false);
        try
        {
            List<GameRecordRole> roles = await client.GetGameRolesAsync(biz, cookie, ct).ConfigureAwait(false);
            foreach (GameRecordRole role in roles)
            {
                role.Cookie = cookie;
            }

            return roles;
        }
        catch (miHoYoApiException ex)
        {
            throw new GameRecordException(ex.ReturnCode, ex.Message, ex);
        }
    }


    /// <summary>Genshin's real-time stamina note.</summary>
    public async Task<GenshinDailyNote> GetGenshinNoteAsync(GameRecordRole role, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(role);
        (await ClientForAsync(role.GameBiz, ct).ConfigureAwait(false)).Language = Language();

        try
        {
            var client = (IGameRecordGenshinClient)(await ClientForAsync(role.GameBiz, ct).ConfigureAwait(false));
            return await client.GetGenshinDailyNoteAsync(role, ct).ConfigureAwait(false);
        }
        catch (miHoYoApiException ex)
        {
            throw new GameRecordException(ex.ReturnCode, ex.Message, ex);
        }
    }


    /// <summary>Star Rail's real-time stamina note.</summary>
    public async Task<StarRailDailyNote> GetStarRailNoteAsync(GameRecordRole role, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(role);
        try
        {
            var client = (IGameRecordStarRailClient)(await ClientForAsync(role.GameBiz, ct).ConfigureAwait(false));
            return await client.GetStarRailDailyNoteAsync(role, ct).ConfigureAwait(false);
        }
        catch (miHoYoApiException ex)
        {
            throw new GameRecordException(ex.ReturnCode, ex.Message, ex);
        }
    }


    /// <summary>Genshin's Spiral Abyss for one schedule; the API returns the previous one too, so pass it in.</summary>
    public async Task<SpiralAbyssInfo> GetSpiralAbyssAsync(GameRecordRole role, int schedule, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(role);
        try
        {
            var client = (IGameRecordGenshinClient)(await ClientForAsync(role.GameBiz, ct).ConfigureAwait(false));
            return await client.GetSpiralAbyssInfoAsync(role, schedule, ct).ConfigureAwait(false);
        }
        catch (miHoYoApiException ex)
        {
            throw new GameRecordException(ex.ReturnCode, ex.Message, ex);
        }
    }


    /// <summary>Star Rail's Forgotten Hall for one schedule.</summary>
    public async Task<ForgottenHallInfo> GetForgottenHallAsync(GameRecordRole role, int schedule, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(role);
        try
        {
            var client = (IGameRecordStarRailClient)(await ClientForAsync(role.GameBiz, ct).ConfigureAwait(false));
            return await client.GetForgottenHallInfoAsync(role, schedule, ct).ConfigureAwait(false);
        }
        catch (miHoYoApiException ex)
        {
            throw new GameRecordException(ex.ReturnCode, ex.Message, ex);
        }
    }


    /// <summary>ZZZ's Shiyu Defense for one schedule.</summary>
    public async Task<ShiyuDefenseWrapper> GetShiyuDefenseAsync(GameRecordRole role, int schedule, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(role);
        try
        {
            var client = (IGameRecordZZZClient)(await ClientForAsync(role.GameBiz, ct).ConfigureAwait(false));
            return await client.GetShiyuDefenseInfoAsync(role, schedule, ct).ConfigureAwait(false);
        }
        catch (miHoYoApiException ex)
        {
            throw new GameRecordException(ex.ReturnCode, ex.Message, ex);
        }
    }


    /// <summary>ZZZ's real-time stamina note.</summary>
    public async Task<ZZZDailyNote> GetZZZNoteAsync(GameRecordRole role, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(role);
        try
        {
            var client = (IGameRecordZZZClient)(await ClientForAsync(role.GameBiz, ct).ConfigureAwait(false));
            return await client.GetZZZDailyNoteAsync(role, ct).ConfigureAwait(false);
        }
        catch (miHoYoApiException ex)
        {
            throw new GameRecordException(ex.ReturnCode, ex.Message, ex);
        }
    }


    private async Task<IGameRecordClient> ClientForAsync(GameBiz biz, CancellationToken ct)
    {
        IGameRecordClient client = (biz.Game, Region(biz)) switch
        {
            ("hk4e", ServerRegion.miHoYo) => _hyperionGenshin,
            ("hk4e", _) => _hoyolabGenshin,
            ("hkrpg", ServerRegion.miHoYo) => _hyperionStarRail,
            ("hkrpg", _) => _hoyolabStarRail,
            ("nap", ServerRegion.miHoYo) => _hyperionZZZ,
            ("nap", _) => _hoyolabZZZ,
            _ => throw new NotSupportedException($"没有 {biz} 的战绩接口"),
        };

        client.DeviceInfo = await DeviceForAsync(Region(biz), ct).ConfigureAwait(false);
        client.Language = Language();
        return client;
    }


    /// <summary>
    /// The region a game belongs to, from its <c>cn</c>/<c>global</c> suffix.
    /// </summary>
    internal static ServerRegion Region(GameBiz biz) => biz.Server switch
    {
        // Bilibili runs the mainland client against the mainland API; only the store front differs.
        "cn" or "bilibili" => ServerRegion.miHoYo,
        "global" => ServerRegion.HoYoverse,
        _ => throw new NotSupportedException($"没有 {biz} 的战绩接口"),
    };


    internal static string Language()
    {
        string name = CultureInfo.CurrentUICulture.Name;
        return string.IsNullOrEmpty(name) ? "zh-cn" : name;
    }


    private async Task<AndroidDeviceInfo> DeviceForAsync(ServerRegion region, CancellationToken ct)
    {
        AndroidDeviceInfo? cached = region == ServerRegion.miHoYo ? _miHoYoDevice : _hoyoverseDevice;
        if (cached is not null)
        {
            return cached;
        }

        AndroidDeviceInfo info = LoadDeviceInfo(_readDeviceJson());
        try
        {
            DeviceFpResult result = await _deviceFp.GetDeviceFpAsync(region, info, ct).ConfigureAwait(false);
            info.DeviceFp = result.DeviceFp;
            info.BbsDeviceFp = result.DeviceFp;
            if (region == ServerRegion.HoYoverse)
            {
                info.HoyolabDeviceFp = result.DeviceFp;
            }

            _writeDeviceJson(JsonSerializer.Serialize(info, DeviceFpJsonContext.Default.AndroidDeviceInfo));
        }
        catch (Exception ex) when (ex is HttpRequestException or miHoYoApiException or TaskCanceledException)
        {
            // A fingerprint is a nicety; the record call itself still works with the random one.
            Logger.Warn($"device fingerprint unavailable: {ex.Message}");
        }

        if (region == ServerRegion.miHoYo)
        {
            _miHoYoDevice = info;
        }
        else
        {
            _hoyoverseDevice = info;
        }

        return info;
    }


    internal static AndroidDeviceInfo LoadDeviceInfo(string? json)
    {
        AndroidDeviceInfo? info = null;
        if (!string.IsNullOrWhiteSpace(json))
        {
            try
            {
                info = JsonSerializer.Deserialize(json, DeviceFpJsonContext.Default.AndroidDeviceInfo);
            }
            catch (JsonException)
            {
                info = null;
            }
        }

        info ??= AndroidDeviceInfo.CreateRandom();
        if (info.ExtFields is { } ext && ext.AppUpdateTimeDiff < GameRecordClientBase.AppReleaseTimestamp)
        {
            long now = Math.Max(DateTimeOffset.Now.ToUnixTimeSeconds(), GameRecordClientBase.AppReleaseTimestamp);
            ext.AppUpdateTimeDiff = Random.Shared.NextInt64(GameRecordClientBase.AppReleaseTimestamp, now);
        }

        return info;
    }


    private static string? ReadStoredDevice()
    {
        try
        {
            return StarwardDatabase.GetValue<string?>(DeviceInfoKey, null);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
            return null;
        }
    }


    private static void WriteStoredDevice(string json)
    {
        try
        {
            StarwardDatabase.SetValue(DeviceInfoKey, json);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
            Logger.Warn($"could not store device fingerprint: {ex.Message}");
        }
    }
}
