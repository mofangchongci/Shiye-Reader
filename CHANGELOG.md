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
