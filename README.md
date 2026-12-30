<p align="center"><img src="docs/images/icon.png" alt="拾页" width="92"></p>
<h1 align="center">拾页 · Shiye Reader</h1>
<p align="center">Windows 桌面阅读器 · 连续跨章 · 双栏排版 · 多源搜索</p>

<p align="center"><a href="https://github.com/mofangchongci/Shiye-Reader/releases/download/v0.1.1-beta/Shiye-Reader-v0.1.1-beta-win-x64.zip"><strong>下载 Windows x64 便携版</strong></a> · <a href="https://github.com/mofangchongci/Shiye-Reader/releases/tag/v0.1.1-beta">版本说明与校验值</a></p>

![阅读界面](docs/images/reader.png)

拾页是一款用 C#、WPF 和 SQLite 编写的中文桌面阅读器。把本地 TXT、EPUB 放进书架，或者输入书名并行搜索多个站点。阅读进度、笔记和已缓存的章节保存在本机。

## 开始使用

1. 请下载上方的 **Windows x64 便携版**，将 ZIP 完整解压到有写入权限的文件夹。GitHub 自动生成的 Source code 压缩包仅包含源码。
2. 打开 ReaderWin.exe。自包含版自带 .NET 运行时。部分动态网页需要 WebView2，朗读使用系统语音。
3. 点击「导入图书」或「全网搜书」。双击封面开始阅读。底栏可切换模式和跳页，右上角「排版」提供字体、纸张与翻页设置。

适用环境为 Windows 10 版本 2004 或更新的 x64 系统及 Windows 11 x64。当前为未签名的测试版。更新前请备份「我的数据」，不要用空目录覆盖旧数据。

## 阅读与批注

| 功能 | 使用方法 |
| --- | --- |
| 连续阅读 | 上下滚动自动衔接相邻章节。按 A 自动滚屏，按 R 重试预载 |
| 分页阅读 | 切换上下翻页、左右滑动、覆盖、仿真、双栏或无动画。按 F11 全屏 |
| 选字 | 在文字上按住左键拖选，支持跨段、跨章、复制、划线和笔记 |
| 拖动 | 左键拖动空白区域，或用中键拖动任意位置 |
| 个性排版 | 悬停预览字体和纸张，调整字重、行距、版心和缩进 |
| 数据 | 本地备份和还原，支持手动 WebDAV 同步进度与书签 |

![双栏阅读](docs/images/spread.png)

[完整快捷键与操作](docs/阅读操作.md) · [选字截图](docs/images/selection.png) · [字体预览](docs/images/fonts.png)

## 书源

**内置 703 条书源记录**，首次启动无需另行导入。公开版已清理敏感字段，其中 8 条依赖这些字段的记录默认停用。记录数不等于可用网站数，部分地址重复、失效或需要登录。只在可信且允许使用的站点上搜索。

多源搜索按域名去重，每批最多 48 个站点，最多 16 路并发。结果陆续显示，点书名旁的数字选择来源。也可以仅搜索指定站点。书源管理支持导入、导出、调试和编辑。规则在构建时嵌入程序，仓库中可查看其[源数据](src/assets/bookSource.json)。

支持常见的 HTML、XPath、JSONPath 和部分 JavaScript 规则。特殊登录、复杂脚本、漫画版式、加密电子书和安卓备份不在当前兼容范围内。EPUB 主要提取文字。站点响应较慢时跨章可能需要等待。

## 构建与测试

在 Windows x64 安装 .NET 8 SDK 和 PowerShell 7。在项目根目录运行以下命令。

~~~powershell
./build.ps1
~~~

脚本按锁文件恢复依赖，构建自包含 EXE，在隔离目录运行离线测试，并将 ZIP 和 SHA-256 校验文件写入 dist。测试使用示例书籍、模拟网页和本机回环 HTTP 服务，不读取个人书架。GitHub Actions 工作流生成构建产物，不会自动对外发布。

## 许可与反馈

源码采用 [GPL-3.0-only](LICENSE)。第三方依赖和内置资源见[来源与许可说明](THIRD_PARTY.md)。[隐私说明](PRIVACY.md)列出了搜索、书源脚本和同步产生的网络请求。报告问题时请附上系统版本、复现步骤和已脱敏的错误信息，勿上传阅读数据库或登录凭据。
