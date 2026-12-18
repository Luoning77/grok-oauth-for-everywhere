# Grok OAuth (`luoning.grok-oauth`)

用 SuperGrok 或 X Premium+ 账号登录，在 Everywhere 的助手里直接消耗订阅额度，不必再另外准备 `XAI_API_KEY`。

> **⚠️ 个人项目，与 xAI 和 Everywhere 官方都没有关系。** 登录复用的是 Grok CLI 的公开 OAuth 客户端，xAI 随时可能改动它，模组也可能随之失效。用之前请先读完文末的「风险说明」。

## 开始使用

1. **启用模组**：在**模组**页面找到 Grok OAuth，打开开关。
2. **登录账号**：进入 **设置 > 模组 > Grok OAuth**，在「Grok 账号」里点登录，浏览器会跳到 xAI 的授权页，同意后自动回到 Everywhere。
3. **选择账号**：在助手的**认证方式**里选 **Grok（SuperGrok）**，模型下拉框会列出这个账号可用的 Grok 模型。

## 更新

模组本身不联网检查更新。通过自建源安装的，在**模组**页面直接升级；用 zip 安装的，到 <https://github.com/Luoning77/grok-oauth-for-everywhere/releases> 下载新的 `luoning.grok-oauth-*.zip`，在**模组**页面导入，宿主提示已存在同 id 的模组时先移除旧版再导入。

## 接口配置

在助手的模型设置里填：

- 协议：**OpenAI (Responses API)**，**OpenAI (Chat Completions)** 也能用。
- 接口地址：`https://api.x.ai/v1`

如果 `api.x.ai` 对这个套餐返回 402 或 403，把地址改成 `https://cli-chat-proxy.grok.com/v1` 再试。除这两个地址以外，令牌不会随请求发出。

## 多账号

「Grok 账号」里可以同时存多个账号，在助手的认证方式里随时切换、重新授权或退出。退出时会先请 xAI 撤销 refresh token，撤销请求失败会重试；本地令牌确认清除之后，账号才从列表里移除。

## 安全边界

- **令牌存放**：放在宿主分配给这个模组的加密存储里，不写进 `settings.json`，模组不输出日志。
- **登录方式**：浏览器 PKCE（S256）配合 `state` 校验，回调只监听本机 `127.0.0.1:56121`。
- **身份校验**：登录返回的身份令牌必须由 `auth.x.ai` 以 ES256 签发，用它的 JWKS 验签，并核对签发方、受众、有效期和 `nonce`。
- **令牌出口**：只附加在 `GET /v1/models`、`POST /v1/responses`、`POST /v1/chat/completions` 三条 HTTPS 请求上；带查询串或换了路径一律拒绝。
- **请求头**：助手自己配置的自定义请求头不会跟着发出。
- **错误展示**：服务端返回的错误会先过滤字符、限制长度，再显示到界面上。
- **续期**：遇到 401 时刷新一次令牌，并重放这一次请求；网络失败只会延后重试，不会因此把账号判成需要重新登录。

## 常见问题

- **点了登录，浏览器没打开**：`56121` 端口可能被别的程序占着，关掉占用者再试；本机回环被防火墙拦截时也会这样。
- **提示当前订阅无法访问这个接口**：套餐不被 `api.x.ai` 接受，换成 `cli-chat-proxy.grok.com/v1`；仍然失败说明这个套餐不被支持，只能改用官方 API Key。
- **提示额度已用完**：订阅额度耗尽，等额度恢复，或改用 <https://console.x.ai> 的 API Key。
- **提示 `endpoint_not_allowed`**：接口地址不在允许范围内，检查是不是误填了其他域名或路径。
- **提示 `id_token_aud_mismatch`、`id_token_nonce_mismatch` 这类错误码**：身份令牌校验没通过。把错误码和版本号一起反馈到仓库 Issues，方便对照排查。
- **提示 `session_renewal_outcome_unknown`**：上一次续期没拿到确定结果，这个账号的本地凭据已被作废，重新登录一次即可恢复。
- **模型列表是空的**：`api.x.ai` 与 `cli-chat-proxy.grok.com` 的 `v1/models` 都拉取失败时会退回内置列表，默认 `grok-4.7`，可以稍后重新刷新。

## ⚠️ 风险说明

### 不是官方提供的登录方式

- 模组由个人开发和维护，与 xAI（SpaceX Super Intelligence）、Everywhere（Sylinko）都没有隶属、合作或背书关系，Grok、xAI 等名称归各自所有者。
- xAI 目前只公开宣布过少数几个可以用订阅登录的第三方应用：Hermes Agent、OpenClaw、OpenCode、Kilo Code、Warp。本模组不在其中，也没有得到任何授权。
- xAI 的开发者 [OAuth 应用](https://docs.grok.com/build/agents-window/security/oauth-applications)目前只对部分合作伙伴开放，个人无法注册，所以这里借的不是自己的客户端。

### 借用 Grok CLI 的客户端

- 登录使用 Grok CLI 公开的 OAuth 客户端（client id `b1a00492-073a-47ea-816f-4c329264a828`），回调固定为 `http://127.0.0.1:56121/callback`。在 xAI 看来，这次登录来自那个客户端；端口被占用时就无法登录。
- xAI 可能更换、限制或停用这个客户端，也可能收紧套餐、额度、客户端版本的校验。届时模组会登不上或请求失败，社区里常见的是 402、403、426，这类变化不会预告，也不一定能修好。
- `cli-chat-proxy.grok.com` 是 Grok CLI 自己使用的后端地址，不在 xAI 的公开 API 文档里，可用性没有任何承诺，只作为 `api.x.ai` 被拒时的备选。

### 账号可能受影响

- 就目前查阅，xAI 的[服务条款](https://x.ai/terms-of-service)和[使用政策](https://x.ai/legal/acceptable-use-policy)都没有提到第三方 OAuth 客户端，既没有明确允许，也没有明确禁止。
- 条款明确禁止的行为包括：共享账号凭据或让其他人使用你的账号、绕过速率限制或其他保护措施、通过未经授权的自动化手段（机器人、脚本）访问服务、抓取或转售输出内容。违反者可能被限制、暂停或终止账号。
- 迄今没有找到个人正常使用被封号的可靠案例，但这不构成任何保证。xAI 有可能调整政策或检测方式，以最新条款为准。
- 建议只登录自己的账号，不共享账号和令牌，不做无人值守的批量调用；重要账号、生产环境或商业用途请改用官方 API Key（<https://console.x.ai>）。

### 免责

- 本模组依 AGPL-3.0（第 15、16 条）按「现状」提供，不附带任何担保。在适用法律允许的范围内，因使用本模组导致的账号限制或封禁、额度损失、数据外泄、服务中断等后果，作者不承担责任。
- 对话内容会发送给 xAI，同样受 xAI 的条款与隐私政策约束。
- 模组和 Everywhere 在同一个进程里运行，没有额外沙箱。请只安装你信任的模组。

## 更多

- 源码、更新日志和 Issues：<https://github.com/Luoning77/grok-oauth-for-everywhere>
- 许可：AGPL-3.0
