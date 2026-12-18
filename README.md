# CardImageModMaker

在 Windows 上为《杀戮尖塔 2》更换卡图，给单张卡设置先古样式，并导出可分享的独立 Mod。v1.1.0 已用游戏 v0.115.0 测试。

[下载最新版本](https://github.com/yaorz26/SlayTheSpireCardsModMaker/releases/latest/download/CardImageModMaker.zip) · [视频教程](https://www.bilibili.com/video/BV1cpju6TE7p/)

## 从旧版升级

**已有项目不需要重做，但要用新版重新导出。** 单独更新制作工具不会修改已安装的 Mod。

1. 关闭游戏和工具，备份旧工具目录下的 `projects` 文件夹和 `projects.json`。只有 `projects` 也可以，工具会扫描其中的 `project.json`。
2. 将新版压缩包解压到游戏根目录，把备份复制到新工具目录。请一并更新 `templates`，只换 exe 仍会导出旧版运行时。
3. 按下方步骤更新卡名文件。进入每个旧项目，点「导出项目包」，用新包替换游戏 `Mods` 中的同名旧包。检查是否还装着重复的本地或工坊版本。
4. 重启游戏。若把 Mod 分享给了其他玩家，请将重新导出的压缩包发给他们。

## 第一次使用

1. 从 Releases 下载 `CardImageModMaker.zip`，解压后确认 `CardImageModMaker` 文件夹与 `SlayTheSpire2.exe` 在同一级。Windows x64 版已包含 .NET 运行时。
2. 打开 `CardImageModMaker.exe`，点击「新建/更新卡名文件」。工具会安装或更新 `Mods/CardsReader`。
3. 启动游戏，确认已允许加载模组并启用 CardsReader。若刚启用，请重启游戏。等主菜单加载完毕后退出，再点一次「新建/更新卡名文件」。游戏更新或增减卡牌 Mod 后也可这样刷新。
4. 点「新建项目」。项目名可用英文、数字和下划线，会同时用作 Mod ID。进入项目后按中文名、英文类型名或 `CARD.ID` 搜索，同名卡可查看右侧详细 ID 来区分职业。
5. 选择卡牌和图片，按需勾选「先古卡样式」，点「确认修改」。支持 PNG、JPG、JPEG、WebP。普通卡适合横图，先古卡适合竖图，游戏会居中裁剪。
6. 点「导出项目包」，将 `projects/项目名/release/项目名.zip` 分享给其他玩家，或解压到游戏 `Mods` 目录。确保 `Mods/项目名/` 下有同名的 JSON、PCK 和 DLL 三个文件。启用后重启游戏。
7. 要撤销某张卡的替换，选中它，点击「移出当前卡图」，再重新导出和安装。

## 黯淡匕首

搜索「黯淡匕首」可以分别设置以下三个阶段的图片与样式。

| 条目 | 升级等级 |
| --- | --- |
| 黯淡匕首 | 初始至 +2 |
| 精致匕首 | +3 至 +5 |
| 无瑕匕首 | +6 及以上 |

独立运行时，没设置的升级阶段沿用基础图和样式。没有基础图时，未设置的阶段保留游戏原图。

## 其他卡图 Mod 与 SkinChanger

- 独立包无需制作工具、CardsReader 或其他前置 Mod。多个不同项目可以共存，建议避免在多个独立包中同时替换同一张卡。
- 使用 SkinChanger 时，将它排在卡图包之前，按提示重启。新版包提供 `framed_card_project.json`，可在切换器中调整卡图优先级或为单张卡选回原版。
- **已知限制**　实测 SkinChanger 1.0.44 接管后，按卡牌类型选择图片，只读取匕首基础图。需要分阶段换图时，请停用切换器并重启，使用导出包自带的运行时。

## 开发和测试

工具把每张图片编码为项目自己的 Godot 纹理，写入 PCK。随包 DLL 处理普通、高清检视和先古布局。先古样式只影响显示，卡牌的实际稀有度保持不变。读卡组件在游戏完成模型预加载后写出 `CardsReader.card_ids.txt`。

在 Windows 上安装 .NET 9 SDK，在项目根目录用 PowerShell 执行以下命令。常规构建使用仓库中的模板，无需游戏文件。

```powershell
dotnet run --project tests/CardImageModMaker.Tests.csproj -c Release
./publish.ps1
```

需要修改读卡组件或导出运行时时，编辑 `runtime` 下的源码，将环境变量 `STS2_DIR` 设为本机游戏根目录，执行 `./publish.ps1 -RebuildTemplates`。更新源码时请同步提交 `templates` 下的两个新 DLL。发布包位于 `blank_release/CardImageModMaker.zip`。
