using System.Runtime.CompilerServices;
using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Configuration;

namespace Jellyfin.Plugin.HanziSearch;

public sealed class PinyinSearchProvider(
    PinyinIndex index,
    ILibraryManager libraryManager,
    IUserManager userManager,
    ISearchManager searchManager) : IExternalSearchProvider
{


    public string Name => "Jellyfin Hanzi Search";
    public MetadataPluginType Type => MetadataPluginType.SearchProvider;
    public int Priority => 20;

    public bool CanSearch(SearchProviderQuery query)
        => PinyinTitle.ReadQuery(query.SearchTerm).Length >= 2
            && PinyinIndex.MediaKinds.Any(kind => Allows(query, kind));

    private static bool Allows(SearchProviderQuery query, BaseItemKind kind)
        => query.IncludeItemTypes.Length > 0
            ? query.IncludeItemTypes.Contains(kind)
            : !query.ExcludeItemTypes.Contains(kind);

    public async IAsyncEnumerable<SearchResult> SearchAsync(
        SearchProviderQuery query,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        foreach (var result in await FindAsync(query, cancellationToken).ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return result;
        }
    }

    Task<IReadOnlyList<SearchResult>> ISearchProvider.SearchAsync(
        SearchProviderQuery query, CancellationToken cancellationToken)
        => FindAsync(query, cancellationToken);

    private async Task<IReadOnlyList<SearchResult>> FindAsync(
        SearchProviderQuery query, CancellationToken cancellationToken)
    {
        if (!CanSearch(query))
        {
            return [];
        }

        var matches = index.Find(PinyinTitle.ReadQuery(query.SearchTerm), cancellationToken);
        if (matches.Count == 0)
        {
            return [];
        }

        var user = query.UserId is { } userId ? userManager.GetUserById(userId) : null;
        var filter = new InternalItemsQuery(user)
        {
            ItemIds = matches.Keys.ToArray(),
            AncestorIds = query.ParentId is { } parentId ? [parentId] : [],
            IncludeItemTypes = PinyinIndex.MediaKinds.Where(kind => Allows(query, kind)).ToArray(),
            MediaTypes = query.MediaTypes,
            IsVirtualItem = false,
            Recursive = true
        };
        if (user is not null)
        {
            libraryManager.ConfigureUserAccess(filter, user);
        }

        var allowed = libraryManager.GetItemIds(filter).ToHashSet();

        if (allowed.Count == 0)
        {
            return [];
        }

        // Jellyfin 12.4 uses built-in providers as a fallback, so retain their
        // matches when this provider supplements an ordinary title search.
        var results = new List<SearchResult>();
        var seen = new HashSet<Guid>();
        foreach (var provider in searchManager.GetProviders().OfType<IInternalSearchProvider>())
        {
            if (provider.CanSearch(query))
            {
                foreach (var result in await provider.SearchAsync(query, cancellationToken).ConfigureAwait(false))
                {
                    if (seen.Add(result.ItemId))
                    {
                        results.Add(result);
                    }
                }
            }
        }

        results.AddRange(matches
            .Where(match => allowed.Contains(match.Key))
            .OrderByDescending(match => match.Value)
            .ThenBy(match => match.Key)
            .Where(match => seen.Add(match.Key))
            .Select(match => new SearchResult(match.Key, match.Value == 2 ? 90f : 70f)));

        return results.OrderByDescending(result => result.Score).ToArray();
    }
}
