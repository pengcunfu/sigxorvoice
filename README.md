# SigXorVoice

Windows 上的本机离线语音输入工具：按住语音键（默认右 Alt）说话，松开后自动识别并把文字输入到光标处。从[燧岚工具箱（DevEnv）](../DevEnv) 中独立出来的纯 WPF 应用，不依赖 WebView2。

## 特性

- **按住说话 / 轻按切换**：按住语音键超过长按阈值后松手结束；轻按一次开始录音，再按一次结束并识别；右 Alt + 其它键作为组合键时不误触。
- **本机离线识别**：SenseVoice（sherpa-onnx，int8 模型，约 230 MB）在 CPU 上运行，录音不出本机。
- **自动输入**：默认通过剪贴板粘贴到按下语音键前的窗口与光标处，也可改为逐字 SendInput 输入（自动恢复剪贴板内容）。
- **省内存**：连续 10 分钟无语音操作后释放引擎（约 300 MB），下次按语音键自动唤醒。
- **纯原生界面**：主窗口、语音浮窗、托盘通知全部是 WPF / WinForms 原生，无浏览器内核。

## 目录

| 目录 | 说明 |
|------|------|
| `SigXorVoice/` | WPF 宿主：窗口、托盘、热键、语音服务、模型管理 |
| `SigXorVoice.Tests/` | xunit 单元测试（快捷键、设置规整与导入、模型目录校验） |
| `scripts/` | 版本校验、递增、发布、停止进程脚本 |

数据目录：`文档\FNSoftware\SigXorVoice\`（`settings.json`、`Logs\`、`Models\Speech\`、`Audio\`、`crash.log`）。

首次启动会尝试从 `文档\FNSoftware\SigXor\settings.json` 导入语音设置，并只读复用 `文档\FNSoftware\SigXor\Models\Speech`（以及 `DevEnv\Models\Speech`）里已有的模型。

## 常用命令

```bash
make run          # Debug 编译并启动
make build        # Release 编译整个解决方案
make test         # 单元测试
make verify       # 校验 VERSION / csproj / CHANGELOG 一致
make publish      # 单文件发布 -> publish/win-x64/
make bump-version # 递增补丁版本并同步 VERSION / csproj / CHANGELOG
make clean        # 清理构建产物
```

## 系统要求

- Windows 10 / 11 x64
- .NET 10 Desktop Runtime（框架依赖发布）
- 麦克风；如缺少 `sherpa-onnx` 运行所需运行库，请安装 Microsoft Visual C++ 2015-2022 Redistributable (x64)

## 更新机制

- 更新清单走 GitHub Releases 静态地址 `https://github.com/pengcunfu/sigxorvoice/releases/latest/download/latest.json`（不调用 `api.github.com`，避免限流）。
- 启动 5 秒后静默检查一次更新（设置里可关闭「启动时自动检查更新」），发现新版本只做托盘提示；在「关于」页或托盘菜单「检查更新」中确认后下载、校验 SHA256，再由内嵌的 `--updater` 更新器替换 exe 并重启。
- 更新器带提交看门狗：新版本 30 秒内未写入就绪标记或进程提前退出，会自动回滚到 `SigXorVoice.exe.bak` 并重启旧版；「关于」页也可手动回滚到上一版本。
- 本地联调可用环境变量 `SIGXORVOICE_UPDATE_MANIFEST` 指向自建的 `latest.json`。

## 发布新版本

```bash
make bump-version BUMP_ARGS="-Part patch"   # 同步 VERSION / csproj / CHANGELOG
git commit -am "杂项: 版本号升至 x.y.z"
make release                                # verify 后打 vX.Y.Z 标签并推送
```

推送 `vX.Y.Z` 标签会触发 `.github/workflows/release.yml`：校验 VERSION、运行单元测试、发布框架依赖单文件 exe，并上传 `SigXorVoice-x.y.z-win-x64.exe`、`.sha256`、`latest.json`、`NOTICE` 到 GitHub Release。

## 许可

Apache-2.0，见 [LICENSE](LICENSE) 与 [NOTICE](NOTICE)。
