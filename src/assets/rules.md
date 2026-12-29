# 拾页书源说明

内置 703 条规则记录。多源搜索只查询启用、具备搜索入口且通过初步筛选的站点，同域名优先选一条。站点可能关闭或改版。仅对可信来源执行脚本。

搜索地址用 {{key}} 表示搜索词，用 {{page}} 表示页码。可在 URL 后用逗号追加 JSON 请求选项，示例为 {"method":"POST","body":"q={{key}}","charset":"UTF-8"}。

常用提取规则
class.book@a.0@text    第一条链接的文字
class.book@a.0@href    第一条链接的地址
#content@html         正文 HTML
//a/@href             XPath 属性
$.data[*]             JSONPath 数组
a@text##作者：         正则清理

书源管理支持导入、编辑、导出和本地调试。导入前请先导出已有配置。复杂登录、部分 JavaScript 接口及依赖动态页面的规则可能无法工作。
