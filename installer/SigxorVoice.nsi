; SigxorVoice NSIS 安装脚本（NSIS 3.x，Unicode）
;
; 按用户安装（RequestExecutionLevel user，无需管理员）：默认装入
; %LOCALAPPDATA%\Programs\SigxorVoice。装在这里是因为内置自更新器会就地替换
; SigxorVoice.exe，安装目录必须对当前用户可写（Program Files 不可写）。
;
; 由 scripts/build-installer.ps1 调用，通过 /D 传入：
;   VERSION / VERSION4 / SRC_EXE / SRC_NOTICE / ICON_FILE / OUTFILE
; 本文件必须保存为 UTF-8 with BOM，否则 makensis 按 ANSI 解析中文会乱码。

Unicode true
ManifestDPIAware true

!ifndef VERSION
  !define VERSION "0.0.0"
!endif
!ifndef VERSION4
  !define VERSION4 "${VERSION}.0"
!endif
!ifndef SRC_EXE
  !define SRC_EXE "..\publish\win-x64\SigxorVoice.exe"
!endif
!ifndef SRC_NOTICE
  !define SRC_NOTICE "..\publish\win-x64\NOTICE"
!endif
!ifndef ICON_FILE
  !define ICON_FILE "..\SigxorVoice\Resources\icon.ico"
!endif
!ifndef OUTFILE
  !define OUTFILE "..\publish\installer\SigxorVoice-Setup-${VERSION}-win-x64.exe"
!endif

!include "MUI2.nsh"

!define APP_NAME "SigxorVoice"
!define APP_DISPLAY_NAME "燧岚语音"
; 旧版开始菜单英文搜索别名快捷方式（BRAND-05 已取消，仅用于安装 / 卸载清理）
!define LEGACY_SEARCH_ALIAS "Sigxor Voice"
!define APP_LEGACY_APP_NAME "SigXorVoice"
!define APP_LEGACY_SEARCH_ALIAS "SigXor Voice"
!define APP_EXE "SigxorVoice.exe"
!define APP_LEGACY_EXE "SigXorVoice.exe"
!define LEGACY_INSTALL_DIR "$LOCALAPPDATA\Programs\${APP_LEGACY_APP_NAME}"
!define LEGACY_UNINST_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APP_LEGACY_APP_NAME}"
!define UNINST_EXE "uninstall.exe"
!define UNINST_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APP_NAME}"
!define RUN_KEY "Software\Microsoft\Windows\CurrentVersion\Run"
!define SHORTCUT_DESC "SigxorVoice 燧岚语音：本机离线语音输入工具，按住语音键说话即可输入文字"

; 窗口标题与「设置 -> 应用」显示名用中文品牌名；exe / 进程 / 注册表键为 SigxorVoice
Name "${APP_DISPLAY_NAME}"
OutFile "${OUTFILE}"
BrandingText "${APP_DISPLAY_NAME} ${VERSION}"
InstallDir "$LOCALAPPDATA\Programs\${APP_NAME}"
InstallDirRegKey HKCU "${UNINST_KEY}" "InstallLocation"
RequestExecutionLevel user
ShowInstDetails nevershow
ShowUninstDetails nevershow

VIProductVersion "${VERSION4}"
VIAddVersionKey "ProductName" "${APP_NAME}"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "FileDescription" "${APP_DISPLAY_NAME} 安装程序"
VIAddVersionKey "CompanyName" "燧岚 (FNSoftware)"
VIAddVersionKey "LegalCopyright" "Copyright (c) 2026 pengcunfu"

