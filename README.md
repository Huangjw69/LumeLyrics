# Lume Lyrics（流光歌词）

MusicBee 的桌面歌词插件：置顶圆角卡片、逐字染色、下一句 / 翻译、七套主题。
单文件 DLL，无外部依赖。从零编写，仅沿用 MusicBee 官方插件 SDK 的接口声明（`src/MusicBeeInterface.cs`）。

## 功能

- 当前句逐字渐变染色；下一句或翻译为 0.62 倍字号；底部 2px 歌曲进度条。
- 换行 170ms 上浮淡入；歌名行（律动柱、艺人 · 歌名）可选，默认关。
- 宽度按歌固定：取全曲最宽一句加 56px，夹在 280 到 800；同一首歌内不随句子长短跳动。
- 支持 Windows 显示缩放（125% 到 200%）：卡片、字号、间距、圆角、进度条均按屏幕 DPI 等比放大，4K 开缩放不叠字。
- 七套主题：DeepSeek 蓝（默认）、Kimi 墨、三色绘恋、MyGO × Ave Mujica、影之刃零、丝之歌、悲恸之海。后五套带主题图底板，以圆角卡片为遮罩半透明铺开，再压一层底色保证字清楚。
- 左键拖动歌词，靠近屏幕工作区四边（12 个逻辑像素以内）自动吸附，不遮挡任务栏。继续拖动鼠标越过两屏交界，歌词会移到另一块屏幕并按其缩放比例重新绘制。松开后自动记住位置。
- 右键菜单：主题、字号 ±2、逐字染色、显示下一句 / 翻译、显示进度条、显示歌曲信息、背景透明度（20% 到 100%）、设置…、锁定位置（鼠标穿透）、隐藏歌词。
- 锁定位置即鼠标穿透（`WS_EX_TRANSPARENT`）：歌词照常显示，左键、右键、滚轮都穿到下面的窗口。锁定期间托盘出现橙色圆点，左键单击即解锁（右键菜单还有“解锁位置”）；也可用 MusicBee 菜单 View → `Lume Lyrics 解锁`。`Lume Lyrics 锁定` 同样可用。
- 隐藏歌词后托盘出现蓝色圆点，单击恢复。
- 设置窗口：主题、字号（14 到 48）、整体不透明度（30 到 100）、背景不透明度（0 到 100）、逐字染色、各显示项、停止 / 暂停时隐藏。
- 设置窗口跟随所在屏幕缩放，工作区高度不足时可滚动。逐屏缩放需要 Windows 10 1607 或更新版本，旧系统沿用 MusicBee 的缩放模式。
- 设置存 MusicBee 数据目录下的 `lumeLyrics.conf`（与 `MusicBee3Settings.ini` 同目录），key=value 纯文本；日志写 `%TEMP%\LumeLyrics.log`，只在异常时写。

## 安装

1. 完全退出 MusicBee。
2. 把 `mb_LumeLyrics.dll` 复制到 MusicBee 的 Plugins 目录。安装版默认是 `C:\Program Files (x86)\MusicBee\Plugins`，便携版是 MusicBee 文件夹下的 `Plugins`。
3. 启动 MusicBee，播放一首带同步歌词（LRC）的歌，歌词条出现在桌面下方。

也可以下载 Release 里的 `LumeLyrics-v1.3.0.zip`，解压后按包内 `使用说明.txt` 安装。

## 主题

| 编号 | 名称 | 已唱渐变 | 卡片底板 |
|---|---|---|---|
| 0 | DeepSeek 蓝 | `#4D6BFE` → `#3AC5FF` | 深海军蓝渐变 |
| 1 | Kimi 墨 | `#F5F5F5` → `#FFFFFF` | 黑底白字 |
| 2 | 三色绘恋 | `#FF6B81` → `#FFC24B` → `#55B8F2` | 暖深底 + 教室图 `assets/bg_sansai.jpg` |
| 3 | MyGO × Ave Mujica | `#76D2F0` → `#987EE8` → `#D84A66` | 左蓝右红 + 拼图 `assets/bg_mygo_mujica.jpg` |
| 4 | 影之刃零 | `#D64A38` → `#E4AC60` → `#F2E8D6` | 墨绿暗底 + 斗笠刀客 `assets/bg_pbz.jpg` |
| 5 | 丝之歌 | `#DB3842` → `#FF9E55` → `#F7EEDC` | 深绛底 + 黄蜂女 `assets/bg_silksong.jpg` |
| 6 | 悲恸之海 | `#40C7D6` → `#E2F6F4` → `#E8465C` | 深海青底 + Sea of Sorrow 水花横幅 `assets/bg_seaofsorrow.jpg` |

## 自行编译

系统自带的 .NET Framework 4 编译器即可（C# 5 语法，不需要 Visual Studio 或 Roslyn）：

```powershell
.\build.ps1
```

脚本用 `%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe` 把 `src\*.cs` 编成 `build\mb_LumeLyrics.dll`（x86），五张主题图以 `/resource:` 嵌入，资源名即文件名。

## 目录

```
src/
  Plugin.cs             插件入口、设置存取、菜单
  OverlayForm.cs        分层悬浮窗、布局、渲染、动画、右键菜单、托盘
  LyricsDoc.cs          LRC 解析（多时间戳、同名时间戳作翻译、offset）
  Theme.cs              七套主题与嵌入背景
  Settings.cs           key=value 配置读写
  SettingsForm.cs       设置对话框
  Native.cs             UpdateLayeredWindow 等 P/Invoke
  Display.cs            窗口 DPI、工作区边界与拖动吸附
  MusicBeeInterface.cs  MusicBee 官方插件 SDK 接口声明（原样）
assets/                 五张主题背景图
build.ps1               编译脚本
dist/LumeLyrics-v1.2.0.zip  发布包（DLL、使用说明、LICENSE）
```

## 已知限制

- 逐字进度按行时间戳线性推进（到下一行时间戳为满，长间奏封顶 12 秒），不是字级时间轴。
- LRC 里“原文/译文”用斜杠连在同一行的，原样显示，不拆成两行。
- 没有歌词搜索或下载，沿用 MusicBee 的歌词来源。

## 许可与来源

- 本项目源码：MIT，见 [LICENSE](LICENSE)。
- `src/MusicBeeInterface.cs`：MusicBee 插件 SDK 的接口声明，版权归 MusicBee 作者所有，原样附带以便编译。
- 主题背景图：《三色绘恋》一张取自其 Steam 商店页库图（© HL-Galgame）；MyGO × Ave Mujica 一张取自《BanG Dream! It's MyGO!!!!!》动画主视觉与《BanG Dream! Ave Mujica》角色主视觉（© BanG Dream! Project）；《影之刃零》一张取自其主视觉（© S-GAME）；《丝之歌》一张取自 Hollow Knight: Silksong 的 Steam 库 hero 图（© Team Cherry）；悲恸之海一张取自 Hollow Knight: Silksong - Sea of Sorrow 的 Steam 公告横幅（© Team Cherry）。仅作粉丝向、非商业的主题装饰，版权归权利人；如权利人要求会移除。
- 不带背景图编译：删掉 `assets/` 下五张图，并把 `build.ps1` 里 `/resource:` 的五行去掉后重新编译，主题会退回纯渐变底色。
