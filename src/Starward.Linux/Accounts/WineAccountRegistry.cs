using Starward.Core;
using Starward.Linux.Registry;

namespace Starward.Linux.Accounts;

/// <summary>
/// A login session captured from a wine prefix's <c>user.reg</c>.
/// Sections are stored as raw registry text so a restore is byte-exact.
/// </summary>
public sealed record WineAccountSnapshot(
    string Biz,
    long Uid,
    string Name,
    string Sha256,
    DateTimeOffset CapturedAt,
    Dictionary<string, string> Sections)
{
    public string Game => new GameBiz(Biz).Game;

    public string Server => new GameBiz(Biz).Server;
}

/// <summary>
/// Captures and restores the registry sections that hold a HoYo login session.
/// </summary>
public static class WineAccountRegistry
{
    private const string SdkSection = @"Software\miHoYoSDK";

    private const string AdlCn = "MIHOYOSDK_ADL_PROD_CN_h3123967166";
    private const string AdlOversea = "MIHOYOSDK_ADL_PROD_OVERSEA_h1158948810";
    private const string LastUidHk4e = "__LastUid___h2153286551";
    private const string LastUserIdHkrpg = "App_LastUserID_h2841727341";
    private const string LastUserIdBh3 = "GENERAL_DATA_V2_LastLoginUserId_h47158221";

    public static WineAccountSnapshot Capture(WineRegistryFile file, GameBiz biz, string? name = null)
    {
        var sectionKey = GetSectionKey(biz);
        var section = file.FindSection(sectionKey)
            ?? throw new InvalidOperationException($"The registry section '{sectionKey}' was not found.");

        // Render instead of using RawText: a section that was created or edited in memory has no
        // source text yet, and an empty string here would make the snapshot un-restorable.
        var sections = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [sectionKey] = Render(file, sectionKey, section),
        };

        if (file.FindSection(SdkSection) is { } sdk)
        {
            sections[SdkSection] = Render(file, SdkSection, sdk);
        }

        var blobName = biz.Server switch
        {
            "cn" => AdlCn,
            "global" => AdlOversea,
            "bilibili" => AdlCn,
            _ => AdlCn,
        };

        var blob = section.GetBinary(blobName);
        var sha = blob is not null
            ? Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(blob))
            : Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(section.Regenerate())));

        return new WineAccountSnapshot(
            Biz: biz.Value,
            Uid: GetUid(section, biz),
            Name: name ?? string.Empty,
            Sha256: sha,
            CapturedAt: DateTimeOffset.UtcNow,
            Sections: sections);
    }

    /// <summary>
    /// The section text to store: the original slice of the file when there is one, because only
    /// that restores byte for byte; a regenerated section is the fallback for sections that were
    /// created in memory and never saved.
    /// </summary>
    private static string Render(WineRegistryFile file, string key, WineRegistrySection section)
        => file.GetSectionRaw(key) is { Length: > 0 } raw ? raw : section.Regenerate();

    public static void Apply(WineRegistryFile file, WineAccountSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(snapshot);

        foreach (var (key, raw) in snapshot.Sections)
        {
            file.ReplaceSectionRaw(key, raw);
        }
    }

    public static long GetUid(WineRegistrySection section, GameBiz biz)
    {
        return biz.Game switch
        {
            GameBiz.hk4e => section.GetBinary(LastUidHk4e) is { } uidBytes
                ? ParseUid(System.Text.Encoding.UTF8.GetString(uidBytes))
                : 0,
            GameBiz.hkrpg => section.GetDWord(LastUserIdHkrpg) ?? 0,
            GameBiz.bh3 => section.GetDWord(LastUserIdBh3) ?? 0,
            _ => 0,
        };
    }

    public static string GetSectionKey(GameBiz biz)
    {
        var hive = biz.GetGameRegistryKey();
        const string prefix = @"HKEY_CURRENT_USER\";
        return hive.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? hive[prefix.Length..] : hive;
    }

    private static long ParseUid(string text)
    {
        var trimmed = text.Trim('\0', ' ', '\r', '\n', '\t');
        return long.TryParse(trimmed, out var uid) ? uid : 0;
    }
}