; ---------- 界面 ----------
!define MUI_ICON "${ICON_FILE}"
!define MUI_UNICON "${ICON_FILE}"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "安装 ${APP_DISPLAY_NAME} ${VERSION}"
!define MUI_WELCOMEPAGE_TEXT "${APP_DISPLAY_NAME}（SigxorVoice）是 Windows 上的本机离线语音输入工具：按住语音键说话，松开后自动识别并把文字输入到光标处。$\r$\n$\r$\n安装到当前用户目录，无需管理员权限；设置、日志与语音模型保存在「文档\FNSoftware\SigxorVoice」。$\r$\n$\r$\n点击「下一步」继续。"
!define MUI_FINISHPAGE_TITLE "${APP_DISPLAY_NAME} 安装完成"
!define MUI_FINISHPAGE_TEXT "${APP_DISPLAY_NAME} ${VERSION} 已安装到你的电脑。$\r$\n$\r$\n首次启动需要在主界面下载 SenseVoice 语音模型（约 230 MB）；若系统已安装 DevEnv / SigXor 并使用过语音输入，会自动复用已有模型。"
!define MUI_FINISHPAGE_RUN "$INSTDIR\${APP_EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "立即运行 ${APP_DISPLAY_NAME}"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "SimpChinese"

; ---------- 组件说明 ----------
LangString DESC_SecMain ${LANG_SIMPCHINESE} "主程序、开始菜单快捷方式与卸载程序。"
LangString DESC_SecDesktop ${LANG_SIMPCHINESE} "在桌面创建 ${APP_DISPLAY_NAME} 快捷方式。"
LangString DESC_SecAutostart ${LANG_SIMPCHINESE} "登录 Windows 后自动在托盘静默启动，随时可按语音键输入。"

