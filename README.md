# GPT-返回上一次的地方

**GPT Back to Where You Left Off**


一个 Windows 桌面小工具，用来记住 ChatGPT 长对话里的阅读位置。追问、往上翻旧消息、往下查看后续内容，或临时切到别处查资料前，都可以先做个标记，回来时一键跳回刚才读到的地方。

## 下载

下载 [GPT-Back-to-Where-You-Left-Off-v2-Windows.zip](./GPT-Back-to-Where-You-Left-Off-v2-Windows.zip)，先将 ZIP 完整解压到本地文件夹，再双击解压出的 `ScrollBookmark.exe`。浮窗会出现在鼠标所在屏幕的右上角。

## 使用方法

1. 打开一条能上下滚动的对话，读到想记住的位置后，点击浮窗里的「标记位置」，或按 **Ctrl + Shift + F9**。
2. 看到「已标记」后，就可以继续追问、上下翻阅，或去别处查资料。想接着读时，回到标记时的窗口和对话，点击「返回位置」，或按 **Ctrl + Shift + F10**。
3. 每次标记都会覆盖上一个位置。快捷键不可用时可以用浮窗按钮，关闭浮窗即可退出。

## 适用范围

- 适用于 Windows 10 和 Windows 11，使用系统自带的 .NET Framework。ChatGPT 网页版、桌面版，以及 Chat、Work、Codex 中的阅读区，只要当前窗口向 Windows 提供可用的竖向滚动控制，就可以尝试。实际兼容性取决于客户端和页面。
- 如果提示找不到可标记的阅读区，先切回对话正文，确认它能上下滚动。也可以把鼠标放在正文上，按快捷键重新标记。
- 工具记录的是滚动位置。切换对话、缩放或改变窗口宽度、在正文上方加载更早的消息，都可能影响返回的位置。遇到这些情况请重新标记。
- 书签只保存在程序运行时的内存中。程序无需管理员权限，不发送网络请求，也不读取对话文本。

## 点了「返回位置」但正文没跳转

- 请在同一个窗口、同一条对话里标记和返回。多栏页面可以把鼠标放在聊天正文上，按 **Ctrl + Shift + F9** 重新标记，再按 **Ctrl + Shift + F10** 返回。
- 如果浮窗提示「未检测到移动」，当前滚动区报告的位置与书签相同。正文已明显移开时，请重新标记后再试。
- 如果标记位置已超出当前滚动范围，程序会提示重新标记。对话内容重排或加载更早的消息后，建议在正文中重新标记。

## 双击后没有反应

1. 确认下载的是上面链接的 Windows ZIP，并完整解压后运行 `ScrollBookmark.exe`。程序以浮窗显示，任务栏没有单独的图标。有多个显示器时，查看双击文件时鼠标所在屏幕的右上角。
2. 如果 Windows 提示未知发布者或拦截了程序，保留提示原文。当前 EXE 没有代码签名，Windows 可能在程序启动前拦截它。公司或学校管理的电脑请联系管理员。
3. 如果弹出「程序无法启动」，可查看提示中的错误详情。能写入日志时，文件在 `%LOCALAPPDATA%\ScrollBookmark\startup-error.log`。反馈时请提供 Windows 版本、错误提示和是否出现 `ScrollBookmark.exe` 进程，以便定位原因。

## 版权与使用许可

© 2026 jinming-yang。版权所有。

允许免费下载本项目并用于非商业用途。未经版权所有者事先书面许可，不得出售、收费分发、纳入收费产品或服务，或以其他方式利用本项目盈利。其余权利保留。

## 从源码构建

在解压后的目录打开 PowerShell。以下命令使用 Windows 自带的 .NET Framework C# 编译器。

```powershell
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$wpf = Join-Path $framework 'WPF'
$references = @('WindowsBase.dll', 'UIAutomationClient.dll', 'UIAutomationTypes.dll') |
    ForEach-Object { '/reference:' + (Join-Path $wpf $_) }
$compiler = Join-Path $framework 'csc.exe'
$source = (Resolve-Path .\ScrollBookmark.cs).Path
$binary = Join-Path (Get-Location) 'ScrollBookmark.exe'
& $compiler /nologo /optimize+ /target:winexe /platform:anycpu "/out:$binary" @references $source
```
