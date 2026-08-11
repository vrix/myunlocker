Unicode True
Name "MyUnlocker ${APP_VERSION}"
OutFile "${OUTPUT_FILE}"
InstallDir "$PROGRAMFILES64\MyUnlocker"
InstallDirRegKey HKLM "Software\MyUnlocker" "InstallDir"
RequestExecutionLevel admin
Icon "${APP_ICON}"
UninstallIcon "${APP_ICON}"
VIProductVersion "${APP_VERSION}.0"
VIAddVersionKey "ProductName" "MyUnlocker"
VIAddVersionKey "FileDescription" "MyUnlocker Installer"
VIAddVersionKey "FileVersion" "${APP_VERSION}"
VIAddVersionKey "ProductVersion" "${APP_VERSION}"
VIAddVersionKey "LegalCopyright" "Copyright 2026 cn.damaho"

Section "Install"
    SetOutPath "$INSTDIR"
    File "/oname=MyUnlocker.exe" "${APP_EXE}"
    WriteUninstaller "$INSTDIR\Uninstall.exe"
    WriteRegStr HKLM "Software\MyUnlocker" "InstallDir" "$INSTDIR"
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\MyUnlocker" "DisplayName" "MyUnlocker"
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\MyUnlocker" "DisplayVersion" "${APP_VERSION}"
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\MyUnlocker" "Publisher" "vrix.yan"
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\MyUnlocker" "DisplayIcon" "$INSTDIR\MyUnlocker.exe"
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\MyUnlocker" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    CreateShortcut "$SMPROGRAMS\MyUnlocker.lnk" "$INSTDIR\MyUnlocker.exe"
SectionEnd

Section "Uninstall"
    Delete "$SMPROGRAMS\MyUnlocker.lnk"
    Delete "$INSTDIR\MyUnlocker.exe"
    Delete "$INSTDIR\Uninstall.exe"
    RMDir "$INSTDIR"
    DeleteRegKey HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\MyUnlocker"
    DeleteRegKey HKLM "Software\MyUnlocker"
SectionEnd