; ---------- 安装段 ----------
Section "主程序" SecMain
  SectionIn RO
  SetShellVarContext current

  ; 先结束正在运行的旧实例（主窗口关闭只是隐藏到托盘），否则 exe 被占用无法覆盖
  nsExec::ExecToLog '"$SYSDIR\taskkill.exe" /IM ${APP_EXE} /F'
  Pop $0
  Sleep 500

  SetOutPath "$INSTDIR"
  File "/oname=${APP_EXE}" "${SRC_EXE}"
  File "/oname=NOTICE" "${SRC_NOTICE}"
  WriteUninstaller "$INSTDIR\${UNINST_EXE}"

  ; 清理旧版本快捷方式（旧中文目录与快捷方式、旧英文搜索别名快捷方式、旧卸载快捷方式、历史桌面快捷方式）
  Delete "$SMPROGRAMS\${APP_NAME}\${APP_NAME}.lnk"
  Delete "$SMPROGRAMS\${APP_NAME}\${LEGACY_SEARCH_ALIAS}.lnk"
  Delete "$SMPROGRAMS\${APP_NAME}\${APP_DISPLAY_NAME}.lnk"
  Delete "$SMPROGRAMS\${APP_NAME}\卸载 ${APP_NAME}.lnk"
  Delete "$SMPROGRAMS\${APP_NAME}\卸载 ${APP_DISPLAY_NAME}.lnk"
  RMDir "$SMPROGRAMS\${APP_NAME}"
  Delete "$SMPROGRAMS\${LEGACY_SEARCH_ALIAS}.lnk"
  Delete "$SMPROGRAMS\${APP_DISPLAY_NAME}\${APP_DISPLAY_NAME}.lnk"
  Delete "$SMPROGRAMS\${APP_DISPLAY_NAME}\卸载 ${APP_DISPLAY_NAME}.lnk"
  RMDir "$SMPROGRAMS\${APP_DISPLAY_NAME}"
  Delete "$DESKTOP\${APP_NAME}.lnk"
  Delete "$DESKTOP\${APP_DISPLAY_NAME}.lnk"
  Delete "$DESKTOP\${LEGACY_SEARCH_ALIAS}.lnk"

  ; 清理旧标识（SigXorVoice）遗留：旧实例、安装目录、开始菜单目录与快捷方式、
  ; 桌面快捷方式、自启值与卸载项（BRAND-08）
  nsExec::ExecToLog '"$SYSDIR\taskkill.exe" /IM ${APP_LEGACY_EXE} /F'
  Pop $0
  Sleep 300
  Delete "$DESKTOP\${APP_LEGACY_APP_NAME}.lnk"
  Delete "$DESKTOP\${APP_LEGACY_SEARCH_ALIAS}.lnk"
  Delete "$SMPROGRAMS\${APP_LEGACY_APP_NAME}\*.lnk"
  RMDir "$SMPROGRAMS\${APP_LEGACY_APP_NAME}"
  Delete "$SMPROGRAMS\${APP_LEGACY_SEARCH_ALIAS}.lnk"
  DeleteRegValue HKCU "${RUN_KEY}" "${APP_LEGACY_APP_NAME}"
  DeleteRegKey HKCU "${LEGACY_UNINST_KEY}"
  Delete "${LEGACY_INSTALL_DIR}\${APP_LEGACY_EXE}.bak"
  Delete "${LEGACY_INSTALL_DIR}\${APP_LEGACY_EXE}.rollback"
  Delete "${LEGACY_INSTALL_DIR}\${APP_LEGACY_EXE}"
  Delete "${LEGACY_INSTALL_DIR}\NOTICE"
  Delete "${LEGACY_INSTALL_DIR}\${UNINST_EXE}"
  RMDir "${LEGACY_INSTALL_DIR}"

  ; 开始菜单目录统一为 SigxorVoice（无空格），目录内只放「燧岚语音.lnk」
  ; 一个启动快捷方式，不再创建英文搜索别名快捷方式。不创建卸载快捷方式，
  ; 卸载走 Windows「设置 > 应用」中的卸载项（BRAND-05）。
  CreateDirectory "$SMPROGRAMS\${APP_NAME}"
  CreateShortcut "$SMPROGRAMS\${APP_NAME}\${APP_DISPLAY_NAME}.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0 SW_SHOWNORMAL "" "${SHORTCUT_DESC}"

  ; 控制面板「应用和功能」中的卸载项（按用户，写在 HKCU）
  WriteRegStr HKCU "${UNINST_KEY}" "DisplayName" "${APP_DISPLAY_NAME}"
  WriteRegStr HKCU "${UNINST_KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINST_KEY}" "Publisher" "燧岚 (FNSoftware)"
  WriteRegStr HKCU "${UNINST_KEY}" "Comments" "SigxorVoice 本机离线语音输入工具"
  WriteRegStr HKCU "${UNINST_KEY}" "DisplayIcon" "$INSTDIR\${APP_EXE}"
  WriteRegStr HKCU "${UNINST_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINST_KEY}" "UninstallString" '"$INSTDIR\${UNINST_EXE}"'
  WriteRegStr HKCU "${UNINST_KEY}" "QuietUninstallString" '"$INSTDIR\${UNINST_EXE}" /S'
  WriteRegDWORD HKCU "${UNINST_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINST_KEY}" "NoRepair" 1
SectionEnd

; /o：桌面快捷方式为可选组件，默认不勾选，安装器不得默认在桌面创建快捷方式
Section /o "桌面快捷方式" SecDesktop
  SetShellVarContext current
  CreateShortcut "$DESKTOP\${APP_DISPLAY_NAME}.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0 SW_SHOWNORMAL "" "${SHORTCUT_DESC}"
SectionEnd

Section /o "开机自动启动" SecAutostart
  WriteRegStr HKCU "${RUN_KEY}" "${APP_NAME}" '"$INSTDIR\${APP_EXE}" --silent'
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SecMain} $(DESC_SecMain)
  !insertmacro MUI_DESCRIPTION_TEXT ${SecDesktop} $(DESC_SecDesktop)
  !insertmacro MUI_DESCRIPTION_TEXT ${SecAutostart} $(DESC_SecAutostart)
!insertmacro MUI_FUNCTION_DESCRIPTION_END

