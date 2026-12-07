# WebKitGTK：缺少「同一 URL 内替换响应体」的能力

> 用途：可直接粘贴到 <https://bugs.webkit.org> 的正文（Product: WebKit, Component: WebKitGTK）。
> 记录时点：2026-12-07。证据等级标注：**本机实测** / **上游源码已读**。

## 摘要

WebKitGTK 没有办法在**保持请求 URL 不变**的前提下，由嵌入方提供某个 `https://` 资源的响应体。
`WebKitURISchemeRequest` 只对通过 `webkit_web_context_register_uri_scheme()` 注册的自定义 scheme 生效，
`WebKitWebView::send-request` 在 WebKit2 中已移除，`webkit_web_resource_get_data()` 只能读取已完成加载的资源。
结果是：任何“把线上站点的一部分资源换成本地副本、其余照常走网络”的嵌入场景，都必须先改变请求的 URL/来源（例如改写到本地回环地址），
而一旦改变来源，页面自身的同源请求（Cookie、Referer、CORS、安全上下文）全部错位，这类页面基本不可用。

## 对照：其它嵌入实现提供了这个能力

- WebView2（Windows）：`CoreWebView2.AddWebResourceRequestedFilter()` + `WebResourceRequested` 事件，
  处理器里可以 `args.Response = environment.CreateWebResourceResponse(stream, 200, "OK", headers)`，
  **URL 保持不变**，未设置响应的请求则照常走网络。
- 应用场景：桌面启动器把 Web 打包资源（登录页、公告页）从本地文件供给，同时让页面继续以线上 Origin 调用 API。
  WebView2 上这是官方推荐做法（`SetVirtualHostNameToFolderMapping` 的同族能力）；WebKitGTK 上无法等价实现。

## 最小复现

1. 嵌入 WebKitGTK，导航到 `https://example.com/index.html`，并用 `WebResourceRequested` 的等价手段
   为该 URL 提供本地 HTML（假设本地 HTML 里执行 `fetch("https://example.com/api")`）。
2. 由于 WebKitGTK 只能把请求改写到回环地址（`http://example.com.localhost:<port>/index.html`）才能供给本地内容，
   页面的 Origin 变成回环地址。
3. 页面里的 `fetch("https://example.com/api")` 现在是跨源请求：
   - 真实主机的 Cookie 不会被附带；
   - `Referer`/`Origin` 变成回环名，服务端风控拒绝；
   - 页面从 `https` 掉到 `http`，不再是安全上下文，`crypto.subtle` 等 API 不可用。

在 WebView2 上第 2 步不需要改写 URL，因此第 3 步不会发生。

## 期望

提供与 WebView2 `WebResourceRequested` 等价的 API，任选其一即可：

- `WebKitWebContext` / `WebKitNetworkSession` 级别的响应替换回调：
  请求进来时允许嵌入方返回 `(status, headers, body)`，**URL 与 Origin 保持不变**；
- 或者允许嵌入方为**已存在的 scheme（含 `https`）**注册内容处理器，并把该 scheme 的 origin 语义保留给页面。

补充说明：现有 workaround 都不是等价物。
自定义 scheme 会改变 Origin；本地 HTTPS 服务需要修改系统 DNS 才能让真实主机名指向 127.0.0.1，
并对 `hyp-api.mihoyo.com` 这类站点出示伪造证书，既不可分发也不被风控接受。

## 我们目前的做法（仅供说明影响面）

- 用回环 `HttpListener` + 主机名承载原站点（`<host>.localhost`）供给本地资源，未命中过滤器的请求透传；
- 为回环响应补 `Access-Control-Allow-Origin`/`Allow-Credentials`，并在转发时剔除/改写 `Origin`、`Referer`。
  这能救回一部分不依赖 Cookie 的页面（整站反代），但救不回依赖同源状态的 SPA（登录页）。
- 结论：该场景在 WebKitGTK 上只能改为「不嵌入 Web，改用原生 HTTP 客户端重写业务」，成本远高于其它平台。
