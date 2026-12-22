# Lume Lyrics · 流光歌词 v1.3.6

MusicBee 桌面歌词插件，Windows x86。**重大更新：从这一版起，用户可以自己制作、安装和分享皮肤。** 一套皮肤就是一个 `.lumeskin` 文件，不需要改源码、重新编译或替换插件。

## 下载安装

- [基础包](https://github.com/Huangjw69/LumeLyrics/raw/refs/tags/v1.3.6/dist/LumeLyrics-v1.3.6-basic.zip)：DeepSeek 蓝、Kimi 黑，两套经典无图底板。适合自行选图。
- [完整包](https://github.com/Huangjw69/LumeLyrics/raw/refs/tags/v1.3.6/dist/LumeLyrics-v1.3.6.zip)：相同程序，另附五套图片皮肤，共七套。

1. 完全退出 MusicBee。升级前备份 `Plugins` 中的旧 DLL 和皮肤目录，以及 MusicBee 数据目录中的 `lumeLyrics.conf`。
2. 将解压后的 `mb_LumeLyrics.dll` 和 `LumeLyrics` 文件夹放入 MusicBee 的 `Plugins` 目录。安装版通常位于 `C:\Program Files (x86)\MusicBee\Plugins`，便携版在程序目录下。不要覆盖自己改过的同名文件。只复制 DLL 也能使用无图配色。
3. 启动 MusicBee，在插件列表启用 Lume Lyrics，播放有同步歌词的曲目。右键桌面歌词，选择 **皮肤** 或 **设置**。

```text
Plugins\
    mb_LumeLyrics.dll
    LumeLyrics\
        Skins\
            01-deepseek.lumeskin
            02-kimi.lumeskin
            …
```

正式版沿用 1.3.x 编号。若从 1.5 测试版切换，请退出播放器后手动替换 DLL，不要仅按版本号判断新旧。已有的独立皮肤和设置可以继续使用。回退时退出播放器，再换回备份。

## 自制与分享皮肤

1. 右键歌词，选 **设置 → 选择图片**。选一张本地 JPG 或 PNG。点击定中心，拖动方框移动取景区，滚轮或滑块调整缩放。方向键微调，按住 Shift 加大步长。
2. 切换 **短句、标准、长句、大字** 检查效果。歌词框变长、变高时，尽量从焦点向四周展开；触及边缘后平移或等比放大，不拉伸。取景时可以适当放大，给长句预留画面。
3. 确认取景。可自动取色，也可手动配色。**图片浓度** 调整图案强弱，**背景不透明度** 调整整个底板，**整体不透明度** 连文字一起调整。
4. 输入另存名称，点设置窗口的 **确定**。重名自动编号；修改图片皮肤的取景、配色或浓度会另存副本。调节字号等全局设置不会复制皮肤。
5. 点 **打开目录**，将对应的 `.lumeskin` 文件发给对方即可。接收方使用 v1.3.6，把文件复制进 `Plugins\LumeLyrics\Skins` 后点 **刷新**，无需解压。移出文件即可移除。旧版 V1 皮肤可继续导入。

**分享前先检查整张图。** 图片皮肤保存完整画面，包括取景框外的内容。新建皮肤会去除原始路径和照片元数据，长边最多保留 2048 像素。不需要另发原图、配置文件或整个插件目录。请先裁去不宜公开的内容。

输入图片上限：16 MiB、2000 万像素、单边 8192 像素。仅支持本机普通文件，不支持网络盘、符号链接或目录联接。目录不可写时无法另存，请检查权限。

## 皮肤清单

| 名称 | 文件 | 类型 |
| --- | --- | --- |
| DeepSeek 蓝 | `01-deepseek.lumeskin` | 无图 |
| Kimi 黑 | `02-kimi.lumeskin` | 无图 |
| MyGO × Ave Mujica | `08-mygo-ave-mujica.lumeskin` | v1.3.5 经典拼图，蓝紫红渐变 |
| 三色绘恋 · 教室全景 | `HD-03-sansai.lumeskin` | 教室全景 |
| 悲恸之海 · 浪涌 | `HD-04-sea.lumeskin` | 浪涌横幅 |
| 影之刃零 · 斗笠 | `HD-05-phantom.lumeskin` | 横版主视觉 |
| Mygo/AveMujica | `Mygo_AveMujica.lumeskin` | 自制取景与自动取色，独立于经典拼图 |

## 歌词与操作

- 当前句渐变染色；同一时间戳的首条不同文本作译文，否则副行显示下一句。前奏显示曲目信息，空时间戳标出的间奏显示 ♪。逐字进度按行时间估算，不提供字级时间轴，不在线搜索歌词。
- 右键可按 100 毫秒校时。歌词晚了选“提前”，早了选“延后”。范围 ±10 秒，对所有歌曲生效，不改原歌词文件。
- 12 至 48 pt，按歌定宽。左键拖动，边缘自动吸附。锁定后鼠标穿透，点橙色托盘图标解锁；隐藏后点蓝色图标恢复。也可从 MusicBee 的“查看”菜单操作。
- 修复高 DPI 下背景重复放大、模糊及裁切问题。窗口支持逐屏缩放，矮屏下设置可滚动。

## 素材与许可

采用独立皮肤文件，是为了让作者和用户不必为更换外观而重新分发程序，也让插件维护者可以只分发无图基础包，降低因内嵌、集中分发第三方图片产生的版权风险。**皮肤独立并不授予图片使用权。** 请仅分享自己原创、已获授权或依法可以分发的素材。完整包中的图片也适用各自的权利条款，不能仅凭本项目的 MIT 许可再次分发。

- [三色绘恋](https://store.steampowered.com/app/668630/)：HL-Galgame 等原权利人。[悲恸之海](https://store.steampowered.com/news/app/1030300/)：Team Cherry。[影之刃零](https://www.playstation.com/en-us/games/phantom-blade-zero/)：S-GAME 等原权利人。
- 两套双乐队皮肤使用 MyGO!!!!! 与 Ave Mujica 相关视觉素材，权利归 BanG Dream! Project 等原权利人。自制取景和配色不改变原图权属。
- 本项目原创代码采用 [MIT](LICENSE) 许可。`src/MusicBeeInterface.cs` 是 MusicBee SDK 接口声明，权利归原作者。本项目与上述厂商无隶属关系。

## 构建

使用 Windows PowerShell 5.1 和 .NET Framework 4.5 以上版本的 C# 编译器。脚本只读取项目目录下的指定文件，不会自动收集用户的皮肤目录。

```powershell
.\build.ps1             # 生成 build\mb_LumeLyrics.dll
.\build.ps1 -Test       # 执行 x86 离屏回归测试
.\build.ps1 -Package    # 测试后生成无图基础包
.\build.ps1 -Full       # 测试后生成基础包和完整包，需七份指定皮肤
```

详见 [更新记录](CHANGELOG.md)。
