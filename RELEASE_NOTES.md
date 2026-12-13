## 中文

- 首个版本：通过 xAI OAuth（`auth.x.ai`）登录 SuperGrok 或 X Premium+ 账号，在 Everywhere 中直接使用订阅额度，无需单独的 `XAI_API_KEY`。
- 支持浏览器 PKCE 授权、令牌加密存储与自动续期、多账号管理，以及登录后从 `api.x.ai/v1/models` 拉取的模型目录。
- 助手协议支持 OpenAI 与 OpenAI Responses，默认端点 `https://api.x.ai/v1`；订阅返回 402 或 403 时可改用 `https://cli-chat-proxy.grok.com/v1`。

## English

- First release: sign in with a SuperGrok or X Premium+ account via xAI OAuth (`auth.x.ai`) and use that subscription quota in Everywhere without a separate `XAI_API_KEY`.
- Includes browser PKCE authorization, encrypted token storage with automatic renewal, multi-account management, and a model catalog fetched from `api.x.ai/v1/models` after sign-in.
- Assistants may use either the OpenAI or OpenAI Responses schema against `https://api.x.ai/v1`; switch to `https://cli-chat-proxy.grok.com/v1` when the plan returns 402 or 403.
