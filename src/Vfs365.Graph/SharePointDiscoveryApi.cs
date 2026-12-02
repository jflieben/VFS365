using System.Net;
using System.Text.Json;
using System.Xml;
using Vfs365.Core.Discovery;

namespace Vfs365.Graph;

/// <summary>Discovery calls: Graph for the user's OneDrive and library drives, SharePoint REST for search and metadata.</summary>
public sealed class SharePointDiscoveryApi(M365Client client) : ISharePointDiscoveryApi
{
    const string SelectProperties = "Title,Path,ListId,SiteId,WebId,SPWebUrl,SPSiteUrl,SiteTitle,SiteTemplate,DocId";
    const string ListSelect = "Title,Hidden,BaseTemplate,IsCatalog,IsSystemList,TemplateFeatureId,ForceCheckout,ExcludeFromOfflineClient,ItemCount,EntityTypeName";
    const string ClientType = "VFS365";

    /// <summary>Also gives the client the tenant's SharePoint host when it has none yet, so tokens go only to the tenant's hosts.</summary>
    public async Task<MyDrive> GetMyDriveAsync(CancellationToken ct)
    {
        using var doc = await RequiredAsync(new Uri($"{M365Client.GraphResource}/v1.0/me/drive?$select=id,webUrl"), ct);
        var drive = new MyDrive(Str(doc.RootElement, "id")!, Str(doc.RootElement, "webUrl")!);
        client.TenantRootHost ??= new Uri(SharePointUrls.TenantRootFromOneDriveUrl(drive.WebUrl)).Host;
        return drive;
    }

    /// <summary>
    /// The user's OneDrive and the tenant's SharePoint root. A user without a OneDrive (<see cref="NoOneDrive"/>) gets the root from Graph's
    /// root site instead, with no OneDrive; every other error, a passing one included, is an error as before.
    /// </summary>
    public async Task<MyHome> GetMyHomeAsync(CancellationToken ct)
    {
        try
        {
            return MyHome.Of(await GetMyDriveAsync(ct));
        }
        catch (M365RequestException e) when (NoOneDrive(e))
        {
            return new MyHome(null, await RootSiteAsync(e, ct));
        }
    }

