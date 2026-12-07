// Machine identity for Linux.
//
// Responsible for: the two identifiers upstream takes from the Windows registry (BIOS version and
//                  MachineGuid) so a device id can be derived the same way on Linux.
// Not responsible for: privacy, anonymisation, or persistence of the derived id.
// Update when: the upstream derivation changes or a distribution moves the machine id file.

using System;
using System.IO;

namespace Starward.Linux.Platform;

public static class MachineIdentity
{
    /// <summary>BIOS version as exposed by DMI; empty when the kernel does not export it.</summary>
    public static string BiosVersion => ReadFirst("/sys/class/dmi/id/bios_version", "/sys/devices/virtual/dmi/id/bios_version") ?? "";

    /// <summary>Stable per-installation id, the Linux counterpart of the registry MachineGuid.</summary>
    public static string MachineId => ReadFirst("/etc/machine-id", "/var/lib/dbus/machine-id") ?? "";

    private static string? ReadFirst(params string[] paths)
    {
        foreach (string path in paths)
        {
            try
            {
                if (File.Exists(path))
                {
                    string text = File.ReadAllText(path).Trim();
                    if (text.Length > 0)
                    {
                        return text;
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Unreadable DMI entry is normal in containers; fall through to the next source.
            }
        }
        return null;
    }
}
