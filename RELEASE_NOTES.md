## 中文

- 令牌只会附加到 `api.x.ai` 与 `cli-chat-proxy.grok.com` 上三条 HTTPS 请求（`/v1/models`、`/v1/responses`、`/v1/chat/completions`），路径先规范化，带查询串或其他路径的请求直接拒绝。
- 身份令牌改为按 ES256 验签，并核对签发方、受众、有效期与 `nonce`；任一项不通过都会给出具体错误码，例如 `id_token_aud_mismatch`。
- 退出登录时先从 OIDC 发现文档取撤销地址，失败则回退，最多重试 3 次；本地令牌确认清除后才从账号列表移除。
- 服务端返回的错误先过滤字符并限制长度再显示，助手配置的自定义请求头不再随请求发出。
- 模组详情页改用独立的中英说明，安装后即可看到启用步骤、接口配置、安全边界与风险说明，不再是会被显示成标签的项目 README。
- 新增测试工程覆盖路由白名单、错误过滤与身份令牌校验，合并请求附可安装的测试包，工作流里的 action 升级到当前最新大版本。

## English

- Tokens are attached only to three HTTPS requests on `api.x.ai` and `cli-chat-proxy.grok.com` (`/v1/models`, `/v1/responses`, `/v1/chat/completions`). Paths are normalized, and queries or any other path are rejected.
- ID tokens are now signature-checked with ES256, together with the issuer, audience, expiry, and `nonce`. A failed check reports a specific code such as `id_token_aud_mismatch`.
- Sign-out resolves the revocation endpoint from the OIDC discovery document, falls back when needed, and retries up to three times. The account is removed only after local tokens are confirmed deleted.
- Server errors are character-filtered and length-capped before display, and custom request headers configured on the assistant are no longer sent.
- The mod details page ships its own English and Simplified Chinese guide covering setup, endpoint settings, security boundaries, and the risk notice, instead of the HTML GitHub README.
- A new test project covers the route allow-list, error filtering, and ID token validation, pull requests get an installable test package, and the workflow actions are upgraded to their current majors.
