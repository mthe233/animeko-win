# AnimekoWin

Animeko 桌面客户端的 Windows 轻量版。保留原客户端的界面布局、周一到周天新番时间表、客户端内播放与搜索；移除登录、注册、用户中心、弹幕、社交及相关流程。零第三方 NuGet 依赖。

## 直接运行

双击 `publish/AnimekoWin.exe`，或执行 `run.bat`。

需要 .NET 11 Desktop Runtime（开发机装了 `dotnet 11.0.101` SDK 即已具备）。发布产物为 framework-dependent + ReadyToRun，约 345 KB。

从源码构建：

```bash
dotnet build -c Release
dotnet publish -c Release -r win-x64 --self-contained false -o publish
```

## 架构

按「接口层 / 领域层 / 基础设施层 / 视图层」分层，全项目只有一个组装点，功能可替换、可独立测试。

```
Core/
  Models.cs        全部 DTO 与领域模型（WeekSchedule / ScheduleEntry / PlaySource）
  Contracts.cs     6 个接口：INavigationService / IAniApi / IScheduleService /
                   IPlaybackSourceProvider / ICacheStore / IHistoryStore
Infrastructure/    全部实现，只依赖 Contracts
  AniApi.cs                Ani 服务端匿名接口
  ScheduleService.cs        airing 数据 → 按周一到周天分组的领域模型
  PlaybackSourceProvider.cs 在线源自动匹配 → MP4 直链列表
  JsonCacheStore.cs         泛型本地缓存
  HistoryStore.cs           观看历史
  ImageLoader.cs            并发闸门 + 熔断 + 内存缓存
App/AppServices.cs 组合根（Lazy 延迟装配，启动路径零 IO）
Views/             只依赖接口，不碰网络、JSON、缓存、MainWindow 类型
MainWindow         INavigationService 实现 + 页面缓存
```

解耦点：

| 想换什么 | 改哪里 |
| --- | --- |
| 时间表数据源 | 换 `IScheduleService` 实现，视图不动 |
| 在线视频源 | 换 `IPlaybackSourceProvider` 实现，详情页不动 |
| 缓存/历史存储 | 换 `ICacheStore` / `IHistoryStore`，服务层不动 |
| 导航行为 | `MainWindow` 实现 `INavigationService`，视图只认接口 |

## 保留与移除

| 项 | 状态 |
| --- | --- |
| 左侧导航 + 顶部标题栏的原客户端布局 | 保留，WPF 仿制 |
| 周一到周天新番时间表 | 保留，**左封面缩略图 + 右中文名**，7 列虚拟化 |
| 搜索 | 保留，220ms 防抖 + 请求取消 + 结果耗时显示 |
| 条目详情、选集、封面 | 保留 |
| 客户端内播放 | 保留，**点集数直接播放**，播放/暂停/拖动/续播 |
| 观看历史 | 保留，本地 JSON 文件，启动时读入，原子替换写入 |
| 登录 / 注册 / 用户中心 | 移除 |
| 弹幕 / 社交 / 评论 / 收藏同步 | 移除 |
| 界面动效（Storyboard / Animation / Transition） | 移除，全项目扫描为 0 |

## 时间表接口（与原项目一致）

原项目走的是 `ScheduleAniApi.getLatestAiringSchedule(today, timeZone)` → `AnimeScheduleService.getLatestAiringSchedule()` → `GetAnimeScheduleFlowUseCase`，即：

```
GET /v1/schedule/airing?today=YYYY-MM-DD&timeZone=Asia/Shanghai
```

返回按日期分组的**当前正在播出**的剧集，且每条自带 `subject.nameCn`（中文名）和 `subject.imageLarge`（封面）。本版按 `date` 映射到周一~周天 7 列，中文名优先、时间用北京时间。

之前误用的 `/v1/schedule/season/{seasonId}` 是「整季度新番表」，只有日文 `name` + 别名、没有封面，还混着长篇续播，看起来才会像前几个季度的老动画。现已弃用。

## 播放：点集数直接播

详情页加载后自动用条目中文名/日文名匹配在线源，拿到每集 MP4 直链，点任意集数直接进播放页，不需要手填任何东西。

在线源来自原项目订阅 `sub.creamycake.org/v1/css1.json`（经 `api.animeko.org/v1/subs/proxy?url=...` 可取得），其中 girigiri 源是苹果 CMS JSON API：

