# v0.1.1-beta

**[下载 Windows x64 便携版](https://github.com/mofangchongci/Shiye-Reader/releases/download/v0.1.1-beta/Shiye-Reader-v0.1.1-beta-win-x64.zip)**

- 按章节、段落和字符保存阅读位置。切换全屏、缩放窗口、调整排版和重新打开书籍时，尽量保持同一行文字的相对高度。切换到分页模式时保留该文字所在页。
- 改善连续阅读的鼠标拖动。按住空白处左键或在任意位置按住中键，快速拖动松手后自然减速，停住再松手可精确定位。左键拖动正文仍可选字。
- 保留原书架、进度和笔记。旧版仅保存了滚动距离，首次打开旧进度时会沿用这一信息。

退出旧版后，将解压得到的 ReaderWin.exe 放回原目录，保留旁边的「我的数据」文件夹。程序未签名，建议更新前备份数据。公开版内置书源未变，未逐站验证可用性。

# v0.1.0-beta

首个 Windows x64 便携测试版，支持 Windows 10 2004 及以上版本和 Windows 11。

**[下载 Windows x64 便携版](https://github.com/mofangchongci/Shiye-Reader/releases/download/v0.1.0-beta/Shiye-Reader-v0.1.0-beta-win-x64.zip)**，解压后运行 `ReaderWin.exe`，无需单独安装 .NET。请不要下载自动生成的 Source code 包来运行软件。

- 支持 TXT、EPUB 文字阅读以及 703 条内置书源记录。8 条记录因公开版敏感字段清理而停用，未逐站验证可用性。
- 支持七种阅读模式、动态页码、跨章选字、批注、字体与纸张预览。
- 支持进度恢复、本地备份，以及自定义 WebDAV 进度同步。
- 程序未签名。首次启动需可写目录。请勿在 Issues 中提交个人数据库或凭据。

部分动态网页需要 WebView2，朗读使用系统语音。

## 校验

~~~powershell
Get-FileHash ./Shiye-Reader-v0.1.0-beta-win-x64.zip -Algorithm SHA256
~~~

请核对同一发布页面提供的 SHA256SUMS.txt。
