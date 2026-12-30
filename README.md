# Jellyfin Hanzi Search

在 Jellyfin 原有搜索框中，用中文片名的全拼或拼音首字母搜索任意媒体库里的**电影和剧集**。例如输入 `ailisiyucangliu` 或 `alsycl` 可以找到《爱丽丝与藏六》。季、单集和其他媒体类型继续由 Jellyfin 原生搜索处理。

- 支持无声调全拼和首字母、两个字符起的前缀匹配，以及大小写、全半角和分隔符归一化。
- 优先采用词库给出的词组读音，同时支持单个多音字的替代读音。每个标题最多生成 64 种读音。
- 启动时后台构建内存索引。新增、改名和删除通过 Jellyfin 媒体库事件分批更新。插件只读现有标题，不修改媒体元数据。

## 兼容性与安装

此版本针对 Jellyfin Server **12.4.0**，使用同进程的 .NET 10 托管程序集。

1. 下载并解压 [`jellyfin-hanzi-search-1.4.0.zip`](https://github.com/regomne/jellyfin-hanzi-search/releases/download/v1.4.0/jellyfin-hanzi-search-1.4.0.zip)，把里面的文件放到 Jellyfin 数据目录的 `plugins/HanziSearch_1.4.0.0/`。官方容器中的完整路径是 `/config/plugins/HanziSearch_1.4.0.0/`。
2. 如果已经安装旧版 **Anime Pinyin**，把旧版本目录移出 `plugins/`。新版沿用同一个插件 ID。
3. 重启 Jellyfin，在插件页确认 **Jellyfin Hanzi Search** 已启用。

## 给 AI 助手的安装指引

如果用户让你安装 Jellyfin Hanzi Search，可以按以下步骤操作。

1. 确认目标 Jellyfin 实例的版本、部署方式和实际数据目录。此发行版使用 Jellyfin Server **12.4.0** 构建和验证。Docker 部署可通过容器挂载配置查找 `/config` 对应的宿主机目录，其他部署以服务的实际数据目录为准。
2. 从 [GitHub Releases](https://github.com/regomne/jellyfin-hanzi-search/releases) 下载与目标版本兼容的插件 ZIP，并用同一发行版的 `SHA256SUMS.txt` 校验。选择名为 `jellyfin-hanzi-search-<版本>.zip` 的安装包。Jellyfin 会使用自身的 .NET 运行时加载插件。
3. 先解压到临时目录，确认包含 `Jellyfin.Plugin.HanziSearch.dll`、`ToolGood.Words.Pinyin.dll` 和依赖许可证。将它们复制到 Jellyfin 数据目录下的 `plugins/HanziSearch_1.4.0.0/`，确保 Jellyfin 服务账号可以读取这些文件。
4. 如已安装 **Anime Pinyin** 或另一版 **Jellyfin Hanzi Search**，先把对应目录移到 `plugins/` 之外的备份位置。两者共用插件 ID `377c9788-dace-455b-8b53-45be0205895c`。使用目标实例现有的 Docker Compose 或系统服务方式重启 Jellyfin。
5. 确认服务恢复、插件加载成功，日志里出现 `Jellyfin Hanzi Search indexed`。选一部已有中文片名的电影或剧集，在原搜索框分别试全拼和首字母。遇到加载故障，可以移出新版本目录、恢复先前备份并重启。

可以把这句话交给你的 AI 助手：

> 按 https://github.com/regomne/jellyfin-hanzi-search#给-ai-助手的安装指引 安装插件。先确认我的 Jellyfin 版本和数据目录，安装后验证原搜索框能用全拼和首字母找到电影或剧集。

## 构建

使用 .NET 10 SDK 运行 `dotnet build -c Release`。要打包安装 ZIP，用 PowerShell 执行 `./package.ps1`，输出在 `dist/`。

拼音转换依赖 ToolGood.Words.Pinyin 3.1.0.4。安装包附带该依赖的 MIT 许可证。