```
GET https://m3u8.girigirilove.com/api.php/Vod/get_list?offset=0&limit=24&vod_name={keyword}
GET https://m3u8.girigirilove.com/api.php/Vod/get_detail?vod_id={id}
```

`vod_play_url` 按 `$$$` 分线路（优先 `chs` 简体）、`#` 分集、`$` 分名称与直链，解析出的就是 `.mp4`，`MediaElement` 可直接播且支持 Range 拖动。结果按条目缓存，二次打开无需重新解析。

关键词会逐级截出「主名 / `//` 后副标题 / 去季数后缀 / 标点前首段 / 短前缀」，并用包含关系 + 字符集 Jaccard 打分挡住误匹配。手动直链（`{ep}` 模板）与本地文件仅作为在线源无结果时的回退。

## 其他接口

| 接口 | 用途 |
| --- | --- |
| `/v1/schedule/airing` | 新番时间表（实测 103 条，12-23 ~ 01-06） |
| `/v2/subjects/search?q=&limit=40` | 搜索 |
| `/v2/subjects/{id}` | 条目详情、剧集列表 |

全部匿名，无需任何登录凭据。封面 CDN `static.myani.org` 在 .NET HttpClient 下可达（45–50 KB，244ms–1s）。

## Windows 流畅度处理

1. **启动**：组合根 `Lazy` 延迟装配，`OnStartup` 不做网络和文件 IO 阻塞；首页先渲染本地缓存，再后台刷新。
2. **页面缓存**：`Dictionary<string, UserControl>` 缓存 5 个页面，切换不重复构造控件。
3. **图片限流**：`ImageLoader` 并发闸门 6 + 3 秒硬超时 + 失败 host 熔断 + 内存缓存 + `DecodePixelWidth(48)` + `Freeze()`，时间表上百张缩略图不会打满连接池。
4. **虚拟化**：新番表、搜索结果、历史列表均启用 `IsVirtualizing` + `Recycling`。
5. **请求取消**：搜索 debounce、`CancellationTokenSource`，输入/切换即取消在途请求与图片加载。
6. **跳转去抖**：`Slider` 拖动时只更新文字预览，160ms 后才真正 Seek。
7. **历史写入节流**：进度 5 秒上报一次，暂停/离开/结束时强制落盘。
8. **渲染**：`TextFormattingMode="Display"`、`BitmapScalingMode="LowQuality"`、无动画按钮模板。
9. **编译**：`PublishReadyToRun`、`TieredPGO`、并发 GC、`SatelliteResourceLanguages=zh-Hans`。

## 本地数据位置

`%LOCALAPPDATA%\AnimekoWin\`

- `cache\airing.json` — 新番表缓存
- `cache\subject_{id}.json` — 条目详情缓存
- `cache\play_{id}.json` — 在线源解析结果
- `cache\source_{id}.json` — 手动播放源模板
- `history.json` — 观看历史

## 实测结果

- `dotnet build -c Release`：0 警告 0 错误；发布目录 345 KB，窗口标题 `Animeko`、`Responding=True`。
- 时间表服务：2590ms 返回 `近期播出 · 12-23 ~ 01-06`，103 条，7 列 `[8,8,20,8,10,19,30]`，每条含中文名、封面、播出时间、集数；启动后 `airing.json` 落盘 21 KB。
- 在线源解析：「葬送的芙莉莲」→ 39 集（2035ms）；截图里的「BanG Dream! MyGO!!!!! // Ave Mujica」→ 匹配 `BanG Dream! Ave Mujica` 13 集（2161ms），首集 `.../01.mp4`。
- MP4 直链实测 `206 Partial Content` + `video/mp4`，支持拖动。
- 时间表前 12 条在线源命中 5 条；未命中的经诊断是站点确实没收录（如「欢迎光临游之家」「转生哥布林」搜索返回 0）。
- 历史持久化跨进程验证：进程 A 写入 → 新进程读到 1 条（进度 8%）→ 清空归零。
- 动效关键字扫描 0 处；登录/弹幕代码 0 处（仅状态栏文案）。

## 已知限制

- 在线源覆盖率受站点收录限制；找不到时详情页会提示，可用手动直链或本地文件回退。`IPlaybackSourceProvider` 已解耦，接更多数据源只需新增实现并在组合根替换。
- `MediaElement` 依赖系统解码器；当前在线源是 MP4(H.264)，最稳。
- framework-dependent 发布，目标机器需装 .NET 11 Desktop Runtime。
- 只针对 Windows 优化，未做其他平台兼容。
