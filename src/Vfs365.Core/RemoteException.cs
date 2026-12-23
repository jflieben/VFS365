namespace Vfs365.Core;

/// <summary>
/// Gone: a delta link that expired (410); the caller starts over. ReadOnly: SharePoint keeps the site read-only for now
/// (serviceReadOnly: maintenance, a site or geo move); writes are retried later like Unavailable.
/// </summary>
public enum RemoteError { NotFound, AccessDenied, Throttled, Locked, Conflict, Unavailable, Gone, ReadOnly, Rejected, StorageFull, Other }

/// <summary>A failed call to Microsoft 365, classified so front ends can map it without knowing HTTP.</summary>
public class RemoteException(RemoteError error, string message) : Exception(message)
{
    public RemoteError Error { get; } = error;

    /// <summary>For a Conflict: the item as it is now, when it was read.</summary>
    public Drive.DriveItemInfo? Current { get; init; }
}
