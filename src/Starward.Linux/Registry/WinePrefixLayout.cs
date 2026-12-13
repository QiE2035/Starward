// The on-disk shape of a Wine/Proton prefix, as far as the registry layer needs it.
//
// Responsible for: naming the files that make a prefix a prefix (<c>user.reg</c>, <c>system.reg</c>,
//                  <c>drive_c</c>) and deciding whether Proton has initialised one.
// Not responsible for: creating prefixes (Proton does), or the prefix folder naming (<data>/prefixes).
// Update when: the registry mapping stops assuming <c>user.reg</c> at the prefix root.

using System.IO;

namespace Starward.Linux.Registry;

/// <summary>
/// Layout of a Proton prefix: the HKCU hive is <c>&lt;prefix&gt;/user.reg</c>, the machine hive is
/// <c>&lt;prefix&gt;/system.reg</c>, and the C: drive is <c>&lt;prefix&gt;/drive_c</c>.
/// </summary>
public static class WinePrefixLayout
{
    public const string UserReg = "user.reg";

    public const string SystemReg = "system.reg";

    public const string DriveC = "drive_c";


    /// <summary>Path of the hive that holds <c>HKEY_CURRENT_USER</c>.</summary>
    public static string UserRegPath(string prefixDirectory) => Path.Combine(prefixDirectory, UserReg);


    /// <summary>
    /// Whether Proton has already built this prefix. A directory that only holds a <c>user.reg</c> was
    /// written by us, not by Proton, and must not be handed to Proton as its compat data path.
    /// </summary>
    public static bool IsInitialized(string prefixDirectory)
    {
        if (!Directory.Exists(prefixDirectory))
        {
            return false;
        }
        return File.Exists(Path.Combine(prefixDirectory, SystemReg))
            || Directory.Exists(Path.Combine(prefixDirectory, DriveC));
    }


    /// <summary>Throws unless the prefix is usable, so no write can leave a half-built prefix behind.</summary>
    public static void EnsureInitialized(string prefixDirectory, string operation)
    {
        if (!IsInitialized(prefixDirectory))
        {
            throw new WinePrefixNotInitializedException(prefixDirectory, operation);
        }
    }
}
