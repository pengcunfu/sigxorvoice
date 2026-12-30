# AGENTS.md

给在本仓库工作的 AI 编码助手（Claude Code / Cursor / Codex 等）的说明，人类贡献者同样适用。
与 `Makefile`、`scripts/verify-version.ps1` 冲突时以脚本实际校验为准。

## 项目

**SigxorVoice**：从燧岚工具箱（DevEnv）独立出来的 Windows 本机离线语音输入工具，纯 WPF（`net10.0-windows`），不使用 WebView2。解决方案是 `SigxorVoice.slnx`。

- `SigxorVoice/`：WPF 宿主（主窗口、托盘、单实例、全局低级键盘钩子、语音服务、SenseVoice 识别、模型下载、语音浮层、文本注入）
- `SigxorVoice.Tests/`：xunit 单元测试，引用宿主工程，只测纯函数 / 序列化 / 路径校验
- `scripts/`：发布与版本脚本
- `installer/`：NSIS 安装脚本（`SigxorVoice.nsi`，须 UTF-8 with BOM；按用户安装到 `%LOCALAPPDATA%\Programs\SigxorVoice`，兼容自更新器就地替换 exe）
- `docs/`：需要时补充的参考文档

## 常用命令

```bash
make run           # Debug 编译并启动
make build         # Release 全量构建
make test          # 单元测试
make verify        # 校验 VERSION / csproj / CHANGELOG 一致
make publish       # 单文件发布 -> publish/win-x64/
make installer     # NSIS 安装包 -> publish/installer/（先 publish，需 makensis）
make bump-version  # 递增补丁版本并同步 VERSION / csproj / CHANGELOG
make clean         # 清理构建产物
```

## 硬性约定

1. **提交信息用中文**：`类型: 标题` 加详细正文，类型用 `功能:` `修复:` `重构:` `性能:` `文档:` `样式:` `测试:` `杂项:`；**绝不添加 AI 署名**（`Co-Authored-By:`、`Generated with ...`、`Signed-off-by:`）。
2. **`Makefile` 保持纯 ASCII**：`LC_ALL=C grep -c '[^ -~\t]' Makefile` 必须为 `0`，中文写进脚本或文档。
3. **版本号三处同改**：`VERSION`、`SigxorVoice/SigxorVoice.csproj`（`Version` / `AssemblyVersion` / `FileVersion` / `InformationalVersion`）、`CHANGELOG.md`；改完跑 `make verify`。
4. **数据目录**：用户数据在 `文档\FNSoftware\SigxorVoice\`（设置、日志、模型、录音、crash.log）；不要写到 `%LOCALAPPDATA%`。首次启动只读导入改名前的 `文档\FNSoftware\SigXorVoice\settings.json` 并只读复用其模型目录，以及更早的 `文档\FNSoftware\SigXor\` 与 `文档\FNSoftware\DevEnv\` 设置与模型，不修改、不删除旧目录。
5. **品牌**：产品 / 程序集 / 进程 / 产物名为 `SigxorVoice`；命名空间根 `SigxorVoice`。面向用户的显示名为「燧岚语音」（窗口标题、托盘提示、安装程序标题、快捷方式、卸载项显示名）；开始菜单目录统一用无空格的 `SigxorVoice`，目录内只放「燧岚语音.lnk」一个启动快捷方式，不再创建英文搜索别名快捷方式（`BRAND-05`）；安装与卸载清理旧版英文搜索别名「Sigxor Voice」与旧标识 `SigXorVoice` / `SigXor Voice` 遗留的开始菜单目录、快捷方式、安装目录、自启值与卸载项（`BRAND-08`）。
6. **界面结构**：主窗口与语音浮层均为原生 WPF；托盘使用 WinForms `NotifyIcon`，因此工程同时开启 `UseWPF` 与 `UseWindowsForms`，WinForms 的隐式 using 已移除，需要时显式写 `using Forms = System.Windows.Forms;`。
7. **WPF 细则**：颜色只使用 `App.xaml` 里的资源画刷 key；窗口 `Icon="Resources/icon.ico"`；页面级 XAML 异常是静默的，排查看 `文档\FNSoftware\SigxorVoice\crash.log`。
8. **服务层逻辑改动配测试**：格式化断言锁 `InvariantCulture`；一个被测类型一个文件。
9. **语音键热键生命周期**：全局钩子跟随宿主进程，启动时 `InstallHotkeys()`，退出时释放；看门狗每 15 秒 `Reinstall()` 一次，避免系统静默卸载低级钩子。
10. **模型来源**：SenseVoice 固定从 `k2-fsa/sherpa-onnx` 的 GitHub Releases 下载 tar.bz2，用系统 `tar.exe` 解压；环境变量 `SIGXORVOICE_SPEECH_MODEL_MIRROR` 可指定镜像，`SIGXORVOICE_VOICE_IDLE_SECONDS` 可调空闲释放时间（自检用）。
11. **更新与发布**：`Program.Main` 先分发 `--updater` 助手模式；新版本启动后必须在 `App.OnStartup` 写 `.update_ok` 就绪标记，否则看门狗会回滚。更新清单 `latest.json` 走 `releases/latest/download/` 静态地址，`SIGXORVOICE_UPDATE_MANIFEST` 可覆盖地址（联调用）。推送 `v*.*.*` 标签触发 `.github/workflows/release.yml` 发布；改版本走 `make bump-version` + `make verify`。
12. **安装包**：`installer/SigxorVoice.nsi` 含中文，必须保存为 UTF-8 with BOM；每用户安装到 `%LOCALAPPDATA%\Programs\SigxorVoice`，卸载清除 HKCU Run 的 `SigxorVoice` 自启值并保留用户数据目录；开始菜单目录为 `SigxorVoice`，只含「燧岚语音.lnk」一个启动快捷方式，不创建英文搜索别名快捷方式，不创建卸载快捷方式（卸载走 Windows「设置 > 应用」）；桌面快捷方式为可选组件且默认不勾选；安装与卸载清理旧中文目录、旧英文搜索别名快捷方式、旧卸载快捷方式、历史桌面快捷方式，以及旧标识 `SigXorVoice` / `SigXor Voice` 遗留的开始菜单目录、快捷方式、安装目录、自启值与卸载项（`BRAND-08`）。