; ---------- 卸载段 ----------
Section "Uninstall"
  SetShellVarContext current

  nsExec::ExecToLog '"$SYSDIR\taskkill.exe" /IM ${APP_EXE} /F'
  Pop $0
  Sleep 500

  ; 自更新器运行时可能留下的备份 / 临时文件
  Delete "$INSTDIR\${APP_EXE}.bak"
  Delete "$INSTDIR\${APP_EXE}.rollback"
  Delete "$INSTDIR\.update_ok"
  Delete "$INSTDIR\${APP_EXE}"
  Delete "$INSTDIR\NOTICE"

  Delete "$DESKTOP\${APP_DISPLAY_NAME}.lnk"
  Delete "$DESKTOP\${APP_NAME}.lnk"
  Delete "$DESKTOP\${LEGACY_SEARCH_ALIAS}.lnk"
  Delete "$SMPROGRAMS\${APP_NAME}\${APP_DISPLAY_NAME}.lnk"
  Delete "$SMPROGRAMS\${APP_NAME}\${LEGACY_SEARCH_ALIAS}.lnk"
  Delete "$SMPROGRAMS\${APP_NAME}\${APP_NAME}.lnk"
  Delete "$SMPROGRAMS\${APP_NAME}\卸载 ${APP_DISPLAY_NAME}.lnk"
  Delete "$SMPROGRAMS\${APP_NAME}\卸载 ${APP_NAME}.lnk"
  RMDir "$SMPROGRAMS\${APP_NAME}"
  Delete "$SMPROGRAMS\${LEGACY_SEARCH_ALIAS}.lnk"
  Delete "$SMPROGRAMS\${APP_DISPLAY_NAME}\${APP_DISPLAY_NAME}.lnk"
  Delete "$SMPROGRAMS\${APP_DISPLAY_NAME}\卸载 ${APP_DISPLAY_NAME}.lnk"
  RMDir "$SMPROGRAMS\${APP_DISPLAY_NAME}"

  ; 清理旧标识（SigXorVoice）遗留入口（BRAND-08）
  nsExec::ExecToLog '"$SYSDIR\taskkill.exe" /IM ${APP_LEGACY_EXE} /F'
  Pop $0
  Delete "$DESKTOP\${APP_LEGACY_APP_NAME}.lnk"
  Delete "$DESKTOP\${APP_LEGACY_SEARCH_ALIAS}.lnk"
  Delete "$SMPROGRAMS\${APP_LEGACY_APP_NAME}\*.lnk"
  RMDir "$SMPROGRAMS\${APP_LEGACY_APP_NAME}"
  Delete "$SMPROGRAMS\${APP_LEGACY_SEARCH_ALIAS}.lnk"
  DeleteRegValue HKCU "${RUN_KEY}" "${APP_LEGACY_APP_NAME}"
  DeleteRegKey HKCU "${LEGACY_UNINST_KEY}"
  Delete "${LEGACY_INSTALL_DIR}\${APP_LEGACY_EXE}.bak"
  Delete "${LEGACY_INSTALL_DIR}\${APP_LEGACY_EXE}.rollback"
  Delete "${LEGACY_INSTALL_DIR}\${APP_LEGACY_EXE}"
  Delete "${LEGACY_INSTALL_DIR}\NOTICE"
  Delete "${LEGACY_INSTALL_DIR}\${UNINST_EXE}"
  RMDir "${LEGACY_INSTALL_DIR}"

  DeleteRegValue HKCU "${RUN_KEY}" "${APP_NAME}"
  DeleteRegKey HKCU "${UNINST_KEY}"

  Delete "$INSTDIR\${UNINST_EXE}"
  RMDir "$INSTDIR"

  ; 静默卸载 /S 时默认保留用户数据
  MessageBox MB_YESNO|MB_ICONQUESTION "是否同时删除用户数据（设置、日志、录音与已下载的语音模型）？$\r$\n$\r$\n位置：$DOCUMENTS\FNSoftware\SigxorVoice$\r$\n选择「否」将保留数据，以后重新安装可继续使用。" /SD IDNO IDNO KeepData
  RMDir /r "$DOCUMENTS\FNSoftware\SigxorVoice"
  KeepData:
SectionEnd
