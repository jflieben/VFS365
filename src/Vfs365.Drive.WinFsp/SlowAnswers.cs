using System.ComponentModel;
using System.Diagnostics;

namespace Vfs365.Drive.WinFsp;

/// <summary>
/// Logs the file system answers that kept a program waiting, and which program. When Explorer or an app hung, the log then tells
/// whether it was waiting for the drive: no "slow:" line at that time means it wasn't. At most <see cref="PerWindow"/> lines per
/// <see cref="Window"/>; what was left out is counted in the next line.
/// </summary>
sealed class SlowAnswers(Action<string>? log)
{
    /// <summary>Someone notices: opening, looking up and listing.</summary>
    public static readonly TimeSpan Looking = TimeSpan.FromSeconds(3);

    /// <summary>Transfers take time by nature: reading content, and saves that upload before the close or rename returns.</summary>
    public static readonly TimeSpan Transfer = TimeSpan.FromSeconds(10);

    public const int PerWindow = 10;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(5);

    readonly Lock gate = new();
    TimeSpan windowStart = TimeSpan.MinValue;
    int logged, leftOut;

    /// <summary>Monotonic time and process names; replaceable for tests.</summary>
    public Func<TimeSpan> Monotonic { get; init; } = () => TimeSpan.FromMilliseconds(Environment.TickCount64);
    public Func<uint, string> Program { get; init; } = NameOf;

    /// <summary>Logs an answer that took at least <paramref name="from"/>.</summary>
    /// <param name="process">The process that waited; 0 when unknown.</param>
    public void Note(string what, string path, uint process, TimeSpan took, TimeSpan from)
    {
        if (log is null || took < from)
        {
            return;
        }
        int missed;
        lock (gate)
        {
            var now = Monotonic();
            if (windowStart == TimeSpan.MinValue || now - windowStart >= Window)
            {
                (windowStart, logged) = (now, 0);
            }
            if (logged == PerWindow)
            {
                leftOut++;
                return;
            }
            logged++;
            (missed, leftOut) = (leftOut, 0);
        }
        log($"slow: {what} {path}{(process == 0 ? "" : $" for {Program(process)}")} took {took.TotalSeconds:0.0} s{(missed == 0 ? "" : $" ({missed} more since the last such line)")}");
    }

    static string NameOf(uint process)
    {
        try
        {
            using var found = Process.GetProcessById((int)process);
            return $"{found.ProcessName}.exe ({process})";
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return $"process {process}"; // ended meanwhile
        }
    }
}
