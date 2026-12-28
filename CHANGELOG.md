# Changelog

本文件记录各版本变更。发布新版本时请在此补充条目，并打 Git 标签（如 `v0.1.0`）触发 Release 工作流。

格式基于 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/)。

## [0.1.1] - 2026-12-28

### Added
- 集成 NSIS 安装程序：`make installer` 与发布流水线生成 `SigXorVoice-Setup-x.y.z-win-x64.exe`（附 `.sha256`），按当前用户安装到 `%LOCALAPPDATA%\Programs\SigXorVoice`（无需管理员，安装目录对当前用户可写，兼容内置自更新器）
- 安装组件提供开始菜单快捷方式、卸载程序、可选桌面快捷方式与可选开机自启动；在「设置 → 应用」注册卸载项，卸载时可选择同时删除 `文档\FNSoftware\SigXorVoice` 用户数据（静默卸载默认保留）
- GitHub Release 同时发布 NSIS 安装包与便携版单文件 exe；`latest.json` 仍指向单文件 exe 供应用内自更新使用

### Changed
- 语音识别流程不再弹出 Windows 托盘通知：识别完成（「文字输入完成」及识别文字预览）、未识别到语音/文字、识别失败/错误只在主界面状态栏和调试日志（调试模式）中体现，避免每次输入都弹通知打断；语音服务启停、模型未下载等操作提示仍由「显示操作通知」开关控制

## [0.1.0] - 2026-12-28

### Added
- 从燧岚工具箱（DevEnv）独立出语音输入功能，新建纯 WPF 项目 SigXorVoice，不依赖 WebView2
- 保留按住说话 / 轻按切换两种录音方式，松开或再次按键后由 SenseVoice（sherpa-onnx）本机离线识别并把文字粘贴或逐字输入到光标处
- 保留全局低级键盘钩子（右 Alt / 左 Alt / 右 Ctrl / 左 Ctrl / Caps Lock 可配置）、修饰键组合同按不误触、钩子看门狗定时重挂、空闲 10 分钟释放引擎并在按键时自动唤醒
- 原生 WPF 主窗口：服务状态与启停、模型状态、下载 / 删除模型、打开模型目录、语音键与识别语言、行为选项、长按阈值与输入延迟、开机自启与关闭到托盘
- 托盘图标与气泡通知、单实例唤醒、语音浮窗（不抢焦点、跟随鼠标所在屏幕）
- 首次启动导入 DevEnv / SigXor 的语音设置，并只读复用其已有的 SenseVoice 模型目录，无需重复下载
- 数据目录为 文档\FNSoftware\SigXorVoice（设置、日志、模型、录音）
- 内置检查更新与自动更新：启动后静默检查 GitHub Releases（可在设置中关闭），托盘菜单与「关于」页可手动检查更新，下载后校验 SHA256 并自动重启完成升级；内嵌更新器带 30 秒看门狗，新版本启动失败自动回滚，也支持手动回滚上一版本
- 版本管理三处同步（VERSION / csproj / CHANGELOG）并提供 bump-version、verify-version 与本地 make release；GitHub Actions 在推送 v* 标签时自动测试、发布单文件 exe 并生成 latest.json

### Fixed
- 修复识别完成后文字无法输入到输入框：语音键（默认右 Alt）在低级键盘钩子里直接吞掉，不再转发给前台程序，避免单独按一下 Alt / Ctrl 在浏览器、VS Code、Office 或带菜单的窗口里激活菜单栏 / 快捷键提示并抢走输入框焦点，导致随后的 Ctrl+V 粘贴无效；与其它键的组合键仍按 chord 判定，不会误触发录音
- 文字注入更稳健：记录按下语音键时目标窗口的焦点控件，粘贴前恢复前台窗口并等待确认后再发送 Ctrl+V；剪贴板被其它程序占用时自动重试，粘贴后延迟恢复原剪贴板内容（仅在剪贴板仍是本次识别结果时恢复）；SendInput 失败时退回 WM_PASTE 或逐字输入；调试模式下把注入过程写入 Logs\voice.log
