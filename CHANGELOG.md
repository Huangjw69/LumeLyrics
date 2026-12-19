# 更新记录

## v1.3.5（2026-12-19）

合入 PR #1（lemonchan1）：设置面板与桌面歌词适配多屏 DPI，支持屏幕边缘自动吸附。

- 设置面板按所在屏幕 DPI 重排（AutoScaleMode.None，按 DPI 手工布局，字号与控件等比缩放，矮屏可滚动）；新增 `src/Display.cs`。
- 歌词卡片改为每屏 DPI：DpiScope（SetThreadDpiAwarenessContext，PMv2）创建窗口，GetDpiForWindow、WM_DPICHANGED 重新布局，画布 SetResolution(_dpi)，宽度上限不超过屏幕宽。
- 拖动改为鼠标捕获；靠近工作区四边 12 逻辑像素自动吸附；跨屏按新屏工作区计算。
- 修正：设置窗口放回 MusicBee 的 UI 线程 ShowDialog(owner)，不再单开 STA 线程（原实现关闭窗口时 WmImeKillFocus → ImmSetOpenStatus 在第三方输入法 PalmInputTSF.dll 上 AccessViolation 崩进程，本机 2 次复现，改回后不复现）。
- 修正：设置窗口改回 ShowInTaskbar=false，不再 TopMost。
- 修正：合并后设置窗口的“主题”下拉框不显示（WinForms 把先建句柄的 ComboBox 留在 parking window）；在 OnLoad 重建一次句柄后正常。

## v1.3.0（2026-12-19）

- 修复高 DPI（4K 开显示缩放）下主副行文字重叠：行高改用 `GetHeight(_g.DpiY)`，与字形 em 同一把尺；内边距、间隙、标题行、进度条、圆角、描边、顶带、动画位移等固定像素全部按 `_k = DpiY / 96` 等比缩放。
- 宽度上下限（280–800）与内容宽同步缩放；96 dpi 下行为与之前一致。

## v1.2.0（2026-12-18）

- 新增主题：悲恸之海（《丝之歌》Sea of Sorrow）：深海青底，潮青 → 浪白 → 绯红；底板取自 Sea of Sorrow 的 Steam 公告横幅（黄蜂女面具特写与水花）。
- 右键菜单与设置窗口的主题列表扩为七项。

## v1.1.1（2026-12-18）

- 修复：重启 MusicBee 后首次按歌定宽时，歌词条会被按中心向左挪；现在第一次定宽沿用已保存的位置，之后换曲或改字号才按中心伸缩。

## v1.1.0（2026-12-18）

- 新增两套主题：影之刃零（墨绿暗底，血红 → 赭金 → 霜白，斗笠刀客底板）、丝之歌（深绛底，绯红 → 焰橙 → 骨白，黄蜂女底板）。
- 右键菜单与设置窗口的主题列表扩为六项。

## v1.0.0（2026-12-18）

首个公开版。

- 从零编写的 MusicBee 桌面歌词插件：单文件 `mb_LumeLyrics.dll`，无外部依赖。
- 分层悬浮窗（UpdateLayeredWindow）加 GDI+ 自绘圆角卡片，逐字渐变染色，下一句 / 翻译，2px 歌曲进度条。
- 换行 170ms 上浮淡入；宽度按歌固定，不随句子长短跳动；超长句自动缩字号。
- 四套主题：DeepSeek 蓝、Kimi 墨、三色绘恋、MyGO × Ave Mujica；后两套带主题图底板。
- 左键拖动与位置记忆，屏幕工作区钳位（不压任务栏、不出屏）；右键菜单；设置窗口。
- 锁定位置为鼠标穿透；锁定期间托盘橙色圆点可解锁，另有 MusicBee 菜单 `Lume Lyrics 锁定 / 解锁`。
- 隐藏歌词后托盘蓝色圆点恢复。
- 设置文件 `lumeLyrics.conf`，日志 `%TEMP%\LumeLyrics.log`。
