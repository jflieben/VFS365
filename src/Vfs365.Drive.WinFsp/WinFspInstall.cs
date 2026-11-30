using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Vfs365.Drive.WinFsp;

/// <summary>The installed WinFsp, read from its install folder, and whether the winfsp.net VFS365 is built with accepts it.</summary>
public static class WinFspInstall
{
    /// <summary>
    /// The oldest WinFsp winfsp.net accepts: the same major version, this minor version or later (its Api.CheckVersion). An older DLL
    /// fails its type initializer, for the rest of the process. Moves with the winfsp.net pin.
    /// </summary>
    public static readonly Version Needed = new(2, 2);

    /// <summary>WinFsp's DLL for this process's architecture, as winfsp.net loads it; null when WinFsp isn't installed.</summary>
    public static string? Dll()
    {
        try
        {
            using var hive = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
            using var key = hive.OpenSubKey(@"SOFTWARE\WinFsp");
            if (key?.GetValue("InstallDir") is not string folder)
            {
                return null;
            }
            var arch = RuntimeInformation.ProcessArchitecture switch { Architecture.Arm64 => "a64", Architecture.X86 => "x86", _ => "x64" };
            var dll = Path.Combine(folder, "bin", $"winfsp-{arch}.dll");
            return File.Exists(dll) ? dll : null;
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }

    /// <summary>The installed DLL's version (major.minor.build), or null when WinFsp isn't installed or its version can't be read.</summary>
    public static Version? Installed() => Dll() is { } dll ? Parse(FileVersionInfo.GetVersionInfo(dll).FileVersion) : null;

    /// <summary>The numeric start of a WinFsp file version such as "2.2.26323.b0508fa"; null when it has none.</summary>
    public static Version? Parse(string? fileVersion)
    {
        var parts = (fileVersion ?? "").Split('.');
        var numbers = new List<int>();
        foreach (var part in parts.Take(3))
        {
            if (!int.TryParse(part, out var number) || number < 0)
            {
                break;
            }
            numbers.Add(number);
        }
        return numbers.Count switch
        {
            0 or 1 => null,
            2 => new Version(numbers[0], numbers[1]),
            _ => new Version(numbers[0], numbers[1], numbers[2]),
        };
    }

    public static bool Supported(Version installed) => installed.Major == Needed.Major && installed.Minor >= Needed.Minor;
}

/// <summary>The installed WinFsp is one winfsp.net refuses; thrown before winfsp.net is touched, so a later try still works.</summary>
public sealed class WinFspTooOldException(Version installed)
    : IOException($"WinFsp {installed} is installed; VFS365 needs WinFsp {WinFspInstall.Needed} (2026) or later")
{
    public Version Installed { get; } = installed;
}
