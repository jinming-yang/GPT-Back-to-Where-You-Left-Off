# GPT-返回上一次的地方

**GPT Back to Where You Left Off**


一个 Windows 桌面小工具，用来记住 ChatGPT 长对话里的阅读位置。追问、往上翻旧消息、往下查看后续内容，或临时切到别处查资料前，都可以先做个标记，回来时一键跳回刚才读到的地方。

## 下载

下载 [GPT-Back-to-Where-You-Left-Off-v2-Windows.zip](./GPT-Back-to-Where-You-Left-Off-v2-Windows.zip)，解压后运行其中的 `ScrollBookmark.exe`。屏幕右上角会出现一个可拖动的浮窗。

## 使用方法

1. 打开一条能上下滚动的对话，读到想记住的位置后，点击浮窗里的「标记位置」，或按 **Ctrl + Shift + F9**。
2. 看到「已标记」后，就可以继续追问、上下翻阅，或去别处查资料。想接着读时，回到标记时的窗口和对话，点击「返回位置」，或按 **Ctrl + Shift + F10**。
3. 每次标记都会覆盖上一个位置。快捷键不可用时可以用浮窗按钮，关闭浮窗即可退出。

## 适用范围

- 适用于 Windows。ChatGPT 网页版、桌面版，以及 Chat、Work、Codex 中的阅读区，只要当前窗口向 Windows 提供可用的竖向滚动控制，就可以尝试。实际兼容性取决于客户端和页面。
- 如果提示找不到可标记的阅读区，先切回对话正文，确认它能上下滚动。也可以把鼠标放在正文上，按快捷键重新标记。
- 工具记录的是滚动位置。切换对话、缩放或改变窗口宽度、在正文上方加载更早的消息，都可能影响返回的位置。遇到这些情况请重新标记。
- 书签只保存在程序运行时的内存中。程序无需管理员权限，不发送网络请求，也不读取对话文本。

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
