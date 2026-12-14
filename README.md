# 滚动书签 · Windows v2

## 使用方法

1. 解压后运行 `ScrollBookmark.exe`。屏幕右上角会出现一个可移动的小窗口。
2. 切到一段可以滚动的聊天，点「标记位置」。工具会自动查找主阅读区，等待浮窗显示「已标记」即可。
3. 照常追问。看完新回复后，在同一个窗口、同一条聊天里点「返回位置」。
4. 如果系统允许注册快捷键，也可以按 **Ctrl + Shift + F9** 标记，再按 **Ctrl + Shift + F10** 返回。每次标记会更新上一个位置。关闭小窗口即可退出。

## 适用范围

工具通过 Windows UI Automation 查找前台窗口中可滚动的主阅读区。它保存距正文顶端的距离，再用新的内容高度算出滚动位置。这样，尾部加长时也可以回到原来的位置。工具只在进程内存里保留一个书签，无需管理员权限，不读取对话文本，没有网络请求，也不修改 ChatGPT 客户端。

主阅读区选取已覆盖侧栏、固定栏和嵌套小滚动区等情况。该版本保存的是滚动位置，适合在同一个窗口、同一条对话、窗口宽度基本不变的情况下使用。它无法识别同一窗口内换到另一条聊天。如果改变窗口宽度导致文字换行，或加载更早的消息并插入到正文上方，可能需要重新标记。

测试使用独立的 Windows 滚动窗口。如果浮窗持续提示找不到可标记的阅读区，请确认当前前台窗口里已经打开一条足够长、可以向上或向下滚动的聊天。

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
