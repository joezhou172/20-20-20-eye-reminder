# 20-20-20 Eye Reminder

一个轻量的 20-20-20 护眼提醒工具，包含 Windows 桌面版和 Android 版源码。

## 功能

- 默认每 20 分钟提醒一次，看向约 6 米外并休息 20 秒。
- Windows 版运行在系统托盘，不抢当前输入焦点。
- 休息必须手动确认后才开始计时。
- 支持稍后 5 分钟、跳过本次、暂停 1 小时、重置倒计时。
- 支持顶部低透明倒计时，可在设置中关闭。
- 支持开机自启、提示音、扬声器选择、提醒间隔和休息时长设置。
- Android 版使用低优先级前台服务维持后台计时。

## 下载

Windows 编译版请到 GitHub Releases 下载。

## 源码结构

```text
src/windows/    Windows 桌面版 C# WinForms 源码
src/android/    Android 原生工程源码
scripts/legacy/ 早期 PowerShell 托盘脚本版
```

## 构建 Windows 版

在 Windows 上使用 .NET Framework SDK 自带的 C# 编译器：

```powershell
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe `
  /nologo /target:winexe /optimize+ /platform:anycpu `
  /out:TwentyTwentyTwentyEyeReminder.exe `
  /reference:System.dll `
  /reference:System.Windows.Forms.dll `
  /reference:System.Drawing.dll `
  .\src\windows\TwentyTwentyTwentyEyeReminder.cs
```

自检：

```powershell
.\TwentyTwentyTwentyEyeReminder.exe /selftest
```

## 构建 Android 版

需要本机已安装 Android SDK 和 Gradle。进入 Android 工程目录后执行：

```powershell
cd src\android
gradle assembleDebug
```

生成的 APK 位于 `src/android/app/build/outputs/apk/debug/`。

## 许可

MIT License

