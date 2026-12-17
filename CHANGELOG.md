# 更新记录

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
