// First-run layout for the XDG data directory.
//
// Responsible for: creating the folders upstream expects to exist before it starts, and writing the
//                  portable config file that points at them (upstream asks the user for this folder in
//                  its setup flow, which the Linux port has no equivalent of yet).
// Not responsible for: reading AppConfig — upstream does that itself once the file exists.
// Update when: upstream adds another mandatory folder or the app gains a first-run dialog.

using System;
using System.IO;
using System.Text;

namespace Starward.Linux.Platform;

public static class AppDataLayout
{
    /// <summary>Root under XDG data, matching the folder upstream derives from LocalApplicationData.</summary>
    public static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Starward");

    /// <summary>Where upstream keeps the databases, cache and logs of the current profile.</summary>
    public static string UserDataFolder => Path.Combine(Root, "userdata");

    public static string ConfigPath => Path.Combine(Root, "config.ini");

    /// <summary>
    /// 上游默认把游戏装到 <c>%ProgramFiles%\HoYoGame</c>；Linux 没有 Program Files，
    /// 用 <c>~/Games/HoYoGame</c>——和本机既有客户端目录同一层，用户不用改路径。
    /// </summary>
    public static string DefaultGameRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Games", "HoYoGame");

    /// <summary>Creates the layout and a config file naming the data folder, if the file is not there yet.</summary>
    public static void EnsureSeeded(string language = "zh-CN")
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(UserDataFolder);
        if (!File.Exists(ConfigPath))
        {
            var text = new StringBuilder()
                .AppendLine("[Starward]")
                .Append("Language=").AppendLine(language)
                .Append("UserDataFolder=").AppendLine(UserDataFolder)
                .ToString();
            File.WriteAllText(ConfigPath, text);
        }
    }
}
