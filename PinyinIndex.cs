using System.Collections.Concurrent;
using System.Threading.Channels;
using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.HanziSearch;

public sealed class PinyinIndex(ILibraryManager libraryManager, ILogger<PinyinIndex> logger) : BackgroundService
{
    internal static readonly BaseItemKind[] MediaKinds = [BaseItemKind.Movie, BaseItemKind.Series];

    private readonly ConcurrentDictionary<Guid, string?> _pending = new();
    private readonly Channel<bool> _signal = Channel.CreateBounded<bool>(1);
    private readonly Dictionary<Guid, (string Title, HashSet<string> Keys)> _titles = new();
    private (string Key, Guid Id)[] _entries = [];

    public Dictionary<Guid, int> Find(string term, CancellationToken cancellationToken)
    {
        var entries = Volatile.Read(ref _entries);
        var low = 0;
        var high = entries.Length;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (string.CompareOrdinal(entries[middle].Key, term) < 0)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        var matches = new Dictionary<Guid, int>();
        for (var index = low; index < entries.Length && entries[index].Key.StartsWith(term, StringComparison.Ordinal); index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (key, id) = entries[index];
            var rank = key == term ? 2 : 1;
            matches[id] = Math.Max(rank, matches.GetValueOrDefault(id));
        }

        return matches;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        libraryManager.ItemAdded += OnSaved;
        libraryManager.ItemUpdated += OnSaved;
        libraryManager.ItemRemoved += OnRemoved;
        try
        {
            while (true)
            {
                try
                {
                    Rebuild(stoppingToken);
                    break;
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning(exception, "Jellyfin Hanzi Search index build failed. Retrying in 30 seconds");
                    await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken).ConfigureAwait(false);
                }
            }

            while (await _signal.Reader.WaitToReadAsync(stoppingToken).ConfigureAwait(false))
            {
                _signal.Reader.TryRead(out _);
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken).ConfigureAwait(false);
                if (ApplyPending(stoppingToken))
                {
                    Publish();
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            libraryManager.ItemAdded -= OnSaved;
            libraryManager.ItemUpdated -= OnSaved;
            libraryManager.ItemRemoved -= OnRemoved;
        }
    }

    private void Rebuild(CancellationToken cancellationToken)
    {
        _titles.Clear();
        foreach (var item in libraryManager.GetItemList(new InternalItemsQuery
        {
            IncludeItemTypes = MediaKinds,
            IsVirtualItem = false,
            Recursive = true
        }))
        {
            cancellationToken.ThrowIfCancellationRequested();
            Update(item.Id, item.Name);
        }

        ApplyPending(cancellationToken);
        Publish();
        logger.LogInformation("Jellyfin Hanzi Search indexed {TitleCount} media titles ({KeyCount} keys)", _titles.Count, _entries.Length);
    }

    private void OnSaved(object? sender, ItemChangeEventArgs args)
        => Queue(args.Item, args.Item.IsVirtualItem ? null : args.Item.Name);

    private void OnRemoved(object? sender, ItemChangeEventArgs args)
        => Queue(args.Item, null);

    private void Queue(BaseItem item, string? title)
    {
        if (MediaKinds.Contains(item.GetBaseItemKind()))
        {
            _pending[item.Id] = title;
            _signal.Writer.TryWrite(true);
        }
    }

    private bool ApplyPending(CancellationToken cancellationToken)
    {
        var changed = false;
        foreach (var id in _pending.Keys)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_pending.TryRemove(id, out var title))
            {
                changed |= Update(id, title);
            }
        }

        return changed;
    }

    private bool Update(Guid id, string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return _titles.Remove(id);
        }

        if (_titles.TryGetValue(id, out var previous) && previous.Title == title)
        {
            return false;
        }

        var keys = PinyinTitle.GetKeys(title);
        if (keys.Count == 0)
        {
            return _titles.Remove(id);
        }

        _titles[id] = (title, keys);
        return true;
    }

    private void Publish()
    {
        var entries = _titles
            .SelectMany(title => title.Value.Keys.Select(key => (Key: key, Id: title.Key)))
            .OrderBy(entry => entry.Key, StringComparer.Ordinal)
            .ThenBy(entry => entry.Id)
            .ToArray();
        Volatile.Write(ref _entries, entries);
    }
}
