# Grok OAuth (`luoning.grok-oauth`)

> **⚠️ Unofficial project. Please read the "Risk notice" at the end before use.**
> This mod is not affiliated with or endorsed by xAI (SpaceX Super Intelligence) or Everywhere (Sylinko). It reuses the public Grok CLI OAuth client, which xAI can change or disable at any time, breaking the mod. xAI has made no public statement about this kind of use, so account safety cannot be guaranteed. Use at your own risk, and use an official API key for important accounts or production and commercial use.

Sign in with a SuperGrok or X Premium+ account through xAI OAuth and use that subscription quota inside Everywhere, without a separate `XAI_API_KEY`.

## Key features

- Browser PKCE (S256) with a `state` check. ID tokens must use ES256, and their signature and claims are checked against `https://auth.x.ai/.well-known/jwks.json`.
- Tokens stay in the encrypted store the host keeps for this mod (`grok-oauth`), and are never written to `settings.json`.
- Sign in, switch, reauthorize, and sign out of multiple accounts from Mod Settings or any assistant's **Authentication** selector. Signing out retries revocation of the refresh token.
- A `401 Unauthorized` response refreshes the token once and replays that request.
- After sign-in, the account's model catalog is synced, with a built-in list as the fallback.
- Access tokens are sent only to the allowed HTTPS routes on `api.x.ai` and `cli-chat-proxy.grok.com`. Assistant custom headers are not sent, and server errors are filtered before display.

## Configuration

1. Enable this mod on the **Mods** page.
2. Open **Settings > Mods > Grok OAuth**, or pick **Grok (SuperGrok)** in an assistant's **Authentication** selector and sign in.

Set the schema to **OpenAI (Responses API)** and the endpoint to `https://api.x.ai/v1`. Change the endpoint to `https://cli-chat-proxy.grok.com/v1` only when `api.x.ai` returns 402 or 403. **OpenAI (Chat Completions)** works as well.

## ⚠️ Risk notice

By using this mod you acknowledge and accept the risks below.

### Unofficial project

- This mod is developed by an individual. It is not affiliated with, partnered with, or endorsed by xAI / SpaceX Super Intelligence (SpaceXSI) or Everywhere / Sylinko. Names such as Grok and xAI belong to their respective owners.
- The third-party apps xAI has publicly announced can sign in with a SuperGrok / X Premium subscription are currently Hermes Agent, OpenClaw, OpenCode, Kilo Code, and Warp (see announcements such as [OpenCode](https://grok.com/news/grok-opencode), [Kilo Code](https://grok.com/news/grok-kilocode), and [Warp](https://grok.com/news/grok-warp)). This mod is not one of them.
- xAI's developer [OAuth applications](https://docs.grok.com/build/agents-window/security/oauth-applications) are currently open only to some partners. Individual developers cannot register their own, so this mod does not have an OAuth client of its own.

### Reuse of the Grok CLI client

- Sign-in uses the public Grok CLI OAuth client (client id `b1a00492-073a-47ea-816f-4c329264a828`), with the callback fixed at `http://127.0.0.1:56121/callback`. From xAI's point of view, the login comes from that client. If another program is using the fixed port, sign-in cannot proceed.
- xAI may change, restrict, or disable that client at any time, or tighten checks on plan, quota, or client version. The mod would then fail to sign in or to call the API. 402, 403, and 426 are the errors commonly reported in the community. Those changes are not announced and cannot always be fixed.
- `cli-chat-proxy.grok.com` is the backend host used by Grok CLI. It is not an API in xAI's public documentation, and there is no commitment about its behavior or availability. Switch to it only when `api.x.ai` returns 402 or 403 for your plan.

### Account risk

- As of this writing, xAI's [Terms of Service](https://x.ai/terms-of-service) and [Acceptable Use Policy](https://x.ai/legal/acceptable-use-policy) do not mention third-party OAuth clients. They neither clearly allow nor clearly prohibit them.
- The terms do clearly prohibit: sharing account credentials or letting someone else use your account; bypassing rate limits or protective measures; accessing the service through unauthorized automation (bots, scripts); and scraping or reselling output. Accounts that violate the terms may be limited, suspended, or terminated.
- No reliable report was found of an account being banned for ordinary personal use. That is not a guarantee of any kind, and xAI may change its policies or detection at any time. The latest version of the terms controls.
- Recommendation: use only your own account, and do not share the account or its tokens; do not run bulk or unattended automated calls; for an important account, production, or commercial use, use an official API key instead (<https://console.x.ai>).

### Security notes

What is in place:

- Tokens are stored in the encrypted protected storage the host provides for each mod. They are not written to `settings.json`, and the mod code does not write logs.
- Sign-in uses browser PKCE (S256) plus `state`. The callback listens only on local `127.0.0.1`.
- Tokens are sent only over HTTPS (port 443) to `api.x.ai` and `cli-chat-proxy.grok.com`. Sign-in, refresh, and revocation talk only to `auth.x.ai`. The mod does not contact other addresses, and the source can be audited.
- An access token is attached only to these three requests: `GET /v1/models`, `POST /v1/responses`, and `POST /v1/chat/completions`. The path is normalized first. Requests with a query string or any other path are rejected. Custom request headers configured on the assistant are not sent.
- ID tokens are checked for issuer `https://auth.x.ai`, algorithm ES256 only, and a P-256 signature against `https://auth.x.ai/.well-known/jwks.json`. Expiry is checked, and the audience must contain client `b1a00492-073a-47ea-816f-4c329264a828`. Sign-in sends a random `nonce`. If the token includes a `nonce` claim, it must match.
- Sign-out reads the revocation endpoint from the OIDC discovery document, falling back to `https://auth.x.ai/oauth2/revoke`, and retries up to 3 times. The account is removed from the list only after local token deletion is confirmed.
- Error codes and messages returned by the server are character-filtered and length-capped before they are shown. Tokens are not included.
- The route allow-list, error filtering, and ID token checks are covered by automated tests.

Limitations of the current version:

- Sign-in still reuses the public Grok CLI client, and the callback port is fixed at `127.0.0.1:56121`.
- xAI has not publicly documented how ID token `aud` and `nonce` actually behave. When a check fails, the UI shows a specific error code (for example `id_token_aud_mismatch`) so it can be reported.
- The mod runs in the same process as Everywhere, with no sandbox. Install only mods you trust.

### Disclaimer

- This mod is provided "as is" under AGPL-3.0 (sections 15 and 16), without warranty of any kind. To the extent permitted by applicable law, the author is not liable for account limits or bans, lost quota, data exposure, service interruption, or other consequences of using this mod.
- Your conversations are sent to xAI and are subject to its terms and privacy policy.
