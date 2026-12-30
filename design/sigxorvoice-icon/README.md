# SigxorVoice 应用图标

SigxorVoice 的品牌应用图标：浅蓝圆角方底 + 白色麦克风，右下叠深蓝圆角方块与白色「文」字，辅以两枚蓝色信号弧。

`SigxorVoice/Resources/icon.ico` 由本目录的 `sigxorvoice-icon.svg` 渲染生成。

## 文件

| 文件 | 说明 |
|------|------|
| `sigxorvoice-icon.svg` | 矢量源文件（1024×1024 画布） |
| `sigxorvoice-icon.ico` | 多尺寸图标（16 / 24 / 32 / 48 / 64 / 128 / 256），与宿主资源一致 |
| `png/sigxorvoice-{16,24,32,48,64,128,256}.png` | 各尺寸透明背景 PNG |
| `preview.png` | 256px 预览图 |

## 使用位置

- 任务栏 / exe 图标：`SigxorVoice.csproj` 的 `ApplicationIcon`
- 窗口图标与主窗口品牌图：`Views/MainWindow.xaml` 引用 `/Resources/icon.ico`
- 托盘图标：`App.xaml.cs` 的 `LoadTrayIcon()` 从内嵌 `/Resources/icon.ico` 读取
