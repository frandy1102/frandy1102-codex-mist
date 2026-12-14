# 雾面 · Codex Mist

给 Windows 版 Codex 加一层可调的毛玻璃背景。可用本地图片、静音视频，或从 Wallpaper Engine 里单独选一张壁纸。**切换 Codex 背景，不必更换桌面。**

A Windows companion for Codex with frosted backgrounds, local media and optional Wallpaper Engine integration.

[下载 v2.4.0 · Windows x64 便携版](https://github.com/frandy1102/frandy1102-codex-mist/raw/refs/heads/main/downloads/Codex-Mist-v2.4.0-win-x64.zip) · [更新说明](downloads/release-notes.md) · [示例壁纸](examples/dusk.png) · [反馈问题](https://github.com/frandy1102/frandy1102-codex-mist/issues)

![雾面面板：本地图片与玻璃效果预览](docs/panel.png)

> 面板截图使用随附的示例图和示意路径。对话区是预览组件，不是实际聊天记录。

## 第一次使用

1. 下载 [Windows 便携包](downloads/Codex-Mist-v2.4.0-win-x64.zip)，完整解压到当前用户可写的文件夹。不要直接在压缩包里运行。
2. 打开 `MistStudio.exe`。第一次可在 **本地文件** 里选择随包的 `dusk.png`，不需要安装 Wallpaper Engine。
3. 选择「轻雾」「清透」「深夜」或「专注」，也可以分别调整透明度、模糊、亮度和色调。想让代码更清晰，打开 **阅读保护**。
4. 点击 **应用到 Codex**，回到 Codex 主窗口。双击系统托盘中的青绿色玻璃图标可再次打开设置。

### 自动跟随 Codex

默认不添加登录启动项。需要自动加载时，右击雾面的托盘图标，勾选 **随 Codex 启停**。之后用原来的 Codex 图标即可。

- **打开**：读取上一次点击“应用”保存的壁纸和参数，不弹面板。
- **切换窗口**：在 PyCharm 等其他应用中工作时，Codex 露出的区域仍播放壁纸，前面的应用不受影响。不同缩放比例的屏幕分别定位。
- **最小化**：隐藏壁纸层，稍后释放独立媒体资源。还原窗口时自动恢复。
- **关闭最后一个主窗口**：关闭雾面及其独立渲染窗口，保留轻量监听器。不会关掉你的桌面壁纸软件。
- **退出 / 卸载**：托盘里取消勾选，退出雾面，再删除解压目录。移动或升级程序前也请先取消勾选。

也可在程序目录用 PowerShell 管理联动：

```powershell
.\MistLink.exe --enable    # 开启当前用户登录时的监听器
.\MistLink.exe --disable   # 只关闭监听器，保留当前效果
.\MistLink.exe --remove    # 关闭监听器和雾面，保留偏好
```

## 三种壁纸来源

| 来源 | 行为 |
| --- | --- |
| 本地文件 | 拖入文件或粘贴完整路径。推荐 PNG、JPG、H.264 MP4；视频静音循环。 |
| 壁纸库 | 从 Steam 库读取已下载的场景、视频和内置项目，可按名称或创意工坊 ID 搜索。默认仅显示全年龄项目。 |
| 跟随桌面 | 读取 Wallpaper Engine 主屏当前壁纸。切回 Codex 或点「刷新」可更新。 |

Wallpaper Engine 场景及桌面跟随需要本机已安装并运行 [Wallpaper Engine](https://www.wallpaperengine.io/)。场景通过它的[命令行接口](https://help.wallpaperengine.io/en/functionality/cli.html)在独立窗口渲染，播放进度、声音和自定义参数可能与桌面不同。网页和应用程序型壁纸不加载。视频格式支持取决于 Windows 解码器。

## 兼容性与数据

- 面向 **Windows 11 x64、微软商店版 Codex**。识别 `OpenAI.Codex` 包的主窗口，不针对终端、浏览器或 IDE 插件。
- 使用 WPF 外部显示层，不修改 Codex 安装文件，不需要 API Key。图层不接收鼠标点击，跟随当前桌面上的 Codex 主窗口，不会全局置顶。高透明度数值会让壁纸更明显，也可能降低文字对比度。
- 动态场景通过 Windows 图形捕获读取雾面专用的 Wallpaper Engine 窗口，不以聊天窗口或整个桌面为捕获源。动态壁纸会额外占用图形资源。
- 设置写入程序旁的 `偏好.json`，含选择的本地路径。只有手动创建同级 `logs` 文件夹才会写诊断日志。反馈问题时不要上传偏好文件或未脱敏的日志。
- 便携版未做代码签名。可用 [SHA-256 校验值](downloads/SHA256SUMS.txt) 核对下载包，或自行构建。

## 从源码构建

在 Windows x64 环境下，需要 .NET Framework 4.8 系列的编译器、WPF 和系统 WinMetadata。无需 NuGet 依赖。

```powershell
# 在仓库根目录
.\src\build.ps1
.\dist\MistStudio.exe
```

两个程序要放在同一目录。主程序负责选择媒体、预览和显示；监听器只处理窗口生命周期。若使用其他分支或旧版，先退出原来的实例，再启动新版本。

## 常见问题

- **看不到壁纸**：先确认 Codex 主窗口未最小化或被完全遮挡。确认面板里已点“应用”，再用示例 PNG 排除视频解码或 Wallpaper Engine 问题。
- **壁纸库为空**：启动 Steam 和 Wallpaper Engine，让壁纸下载完成，再点“刷新”。自定义目录也可用“本地文件”载入场景文件夹。
- **联动没有自动启动**：确认两个程序都还在原来的目录；移动后重新勾选「随 Codex 启停」。

这是独立的社区工具，与 OpenAI、Valve 和 Wallpaper Engine 无官方关联。发行包不含第三方壁纸、视频或音乐。
