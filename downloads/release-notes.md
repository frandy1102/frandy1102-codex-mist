雾面首个公开便携版，面向 Windows 11 x64 商店版 Codex。

**下载下方的 `Codex-Mist-v2.3.1-win-x64.zip`，完整解压后双击 `MistStudio.exe`。** 下面的 Source code 是源码，不是编译好的程序。

- 本地图片、静音视频、Wallpaper Engine 独立场景和桌面跟随。
- 支持模糊、亮度、透明度、色调、阅读保护及四种预设。
- 检测本机 Steam 库，不要求安装在指定盘符。
- 可选「随 Codex 启停」，沿用原图标；修正重开 Codex 后显示层被挡住的问题。

包内附示例壁纸 `dusk.png`，不含其他用户的配置、媒体或日志。仅在手动开启联动后添加登录启动项。

**校验**：程序未签名。可用 PowerShell 执行以下命令，与附件 `SHA256SUMS.txt` 核对。

```powershell
Get-FileHash .\Codex-Mist-v2.3.1-win-x64.zip -Algorithm SHA256
```

[使用说明与兼容范围](https://github.com/frandy1102/codex-mist#readme)