    /// <summary>
    /// Whether /me/drive's error says the user has no OneDrive: 404 (Graph's documentation: the drive doesn't exist and can't be
    /// provisioned for this user), or a 400, 403 or 409 whose text names the missing personal site or licence ("Unable to retrieve user's
    /// mysite URL", "You do not have access to create this personal site or you do not have a valid license", "Tenant does not have a SPO
    /// license"; seen in reports, not verified here). A plain 403, 401, 429, 5xx or no answer at all says nothing about the OneDrive.
    /// </summary>
    public static bool NoOneDrive(M365RequestException e) =>
        e.Status == HttpStatusCode.NotFound
        || (e.Status is HttpStatusCode.BadRequest or HttpStatusCode.Forbidden or HttpStatusCode.Conflict
            && e.Error != Core.RemoteError.ReadOnly
            && new[] { "mysite", "personal site", "SPO license" }.Any(text => e.Message.Contains(text, StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    /// The tenant's SharePoint root from the root site's address (Sites.Read.All, no OneDrive needed). When the root site can't be read
    /// either (404, 403), the user has nothing in SharePoint: the /me/drive error stays the error.
    /// </summary>
    async Task<string> RootSiteAsync(M365RequestException noOneDrive, CancellationToken ct)
    {
        string? webUrl;
        try
        {
            using var doc = await RequiredAsync(new Uri($"{M365Client.GraphResource}/v1.0/sites/root?$select=webUrl"), ct);
            webUrl = Str(doc.RootElement, "webUrl");
        }
        catch (M365RequestException e) when (e.Status is HttpStatusCode.NotFound or HttpStatusCode.Forbidden)
        {
            throw noOneDrive;
        }
        if (!Uri.TryCreate(webUrl, UriKind.Absolute, out var root) || root.Scheme != Uri.UriSchemeHttps || !root.Host.EndsWith(".sharepoint.com", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"Graph's root site has no SharePoint address: {webUrl ?? "(none)"}");
        }
        client.TenantRootHost ??= root.Host;
        return $"https://{root.Host}";
    }

    public async Task<SearchPage> SearchDocumentLibrariesAsync(string tenantRoot, long afterDocId, int startRow, int rowLimit, CancellationToken ct)
    {
        using var doc = await RequiredAsync(SearchUri(tenantRoot, afterDocId, startRow, rowLimit), ct);
        return ParseSearchPage(doc.RootElement);
    }

    /// <summary>
    /// Document libraries without other users' OneDrives (the tenant's -my host; the user's own comes from /me/drive), sorted by DocId
    /// and, after the first page, restricted to DocIds above <paramref name="afterDocId"/>. Multi-geo tenants: fanned out to every geo
    /// (that needs a ClientType).
    /// </summary>
    public static Uri SearchUri(string tenantRoot, long afterDocId, int startRow, int rowLimit)
    {
        var kql = $"contentclass:STS_List_DocumentLibrary -Path:\"{SharePointUrls.OneDriveRoot(tenantRoot)}*\"";
        if (afterDocId > 0)
        {
            kql = $"IndexDocId>{afterDocId} AND ({kql})";
        }
        return new Uri($"{tenantRoot}/_api/search/query?querytext='{Uri.EscapeDataString(kql.Replace("'", "''"))}'&sortlist='docid:ascending'&trimduplicates=false" +
            $"&rowlimit={rowLimit}&startrow={startRow}&selectproperties='{Uri.EscapeDataString(SelectProperties)}'" +
            $"&Properties='{Uri.EscapeDataString("EnableMultiGeoSearch:true")}'&ClientType='{ClientType}'");
    }

    /// <summary>The document libraries search returns below one web (`vfs365 why --check`): one page, the same rows as discovery's search.</summary>
    public async Task<IReadOnlyList<DiscoveredLibrary>> SearchWebLibrariesAsync(string tenantRoot, string webUrl, CancellationToken ct)
    {
        using var doc = await RequiredAsync(WebSearchUri(tenantRoot, webUrl), ct);
        return ParseSearchPage(doc.RootElement).Libraries;
    }

    /// <summary>Discovery's query, limited to paths below <paramref name="webUrl"/> (a Path prefix, as discovery's own query excludes OneDrives).</summary>
    public static Uri WebSearchUri(string tenantRoot, string webUrl)
    {
        var kql = $"contentclass:STS_List_DocumentLibrary Path:\"{Uri.UnescapeDataString(webUrl.TrimEnd('/'))}/*\"";
        return new Uri($"{tenantRoot}/_api/search/query?querytext='{Uri.EscapeDataString(kql.Replace("'", "''"))}'&trimduplicates=false" +
            $"&rowlimit={DiscoveryService.SearchPageSize}&selectproperties='{Uri.EscapeDataString(SelectProperties)}'" +
            $"&Properties='{Uri.EscapeDataString("EnableMultiGeoSearch:true")}'&ClientType='{ClientType}'");
    }

    /// <summary>
    /// A 403 (access to a library, not to the site) counts as neither read-only nor locked: the libraries still show, and SharePoint
    /// refuses what the user may not do.
    /// </summary>
    public async Task<SiteMetadata> GetSiteAsync(string webUrl, CancellationToken ct)
    {
        try
        {
            using var doc = await RequiredAsync(new Uri($"{webUrl}/_api/site?$select=ReadOnly,WriteLocked"), ct);
            return new(Bool(doc.RootElement, "ReadOnly"), Bool(doc.RootElement, "WriteLocked"));
        }
        catch (M365RequestException e) when (e.Status == HttpStatusCode.Forbidden && e.Error == Core.RemoteError.AccessDenied)
        {
            return new(false, false);
        }
    }

    public async Task<IReadOnlyList<PinnedLibrary>?> GetWebLibrariesAsync(string webUrl, CancellationToken ct)
    {
        try
        {
            // BaseType 1: every kind of document library, so each search hit of this web is answered here
            using var doc = await client.GetJsonAsync(new Uri($"{webUrl.TrimEnd('/')}/_api/web/lists?$select=Id,{ListSelect}&$filter=BaseType eq 1&$top=5000"), ct, notFoundAsNull: true);
            return doc is null ? null : ParseLists(doc.RootElement);
        }
        catch (M365RequestException e) when (e.Error == Core.RemoteError.AccessDenied)
        {
            return null;
        }
    }

    public static IReadOnlyList<PinnedLibrary> ParseLists(JsonElement root) =>
        root.GetProperty("value").EnumerateArray().Where(l => Str(l, "Id") is not null).Select(l => new PinnedLibrary(Str(l, "Id")!, ParseList(l))).ToList();

    public async Task<ListMetadata?> GetListAsync(string baseUrl, string listId, CancellationToken ct)
    {
        using var doc = await client.GetJsonAsync(new Uri($"{baseUrl.TrimEnd('/')}/_api/lists/GetById('{listId}')?$select={ListSelect}"), ct, notFoundAsNull: true);
        return doc is null ? null : ParseList(doc.RootElement);
    }

    public async Task<string> GetLibraryDriveIdAsync(LibraryEntry library, CancellationToken ct)
    {
        var host = new Uri(library.WebUrl).Host;
        var uri = new Uri($"{M365Client.GraphResource}/v1.0/sites/{host},{library.SiteId},{library.WebId}/lists/{library.ListId}/drive?$select=id");
        using var doc = await RequiredAsync(uri, ct);
        return Str(doc.RootElement, "id")!;
    }

    public async Task<string> GetDefaultDriveIdAsync(LibraryEntry library, CancellationToken ct)
    {
        var host = new Uri(library.WebUrl).Host;
        using var doc = await RequiredAsync(new Uri($"{M365Client.GraphResource}/v1.0/sites/{host},{library.SiteId},{library.WebId}/drive?$select=id"), ct);
        return Str(doc.RootElement, "id")!;
    }

    public async Task<PinnedLocation?> ResolveLocationAsync(string url, CancellationToken ct)
    {
        var target = new Uri(url.Trim());
        var host = target.GetLeftPart(UriPartial.Authority);
        var segments = SharePointUrls.LocationPath(target).Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        // The web: the longest leading part of the path that answers as one (a folder or view link points below it)
        // never above the site collection of a /sites/x, /teams/x, /portals/x or /personal/x URL (a wrong link mustn't land on the root site)
        var minimum = segments.Length >= 2 && segments[0].ToLowerInvariant() is "sites" or "teams" or "portals" or "personal" ? 2 : 0;
        JsonDocument? web = null;
        var webDepth = segments.Length;
        for (; webDepth >= minimum && web is null; webDepth--)
        {
            web = await ProbeAsync(new Uri($"{host}{PathOf(segments, webDepth)}/_api/web?$select=Id,Title,Url"), ct);
        }
        if (web is null)
        {
            return null;
        }
        webDepth++;
        using (web)
        {
            var webUrl = Str(web.RootElement, "Url")?.TrimEnd('/') ?? $"{host}{PathOf(segments, webDepth)}";
            var webId = Str(web.RootElement, "Id")!;
            var title = Str(web.RootElement, "Title") ?? webUrl[(webUrl.LastIndexOf('/') + 1)..];
            using var site = await RequiredAsync(new Uri($"{webUrl}/_api/site?$select=Id,ReadOnly,WriteLocked"), ct);
            var siteMetadata = new SiteMetadata(Bool(site.RootElement, "ReadOnly"), Bool(site.RootElement, "WriteLocked"));
            var siteId = Str(site.RootElement, "Id")!;
            var webSegments = new Uri(webUrl).AbsolutePath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries).Length;

            // The library: the longest part of the path below the web that is a list root
            var libraries = new List<PinnedLibrary>();
            for (var depth = segments.Length; depth > webSegments && libraries.Count == 0; depth--)
            {
                var listPath = Uri.EscapeDataString(("/" + string.Join('/', segments.Take(depth))).Replace("'", "''"));
                using var list = await ProbeAsync(new Uri($"{webUrl}/_api/web/GetList(@p)?@p='{listPath}'&$select=Id,{ListSelect}"), ct);
                if (list is not null)
                {
                    libraries.Add(new PinnedLibrary(Str(list.RootElement, "Id")!, ParseList(list.RootElement)));
                }
            }
            // A site link, or a OneDrive link whose path names no library (a sharing link's token): the web's libraries
            if (segments.Length <= webSegments || libraries.Count == 0 && SharePointUrls.PersonalSite(webUrl) is not null)
            {
                using var lists = await RequiredAsync(new Uri($"{webUrl}/_api/web/lists?$select=Id,{ListSelect}" +
                    $"&$filter=BaseTemplate eq {LibraryRules.DocumentLibrary} or BaseTemplate eq {LibraryRules.OneDriveLibrary}"), ct);
                libraries.AddRange(ParseLists(lists.RootElement));
            }
            return new PinnedLocation(webUrl, siteId, webId, title, siteMetadata, libraries, await SiteTemplateAsync(webUrl, ct));
        }
    }

    /// <summary>The site collection's template as search reports it for its libraries (GROUP#0); null when the root web can't be read.</summary>
    async Task<string?> SiteTemplateAsync(string webUrl, CancellationToken ct)
    {
        try
        {
            using var root = await ProbeAsync(new Uri($"{webUrl}/_api/site/rootweb?$select=WebTemplate,Configuration"), ct);
            return root is not null && Str(root.RootElement, "WebTemplate") is { Length: > 0 } template
                ? root.RootElement.TryGetProperty("Configuration", out var configuration) && configuration.ValueKind == JsonValueKind.Number
                    ? $"{template}#{configuration.GetInt32()}"
                    : template
                : null;
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return null; // a subsite's user may not read the root web; the pin still shows
        }
    }

    /// <summary>"/a/b" from the first <paramref name="count"/> segments, escaped for a URL; "" for none.</summary>
    static string PathOf(string[] segments, int count) =>
        count <= 0 ? "" : "/" + string.Join('/', segments.Take(count).Select(Uri.EscapeDataString));

    /// <summary>
    /// Parses a search response (odata=nometadata). Rows without IDs are dropped; RowCount still counts them for paging. The web URL is
    /// SPWebUrl when the library's path lies under it, else derived from the path (a default view outside Forms, or a library deeper
    /// than web/library, would give a wrong web). GeoLocationSource is read when search reports it; it isn't in selectproperties, since
    /// whether search accepts it there is unverified.
    /// </summary>
    public static SearchPage ParseSearchPage(JsonElement root)
    {
        var rows = root.GetProperty("PrimaryQueryResult").GetProperty("RelevantResults").GetProperty("Table").GetProperty("Rows");
        var libraries = new List<DiscoveredLibrary>();
        var docIds = new List<long?>();
        var geos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long? lastDocId = null;
        foreach (var row in rows.EnumerateArray())
        {
            var cells = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var cell in row.GetProperty("Cells").EnumerateArray())
            {
                if (Str(cell, "Key") is { } key && Str(cell, "Value") is { Length: > 0 } value)
                {
                    cells[key] = value;
                }
            }
            string? Get(string key) => cells.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;

            lastDocId = long.TryParse(Get("DocId"), out var docId) ? docId : null;
            docIds.Add(lastDocId);
            if (Get("GeoLocationSource") is { } geo)
            {
                geos.Add(geo);
            }

            var webUrl = WebUrl(Get("SPWebUrl"), Get("Path")) ?? Get("SPSiteUrl")?.TrimEnd('/');
            if (Get("ListId") is not { } listId || Get("SiteId") is not { } siteId || Get("WebId") is not { } webId || webUrl is null)
            {
                continue;
            }

            libraries.Add(new DiscoveredLibrary(
                LibraryKey.Normalize(siteId),
                LibraryKey.Normalize(webId),
                LibraryKey.Normalize(listId),
                webUrl,
                Get("SPSiteUrl")?.TrimEnd('/') ?? webUrl,
                Get("SiteTitle") ?? webUrl[(webUrl.LastIndexOf('/') + 1)..],
                Get("Title") ?? "",
                Get("SiteTemplate")));
        }
        return new SearchPage(libraries, rows.GetArrayLength(), lastDocId, docIds, [.. geos]);
    }

    static string? WebUrl(string? spWebUrl, string? path)
    {
        var web = spWebUrl?.TrimEnd('/');
        if (web is not null && (path is null || Uri.UnescapeDataString(path).StartsWith(Uri.UnescapeDataString(web) + "/", StringComparison.OrdinalIgnoreCase)))
        {
            return web;
        }
        return (SharePointUrls.WebUrlFromListPath(path) ?? web ?? path)?.TrimEnd('/');
    }

    public static ListMetadata ParseList(JsonElement list) => new(
        Str(list, "Title") ?? "",
        Bool(list, "Hidden"),
        list.TryGetProperty("BaseTemplate", out var template) && template.ValueKind == JsonValueKind.Number ? template.GetInt32() : null,
        Bool(list, "IsCatalog"),
        Bool(list, "IsSystemList"),
        Str(list, "TemplateFeatureId"),
        Bool(list, "ForceCheckout"),
        Bool(list, "ExcludeFromOfflineClient"),
        list.TryGetProperty("ItemCount", out var count) && count.ValueKind == JsonValueKind.Number ? count.GetInt64() : 0,
        Str(list, "EntityTypeName") is { } entityTypeName ? XmlConvert.DecodeName(entityTypeName) : null);

    async Task<JsonDocument> RequiredAsync(Uri uri, CancellationToken ct) => (await client.GetJsonAsync(uri, ct))!;

    /// <summary>Null when the path isn't one: a 404, or the HTML page SharePoint returns for a path below a page (a view link).</summary>
    async Task<JsonDocument?> ProbeAsync(Uri uri, CancellationToken ct)
    {
        try
        {
            return await client.GetJsonAsync(uri, ct, notFoundAsNull: true);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    static string? Str(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    static bool Bool(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
}
