# Am I Nima 单词组合助手

输入中文或英文，可以查待发现搭配、查两个词的合成结果，也可以从目标词反查材料。启用实时同步后，材料和结果的拥有状态会随游戏进度更新。

[下载 Windows 完整版（ZIP）](https://github.com/Nood17/NimaWordHelper/releases/download/v2.2.0/NimaWordHelper-Public-2.2.0-win-x64.zip) · [观看普通话配音演示（MP4）](https://github.com/Nood17/NimaWordHelper/releases/download/v2.1.0/NimaWordHelper-Promo-zh-CN.mp4) · [所有发行版本](https://github.com/Nood17/NimaWordHelper/releases)

## 下载后使用

1. 解压 Windows 发布包，双击 `NimaWordHelper.exe`。EXE 也可以单独复制到其他文件夹运行。
2. 程序自动查找 Steam 游戏目录和当前用户的存档。没有找到时，点击“游戏文件夹”手动选择。
3. 首次运行会直接读取本机游戏的组合表和词条翻译，随后缓存到本机。无需 Python、浏览器、联网下载词库或先启动游戏。
4. 输入中文或英文可搜索游戏关键词和组合表里的词，包括尚未收集和没有配方的词。同一译名对应多个词时，左侧会列出各自的英文标识。勾选“仅已拥有的搭配”后，右侧只显示手里有的搭配词。点击任一搭配行复制英文，例如 `Water`。
5. 首次需要同步尚未存档的游戏进度时，下载完整版 ZIP，关闭游戏，在完整版文件夹中运行助手并点击“启用实时同步”，然后从 Steam 启动游戏并读档。

原生加载器放在完整版的“实时组件”文件夹，主 EXE 不内嵌或自解包原生加载器。如果系统阻止首次复制实时组件，将该文件夹的内容复制到游戏目录，再点击一次“启用实时同步”。独立查询窗口不依赖该安装步骤。

未连接游戏时使用存档模式；指定某个存档后，不会被实时进度覆盖。游戏中的词库变化通常在约一秒内反映到窗口。支持窗口置顶、仅显示已拥有的搭配，以及选择显示合成结果。

## 三种查询

- **待发现搭配**沿用游戏的新词提示，只列出至少能产生一个未收集词条的搭配。
- **合成查询**先在左侧选材料，再输入第二个词，查看这两个词的所有产物。第二个词留空可浏览第一种材料的全部配方，包括已收集的结果。
- **来源查询**在左侧输入并选中目标词，查看游戏组合表中所有能产出它的材料对。材料齐全的组合排在前面。点击材料或结果的词名单元格可复制它的英文名。

## 运行环境

- Windows 10/11 x64，.NET Framework 4.8。
- 已安装的 Steam Mono 版 Am I Nima。已在游戏 1.0.8、Unity 2022.3.4f1 的本地文件上验证资源读取。
- 翻译来自使用者本机的游戏，支持的中文词名取决于本地游戏是否提供对应翻译。
- 首次启用实时同步需要能写入游戏目录；不会替换游戏原始程序集或修改存档。
- 当前构建未附加代码签名。

发布包不包含游戏程序集、完整游戏资源、个人存档、实际进度报告或游戏反编译源码。

## 隐私

工具的查询、游戏资源读取和进度同步均在本机完成，没有遥测或上传接口。

设置、词库缓存和同步快照保存在当前用户的 `%LOCALAPPDATA%\NimaWordHelper`。默认存档位置通过当前用户目录计算，不写死用户名或盘符。这些运行时文件不属于发布包，也被 `.gitignore` 排除。

错误报告只保留异常类型和经过路径脱敏的消息，不写入完整调用堆栈。发布构建不产生 PDB，使用统一源码路径映射。演示图和自动测试只使用虚构词库与存档。

## 构建与测试

在 Windows 上安装 .NET SDK 6 或更新版本后：

```powershell
.\scripts\build.ps1
```

脚本恢复固定版本的官方 NuGet 包、构建 EXE、运行合成数据测试，并生成 `artifacts/release`。源码中包含已构建的实时同步组件，普通构建不需要提供游戏 DLL。

修改实时组件后，使用自己的游戏安装重新构建：

```powershell
.\scripts\build.ps1 -RefreshBridge -GameDir '你的游戏目录'
```

该操作从 BepInEx 官方固定版本下载加载器并验证 SHA-256；游戏程序集仅作为本地编译引用，不会进入发布包。

## 发布

源码可作为 GitHub 仓库内容。Windows EXE/ZIP 放到 Releases，不要把 `bin`、`obj`、`vendor`、`artifacts`、本机配置或存档加入仓库。

发布前可运行：

```powershell
python .\scripts\audit_release.py --root .\artifacts\release --report .\artifacts\privacy-audit.json
```

审计会递归检查 ZIP 和 EXE 内嵌资源，寻找本机用户名/路径、常见密钥格式和存档等不应发布的文件。`--marker-file` 可以额外指定只在本机保存的敏感字符串列表。

## 参与改进

欢迎提交 [Pull Request](https://github.com/Nood17/NimaWordHelper/pulls)。修改查询、同步或翻译显示后，可用上面的构建命令运行测试。提交示例时请使用虚构进度，方便其他人复现。

## 许可与第三方组件

助手源码使用 MIT 许可证。第三方组件及其来源见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) 和 `licenses/`。

本项目是非官方辅助工具。游戏本身不在本项目的许可证覆盖范围内。

![合成数据演示](docs/preview.png)
