# 麦克风输入图标

SigxorVoice 的麦克风输入图标（旧版配色方案），延续旧版应用图标的家族语言：
青绿圆角方底 + 白色几何字形 + 琥珀胶囊条。新版应用图标见 `../sigxorvoice-icon/`。

## 设计说明

| 元素 | 说明 | 颜色 |
|------|------|------|
| 圆角方底 | 与应用图标同色、同圆角（56/256，约 22%） | `#0F766E` 品牌青 |
| 音头 + 拾音支架 + 支杆 | 白色几何造型，圆头粗线条，小尺寸仍可辨认 | `#FFFFFF` |
| 底座 | 直接复用应用图标里的琥珀色胶囊条（72×24，r=12），形成品牌呼应 | `#FBBF24` |
| 线性版本 | 24px 网格、2px 描边，`currentColor` 跟随前景色，用于界面按钮 / 浮层 / 状态提示 | 跟随界面 |

界面主色 `#22D3EE` 可用于线性图标着色，与 `App.xaml` 的 `AccentBrush` 一致。

## 文件

| 文件 | 说明 |
|------|------|
| `mic-input.svg` | 主图标矢量源文件（256×256 画布） |
| `mic-input-glyph.svg` | 线性图标矢量源文件（24×24 画布） |
| `mic-input.ico` | 多尺寸图标（16 / 24 / 32 / 48 / 64 / 128 / 256） |
| `png/mic-input-{16,24,32,48,64,128,256}.png` | 各尺寸透明背景 PNG |
| `preview.png` | 设计展示图（色板、多尺寸、线性图标） |

## 使用建议

- 窗口 / 托盘 / 快捷方式：`mic-input.ico` 或 `mic-input.svg`
- 界面内按钮、语音浮层状态：`mic-input-glyph.svg`，按 `Path` 几何或 `DrawingImage` 引用，颜色取 `AccentBrush` / `TextPrimaryBrush` / `TextSecondaryBrush`
