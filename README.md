# AnimekoWin

Animeko 桌面客户端的 Windows 轻量版。保留原客户端的界面布局、周一到周天新番时间表、客户端内播放与搜索；移除登录、注册、用户中心、弹幕、社交及相关流程。零第三方 NuGet 依赖。

## 直接运行

双击 `publish/AnimekoWin.exe`，或执行 `run.bat`。

需要 .NET 11 Desktop Runtime（开发机装了 `dotnet 11.0.101` SDK 即已具备）。发布产物为 framework-dependent + ReadyToRun，共约 273 KB。

从源码构建：

```bash
dotnet build -c Release
dotnet publish -c Release -r win-x64 --self-contained false -o publish
```

## 保留与移除

| 项 | 状态 |
| --- | --- |
| 左侧导航 + 顶部标题栏的原客户端布局 | 保留，WPF 仿制 |
| 周一到周天新番时间表 | 保留，按北京时间 `begin` 分组，7 列虚拟化列表 |
| 搜索 | 保留，220ms 防抖 + 请求取消 + 结果耗时显示 |
| 条目详情、选集、封面 | 保留 |
| 客户端内播放 | 保留，MediaElement 手动模式，播放/暂停/拖动/续播 |
| 观看历史 | 保留，本地 JSON 文件，启动时读入，原子替换写入 |
| 登录 / 注册 / 用户中心 | 移除 |
| 弹幕 / 社交 / 评论 / 收藏同步 | 移除 |
| 界面动效（Storyboard / Animation / Transition） | 移除，全项目扫描为 0 |

## 播放源

详情页「播放源」填写视频直链或点「本地文件…」选择文件，然后点剧集或「播放选中集」。

- 支持 `{ep}` 占位符代表集数，例如 `https://example.com/anime/{ep}.mp4`，填一次后点任意剧集直接播放。
- 播放源模板按条目缓存在本地，下次打开详情自动回填。
- 历史页「续播」会从上次位置继续。

原项目的 BT 数据源订阅（`sub.creamycake.org`）与封面 CDN（`static.myani.org`）在当前网络不可达，因此不放内置数据源；封面失败走 3 秒熔断并显示占位，不会拖慢界面。

## 数据来源

使用 Ani 服务端匿名接口，无需任何登录凭据：

| 接口 | 用途 |
| --- | --- |
| `/v1/schedule/seasons/latest` | 取最新季度 ID |
| `/v1/schedule/season/{seasonId}` | 新番时间表（实测 2027q1 返回 63 部） |
| `/v2/subjects/search?q=&limit=40` | 搜索 |
| `/v2/subjects/{id}` | 条目详情、剧集列表 |
| `/v1/trends` | 预留 |

## Windows 流畅度处理

1. **启动**：`OnStartup` 不做网络和文件 IO 阻塞；主窗口只构造控件；首页先渲染本地缓存，再后台刷新。
2. **页面缓存**：`MainWindow` 用 `Dictionary<string, UserControl>` 缓存 5 个页面，切换不重复构造控件。
3. **图片熔断**：`ImageLoader` 3 秒硬超时、失败 host 熔断、内存缓存、`DecodePixelWidth`、`Freeze()`，避免不可达 CDN 造成几十秒挂起。
4. **虚拟化**：新番表、搜索结果、历史列表均启用 `IsVirtualizing` + `Recycling`。
5. **请求取消**：搜索 debounce 与 `CancellationTokenSource`，输入变化即取消在途请求。
6. **跳转去抖**：`Slider` 拖动时只更新文字预览，160ms 后才真正 Seek，避免连续解码卡顿。
7. **历史写入节流**：播放进度 5 秒上报一次，暂停/离开页面/播放结束时强制落盘。
8. **渲染**：`TextFormattingMode="Display"`、`BitmapScalingMode="LowQuality"`、无动画按钮模板。
9. **编译**：`PublishReadyToRun`、`TieredPGO`、并发 GC、`SatelliteResourceLanguages=zh-Hans`。

## 本地数据位置

`%LOCALAPPDATA%\AnimekoWin\`

- `cache\season.json` — 新番表缓存
- `cache\subject_{id}.json` — 条目详情缓存
- `cache\source_{id}.json` — 播放源模板
- `history.json` — 观看历史

## 实测结果

- `dotnet build -c Release`：0 警告 0 错误。
- 匿名接口：`seasons/latest` 200 / 2.29s，`search` 200 / 2.43s，`subjects/400602` 200 / 1.52s，`trends` 200 / 1.74s。
- 启动后 `season.json` 落盘 23960 字节，含 `2027 WINTER (2027q1)` 共 63 部。
- 历史持久化跨进程验证：进程 A 写入 → 进程 B（全新进程）读到 1 条，进度 8%，清空后归零。
- 动效关键字扫描：0 处；登录/弹幕代码：0 处（仅状态栏文案含「无登录 · 无弹幕」）。
- 发布目录 273 KB，运行时窗口标题 `Animeko`，`Responding=True`。

## 已知限制

- `MediaElement` 依赖系统自带解码器；MKV / HEVC 等格式在缺少解码器的机器上可能无法播放，改用 MP4(H.264) 直链或本地文件最稳。
- framework-dependent 发布，目标机器需装 .NET 11 Desktop Runtime。
- 只针对 Windows 优化，未做其他平台兼容。
