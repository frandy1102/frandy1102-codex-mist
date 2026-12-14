# 雾面 · 更新记录

## v2.4.0 · 多窗口与混合缩放

[下载 Windows x64 便携版](Codex-Mist-v2.4.0-win-x64.zip) · [SHA-256 校验值](SHA256SUMS.txt)

- 操作 PyCharm 等其他应用时，Codex 未被遮挡的部分继续播放壁纸，不再因为失去焦点而消失。
- 显示层贴着 Codex 排列，不盖住正在操作的窗口。最小化 Codex 后隐藏。
- 支持逐显示器 DPI，修正 100% 和 125% 缩放屏幕之间移动窗口时的偏移与越界。

**从 2.3.1 升级**：取消「随 Codex 启停」并退出旧版。解压新版到可写文件夹。要保留设置，可把旧目录的「偏好.json」复制到新版目录。打开 MistStudio.exe，按需重新勾选联动。

## v2.3.1 · 首个公开便携版

面向 Windows 11 x64 商店版 Codex。

**下载 [Codex-Mist-v2.3.1-win-x64.zip](Codex-Mist-v2.3.1-win-x64.zip)，完整解压后双击 `MistStudio.exe`。**

- 本地图片、静音视频、Wallpaper Engine 独立场景和桌面跟随。
- 支持模糊、亮度、透明度、色调、阅读保护及四种预设。
- 检测本机 Steam 库，不要求安装在指定盘符。
- 可选「随 Codex 启停」，沿用原图标；修正重开 Codex 后显示层被挡住的问题。

包内附示例壁纸 `dusk.png`，不含其他用户的配置、媒体或日志。仅在手动开启联动后添加登录启动项。

**校验**：程序未签名。可用 PowerShell 执行以下命令，与[SHA256SUMS.txt](SHA256SUMS.txt) 核对。

```powershell
Get-FileHash .\Codex-Mist-v2.3.1-win-x64.zip -Algorithm SHA256
```

[使用说明与兼容范围](../README.md)
