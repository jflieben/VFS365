using System.Collections.Concurrent;

namespace Vfs365.Core.Drive;

public sealed partial class DriveEngine
{
    /// <summary>
    /// Raised when a folder listing starts (Explorer, an app, a search crawl); loads ahead, refreshes and change feeds don't raise it.
    /// Raised on file system threads: handlers only note it and return, and never throw. The Explorer search watcher wakes on it.
    /// </summary>
    public event Action? FolderListed;

    /// <summary>What a page of a folder listing costs in SharePoint's resource units.</summary>
    public const int ListingPageUnits = 2;

    readonly ConcurrentDictionary<ListingMeter, byte> meters = new();
    readonly ConcurrentDictionary<ListingHold, byte> holds = new();

    /// <summary>
    /// Counts from now what folder listings read from Microsoft 365 at or below <paramref name="volumePath"/> cost, loads ahead and
    /// refreshes included (Explorer's own search crawl, policy ExplorerSearch Allow). Cached listings cost nothing. Dispose to stop.
    /// </summary>
    public ListingMeter MeasureListings(string volumePath)
    {
        var meter = new ListingMeter(volumePath.TrimEnd('\\'), this);
        meters[meter] = 0;
        return meter;
    }

    /// <summary>
    /// From now on, listings at or below <paramref name="volumePath"/> asked for by process <paramref name="processId"/> that would be
    /// read from Microsoft 365 fail with access denied; listings in memory (also stale or still loading) are served. Ends Explorer's own
    /// search crawl at its budget while what it found stays on screen (policy ExplorerSearch Allow). Never empty listings instead: a copy
    /// or move by that process would take a refused folder for an empty one. Deletes check folders without it. Dispose to end it;
    /// <see cref="ListingHold.LastListed"/> tells when that process last listed there (the crawl has ended once it stays quiet).
    /// </summary>
    public ListingHold HoldListings(string volumePath, uint processId)
    {
        var hold = new ListingHold(volumePath.TrimEnd('\\'), processId, this);
        holds[hold] = 0;
        return hold;
    }

    /// <summary>
    /// A listing of <paramref name="directory"/> that <paramref name="requester"/> may not have read from Microsoft 365 now. Counts as
    /// that process listing there, served or refused.
    /// </summary>
    bool Held(FsEntry directory, uint requester)
    {
        if (requester == 0 || holds.IsEmpty)
        {
            return false;
        }
        var held = false;
        foreach (var hold in holds.Keys)
        {
            if (hold.ProcessId == requester && Covers(hold.Below, directory.Path))
            {
                hold.Listed();
                held = true;
            }
        }
        return held;
    }

    static bool Covers(string below, string path) =>
        below.Length == 0
        || path.StartsWith(below, StringComparison.OrdinalIgnoreCase) && (path.Length == below.Length || path[below.Length] == '\\');

    /// <summary>A listing page arrived from Microsoft 365 (<paramref name="first"/>: a folder's first): counted for the meters above it.</summary>
    void Charge(string driveId, string folderPath, bool first)
    {
        if (meters.IsEmpty || ns.VolumePathOf(driveId, folderPath) is not { } path)
        {
            return;
        }
        foreach (var meter in meters.Keys)
        {
            if (Covers(meter.Below, path))
            {
                meter.Add(ListingPageUnits, first);
            }
        }
    }

    public sealed class ListingMeter : IDisposable
    {
        readonly DriveEngine engine;
        int units, folders;

        internal ListingMeter(string below, DriveEngine engine) => (Below, this.engine) = (below, engine);

        internal string Below { get; }

        /// <summary>Resource units counted so far.</summary>
        public int Units => Volatile.Read(ref units);

        /// <summary>Folders read from Microsoft 365 so far.</summary>
        public int Folders => Volatile.Read(ref folders);

        internal void Add(int cost, bool first)
        {
            Interlocked.Add(ref units, cost);
            if (first)
            {
                Interlocked.Increment(ref folders);
            }
        }

        public void Dispose() => engine.meters.TryRemove(this, out _);
    }

    public sealed class ListingHold : IDisposable
    {
        readonly DriveEngine engine;
        long lastListed = Environment.TickCount64;

        internal ListingHold(string below, uint processId, DriveEngine engine) => (Below, ProcessId, this.engine) = (below, processId, engine);

        internal string Below { get; }

        internal uint ProcessId { get; }

        /// <summary>When the held process last listed a folder there (<see cref="Environment.TickCount64"/>), or when the hold began.</summary>
        public long LastListed => Interlocked.Read(ref lastListed);

        internal void Listed() => Interlocked.Exchange(ref lastListed, Environment.TickCount64);

        public void Dispose() => engine.holds.TryRemove(this, out _);
    }
}
