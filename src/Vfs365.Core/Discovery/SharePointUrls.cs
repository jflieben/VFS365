using System.Text.RegularExpressions;

namespace Vfs365.Core.Discovery;

public static partial class SharePointUrls
{
    /// <summary>Tenant SharePoint root from a OneDrive URL: https://contoso-my.sharepoint.com/personal/x becomes https://contoso.sharepoint.com.</summary>
    public static string TenantRootFromOneDriveUrl(string oneDriveUrl)
    {
        var uri = new Uri(oneDriveUrl);
        var host = Regex.Replace(uri.Host, @"^([^.]+)-my\.", "$1.", RegexOptions.IgnoreCase);
        return $"{uri.Scheme}://{host}";
    }

    /// <summary>The OneDrive host of a tenant root: https://contoso.sharepoint.com becomes https://contoso-my.sharepoint.com.</summary>
    public static string OneDriveRoot(string tenantRoot)
    {
        var uri = new Uri(tenantRoot);
        var dot = uri.Host.IndexOf('.');
        return dot < 0 ? $"{uri.Scheme}://{uri.Host}" : $"{uri.Scheme}://{uri.Host[..dot]}-my{uri.Host[dot..]}";
    }

    /// <summary>Web URL from a library path as search returns it: drops /Forms/*.aspx and the library folder.</summary>
    public static string? WebUrlFromListPath(string? listPath)
    {
        if (string.IsNullOrWhiteSpace(listPath) || !Uri.TryCreate(listPath, UriKind.Absolute, out var uri))
        {
            return null;
        }

        var path = Regex.Replace(Uri.UnescapeDataString(uri.AbsolutePath), @"/Forms/[^/]+\.aspx$", "", RegexOptions.IgnoreCase);
        var segments = path.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        var root = $"{uri.Scheme}://{uri.Host}";
        return segments.Length >= 2 ? $"{root}/{string.Join('/', segments[..^1])}" : root;
    }

    /// <summary>
    /// The personal site (OneDrive) a URL lies in, as https://contoso-my.sharepoint.com/personal/ann_contoso_com (the URL's case);
    /// null for any other URL. Any geo's OneDrive host counts (contosoeur-my).
    /// </summary>
    public static string? PersonalSite(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || !uri.Host.Split('.')[0].EndsWith("-my", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length >= 2 && segments[0].Equals("personal", StringComparison.OrdinalIgnoreCase)
            ? $"https://{uri.Host}/{segments[0]}/{Uri.UnescapeDataString(segments[1])}"
            : null;
    }

    /// <summary>Whether two URLs lie in the same personal site.</summary>
    public static bool SamePersonalSite(string? a, string? b) =>
        PersonalSite(a) is { } first && PersonalSite(b) is { } second && first.Equals(second, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The SharePoint path a browser link stands for, decoded and without a trailing slash: sharing links (/:w:/r/sites/x/..., /:w:/s/x/...
    /// for /sites/x, t for /teams/x, /:f:/g/personal/x/... for a OneDrive), view and folder links (?id= or RootFolder=, also OneDrive's
    /// /my?id=), and pages (_layouts, Forms, SitePages) as the web or library they belong to.
    /// </summary>
    public static string LocationPath(Uri uri)
    {
        var path = Uri.UnescapeDataString(uri.AbsolutePath);
        if (SharingLink().Match(path) is { Success: true } share)
        {
            var rest = share.Groups[2].Value;
            var first = rest.Split('/')[0];
            path = share.Groups[1].Value.ToLowerInvariant() switch
            {
                "s" => $"/sites/{first}",
                "t" => $"/teams/{first}",
                _ => $"/{rest}",
            };
        }
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        if ((query["id"] ?? query["RootFolder"]) is { } folder && folder.StartsWith('/'))
        {
            path = folder;
        }
        foreach (var page in new[] { "/_layouts/", "/Forms/", "/SitePages/", "/_api/", "/_vti_bin/" })
        {
            if (path.IndexOf(page, StringComparison.OrdinalIgnoreCase) is var at and >= 0)
            {
                path = path[..at];
            }
        }
        return path.TrimEnd('/');
    }

    [GeneratedRegex(@"^/:[a-z]:/([a-z])/(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex SharingLink();
}
