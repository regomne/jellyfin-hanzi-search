using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.HanziSearch;

public sealed class Plugin(IApplicationPaths paths, IXmlSerializer serializer)
    : BasePlugin<PluginConfiguration>(paths, serializer)
{
    public override Guid Id => new("377c9788-dace-455b-8b53-45be0205895c");
    public override string Name => "Jellyfin Hanzi Search";
    public override string Description => "Find movie and series titles by full pinyin or pinyin initials.";
}

public sealed class PluginConfiguration : BasePluginConfiguration;
