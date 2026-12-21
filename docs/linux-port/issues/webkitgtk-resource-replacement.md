# WebKitGTK：缺少「同一 URL 内替换响应体」的能力

> 用途：可直接粘贴到 <https://bugs.webkit.org> 的正文（Product: WebKit, Component: WebKitGTK）。
> 记录时点：2026-12-07；**2026-12-21 更新**（补记脚本消息桥的适用范围）。
> 证据等级标注：**本机实测** / **上游源码已读**。

## 摘要

WebKitGTK 没有办法在**保持请求 URL 不变**的前提下，由嵌入方提供某个 `https://` 资源的响应体。
`WebKitURISchemeRequest` 只对通过 `webkit_web_context_register_uri_scheme()` 注册的自定义 scheme 生效，
`WebKitWebView::send-request` 在 WebKit2 中已移除，`webkit_web_resource_get_data()` 只能读取已完成加载的资源。
结果是：任何“把线上站点的一部分资源换成本地副本、其余照常走网络”的嵌入场景，如果不改变请求 URL，嵌入方就拿不到响应提交点；若把导航改写到本地回环地址，页面 Origin 又会变化，依赖同源状态的页面（Cookie、Referer、CORS、安全上下文）随之失效。

## 对照：其它嵌入实现提供了这个能力

- WebView2（Windows）：`CoreWebView2.AddWebResourceRequestedFilter()` + `WebResourceRequested` 事件，
  处理器里可以 `args.Response = environment.CreateWebResourceResponse(stream, 200, "OK", headers)`，
  **URL 保持不变**，未设置响应的请求则照常走网络。
- 应用场景：桌面启动器把 Web 打包资源（登录页、公告页）从本地文件供给，同时让页面继续以线上 Origin 调用 API。
  WebView2 上这是官方做法（`SetVirtualHostNameToFolderMapping` 的同族能力）；WebKitGTK 上无法等价实现。

## 最小复现

1. 嵌入 WebKitGTK，导航到 `https://example.com/index.html`，希望在保持该 URL 的前提下由嵌入方提供本地 HTML。
2. 由于没有已存在 scheme 的响应替换钩子，只能把请求改写到回环地址
   （`http://example.com.localhost:<port>/index.html`），页面的 Origin 因此变成回环地址。
3. 页面里的 `https://example.com/api` 请求（例如 `fetch("https://example.com/api")`）现在是跨源请求：
   - 真实主机的 Cookie 不会按原 Origin 附带；
   - `Referer`/`Origin` 变成回环名，服务端风控可能拒绝；
   - 页面从 `https` 掉到 `http`，不再是安全上下文，`crypto.subtle` 等 API 不可用；
   - 若页面是通过 HTTPS 加载的，WebKitGTK 还会把 `https → http://回环` 的 `fetch` 当作混合内容拦截（**本机实测**，`*.localhost` 和 `127.0.0.1` 均被拦）。

## 期望

提供与 WebView2 `WebResourceRequested` 等价的 API，任选其一即可：

- `WebKitWebContext` / `WebKitNetworkSession` 级别的响应替换回调：
  请求进来时允许嵌入方返回 `(status, headers, body)`，**URL 与 Origin 保持不变**；
- 或者允许嵌入方为**已存在的 scheme（含 `https`）**注册内容处理器，并把该 scheme 的 Origin 语义保留给页面。

补充说明：现有 workaround 都不是等价物。
自定义 scheme 会改变 Origin；本地 HTTPS 服务需要修改系统 DNS 才能让真实主机名指向 127.0.0.1，
并对 `hyp-api.mihoyo.com` 这类站点出示伪造证书，既不可分发也不被风控接受。

## 我们目前的做法（仅供说明影响面）

- **顶层导航**：用回环 `HttpListener` + 主机名承载原站点（`<host>.localhost`）供给本地资源，未命中过滤器的请求透传；为回环响应补 `Access-Control-Allow-Origin`/`Allow-Credentials` 等头并改写必要的 `Origin`/`Referer`。这能救回不依赖 Cookie 的页面（整站反代），但救不回依赖同源状态的 SPA。
- **页面内 `fetch` 子资源**（2026-12-20 起）：用 WebKit 的用户脚本在 document-start 截获命中过滤器的 `fetch`，经 `webkit.messageHandlers` 发给宿主，宿主调用同一套资源处理器，再把 status/headers/body 通过注入函数回写为 `Response`。这绕开了混合内容/CORS，适合“页面继续用原 URL 的 API、宿主只替换特定请求”的场景；**它不替换顶层文档的响应，也不改变页面的 Origin**。在途实现里 XHR 请求尚未桥接。
- **仍受限的场景**：需要“线上 URL + 本地/代理 HTML + 同源同 Cookie SPA”的登录页。按当前 WebKitGTK 能力，这类 SPA 仍只能改为不嵌入 Web、用原生 HTTP 客户端访问接口。
