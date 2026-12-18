## 中文

- 只在调用时发现访问令牌已过期才续期：不提前续期，也没有后台轮询或后台重试；续期失败会保留已保存的凭据，下次调用再续，不需要重新登录。
- 续期不再按「刷新令牌会轮换」处理：代理链路超时或返回 5xx 时只算一次可重试的失败，凭据保留，不必每次启动后重新登录；只有服务端明确拒绝续期时才要求重新登录。
- 续期前先取回身份令牌的验签材料，并对瞬时失败重试一次，把网络问题挡在令牌交换之前。
- 会话确实不可用时，错误码会带上真实原因（例如 `session_renewal_outcome_unknown`），不再一律显示 `session_missing`。
- 模型目录刷新改为先请求 `api.x.ai/v1/models`，失败或没有可用模型时回退到 `cli-chat-proxy.grok.com/v1/models`；内置列表不再标记为权威列表，避免把预设里其他模型误判为不可用；启动时恢复出已登录账号后会自动刷新目录。
- 错误提示按类别细分：没有 HTTP 状态码的本地失败也能识别成权限拒绝、配置无效、凭据存储故障或需要重新登录，不再一律落到「未知错误」；新增「当前订阅不支持所选模型或能力」的提示。
- 修复服务端错误消息里出现 `task-`、`disk-`、`ask-`、`mask-` 这类普通单词时被误当成 `sk-` 密钥前缀、导致整条消息被清空的问题。
- 等待浏览器回调期间卸载或禁用模组，不再从登录锁的释放处抛出 `ObjectDisposedException` 掩盖真正的取消或登录错误。
- 退出登录时，撤销接口返回 `204`、空白响应或 `{}` 也视为撤销成功，不再因为响应体不是空的就判定失败。

## English

- The access token is renewed only when a request finds it expired: no early renewal, no background polling, and no background retry. A failed renewal keeps the stored credentials, so the next request retries it without asking for a new sign-in.
- Renewal no longer assumes otherwise rotating refresh tokens: a timeout or 5xx over a proxy is treated as a retryable failure that keeps the stored credentials, so a restart no longer forces a fresh sign-in. Re-authentication is only requested when the server explicitly rejects the renewal.
- The identity token verification material is fetched before the token exchange, with one retry for transient failures, so network problems surface before the exchange is dispatched.
- When the session really is unusable, the error code now carries the underlying reason (for example `session_renewal_outcome_unknown`) instead of always reporting `session_missing`.
- Catalog refresh now asks `api.x.ai/v1/models` first and falls back to `cli-chat-proxy.grok.com/v1/models` when that call fails or returns no usable models. The built-in list is no longer marked authoritative, so preset models it does not know about are no longer reported as unavailable, and restored accounts refresh the catalog after startup.
- Error messages are classified more precisely: local failures without an HTTP status code now surface as permission denied, invalid configuration, credential storage failure, or sign-in required instead of falling through to an unknown error, and a new message covers models the subscription does not support.
- Server error messages containing ordinary words such as `task-`, `disk-`, `ask-`, and `mask-` are no longer mistaken for the `sk-` token prefix, which used to clear the whole message.
- Removing or disabling the mod while the browser callback is pending no longer throws `ObjectDisposedException` from releasing the sign-in lock over the real cancellation or sign-in error.
- Signing out now treats a `204`, a blank body, or `{}` from the revocation endpoint as success, instead of failing because the body is not empty.
