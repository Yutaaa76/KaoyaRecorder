# 烤鸭录屏 · KaoyaRecorder

一款 Windows 桌面录屏工具。可录制指定窗口、框选区域或整个显示器，生成无声的 H.264 MP4 文件。录制使用 Windows Graphics Capture 和系统编码器，无需另装 FFmpeg。

![烤鸭录屏定时录制界面](docs/recorder.png)

## 使用

1. 选择录制模式。录窗口时从列表选取目标，录区域时点击「框选」并拖出矩形，按 Esc 或右键可以取消。
2. 设置帧率、画质和保存目录。帧率可填 1–120 FPS，选择「自定义」画质后可以设置 1–100 Mbps 的码率。
3. 按需开启「定时停止」。可选 10、30、60 分钟，也可以输入 1–1440 分钟。关闭定时后，可一直录到手动停止或触发保护条件。
4. 点击「开始录制」，或按 **Ctrl + Alt + F9** 开始和停止。到达设定时长会自动保存，也可以提前停止。

设置保存在 `%LOCALAPPDATA%\KaoyaRecorder\settings-v1.txt`。如果全局快捷键已被占用，请使用界面按钮。

## 从源码构建

在 Windows x64 上使用 PowerShell。需要 .NET Framework 4.8、.NET 8 SDK 和系统自带的 Windows Runtime 元数据。构建脚本调用 SDK 中的 Roslyn 编译器。

在仓库根目录运行

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\src\build.ps1
```

生成的单文件程序是 `src\KaoyaRecorder.exe`，界面和图标已嵌入程序。运行时无需安装 .NET SDK。

## 自检

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\src\build.ps1 -Test
.\src\Test.exe --preview
.\src\Test.exe --self-test --timer-test
```

第一条测试命令生成界面预览，第二条录制一分钟测试动画并回读 MP4。测试文件与日志保存在测试程序所在目录。请等上一项结束后再运行下一项。

## 录制注意事项

- 指定窗口可以被遮挡。最小化目标窗口可能导致画面暂停，改变目标尺寸或关闭目标窗口会停止录制。
- 框选区域限定在一台显示器内。区域录制和全屏录制会录入范围内出现的其他窗口及通知。
- 实际帧率取决于设备性能和画面更新速度。程序会定期检查本地磁盘可用空间，检测到剩余不足 1 GB 时会停止并保存。
