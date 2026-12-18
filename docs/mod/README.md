# Grok OAuth (`luoning.grok-oauth`)

Sign in with a SuperGrok or X Premium+ account and use that subscription quota inside Everywhere's assistants, without preparing a separate `XAI_API_KEY`.

> **⚠️ A personal project with no ties to xAI or Everywhere.** Sign-in reuses the public Grok CLI OAuth client, which xAI may change at any time, and the mod may stop working with it. Read the "Risk notice" at the end before you use it.

## Getting started

1. **Enable the mod**: find Grok OAuth on the **Mods** page and switch it on.
2. **Sign in**: open **Settings > Mods > Grok OAuth**, click sign in under "Grok accounts", and approve the xAI authorization page that opens in your browser.
3. **Pick the account**: choose **Grok (SuperGrok)** in an assistant's **Authentication** selector. The model list then shows the Grok models available to that account.

## Updates

The mod itself never contacts anything to check for updates. Installs made through the self-hosted source upgrade from the **Mods** page; for a zip install, download the new `luoning.grok-oauth-*.zip` from <https://github.com/Luoning77/grok-oauth-for-everywhere/releases> and import it on the **Mods** page, removing the old version first if the host reports that a mod with the same id already exists.

## Endpoint settings

Fill these in the assistant's model settings:

- Schema: **OpenAI (Responses API)**. **OpenAI (Chat Completions)** works as well.
- Endpoint: `https://api.x.ai/v1`

If `api.x.ai` answers 402 or 403 for your plan, change the endpoint to `https://cli-chat-proxy.grok.com/v1` and retry. Tokens are never attached to any other host.

## Multiple accounts

"Grok accounts" can hold several accounts at once: switch, reauthorize, or sign out from the assistant's authentication selector. Signing out asks xAI to revoke the refresh token first and retries if that call fails; the account is dropped from the list only after its local tokens are confirmed gone.

## Security boundaries

- **Token storage**: tokens live in the encrypted store the host provides to this mod. They are not written to `settings.json`, and the mod writes no logs.
- **Sign-in**: browser PKCE (S256) with a `state` check; the callback listens only on local `127.0.0.1:56121`.
- **Identity checks**: the ID token must be signed by `auth.x.ai` with ES256. Its signature is verified against that host's JWKS, and the issuer, audience, expiry, and `nonce` are all checked.
- **Token egress**: a token is attached only to `GET /v1/models`, `POST /v1/responses`, and `POST /v1/chat/completions` over HTTPS. A query string or any other path is rejected.
- **Headers**: custom request headers configured on the assistant are not sent along.
- **Error display**: errors coming back from the server are character-filtered and length-capped before they reach the UI.
- **Refresh**: a 401 refreshes the token once and replays that single request; a renewal that fails on the network is retried later and does not mark the account as needing a sign-in.

## Troubleshooting

- **Nothing opened in the browser**: port `56121` may be taken by another program; close it and retry. A firewall blocking local loopback has the same effect.
- **"This subscription cannot access the endpoint"**: `api.x.ai` does not accept the plan. Switch to `cli-chat-proxy.grok.com/v1`; if that still fails, the plan is not supported and an official API key is the way to go.
- **"Usage limit reached"**: the subscription quota is exhausted. Wait for it to reset, or move to an API key from <https://console.x.ai>.
- **`endpoint_not_allowed`**: the endpoint is outside the allowed set. Check for a wrong host or path.
- **Codes such as `id_token_aud_mismatch` or `id_token_nonce_mismatch`**: an ID token check did not pass. Report the code together with the mod version in the repository issues.
- **`session_renewal_outcome_unknown`**: the last renewal ended without a confirmed result and the stored credential for that account was retired. Signing in once more restores it.
- **Empty model list**: fetching `v1/models` from both `api.x.ai` and `cli-chat-proxy.grok.com` failed and the built-in list took over, defaulting to `grok-4.7`. Refresh again later.

## ⚠️ Risk notice

### Not an official sign-in path

- The mod is built and maintained by an individual. It is not affiliated with, partnered with, or endorsed by xAI (SpaceX Super Intelligence) or Everywhere (Sylinko), and names such as Grok and xAI belong to their owners.
- xAI has publicly announced only a few third-party apps that may sign in with a subscription: Hermes Agent, OpenClaw, OpenCode, Kilo Code, and Warp. This mod is not one of them and holds no authorization.
- xAI's developer [OAuth applications](https://docs.grok.com/build/agents-window/security/oauth-applications) are open only to selected partners, and individuals cannot register one. That is why this mod borrows an existing client instead of owning one.

### Borrowed Grok CLI client

- Sign-in uses the public Grok CLI OAuth client (client id `b1a00492-073a-47ea-816f-4c329264a828`) with a fixed callback at `http://127.0.0.1:56121/callback`. From xAI's side, the login comes from that client, and sign-in fails while the port is occupied.
- xAI may replace, restrict, or disable that client, or tighten plan, quota, and client-version checks. The mod would then fail to sign in or to call the API; 402, 403, and 426 are the errors commonly reported. Such changes are not announced and cannot always be worked around.
- `cli-chat-proxy.grok.com` is the backend host Grok CLI itself uses. It is absent from xAI's public API documentation, carries no availability commitment, and is only a fallback for when `api.x.ai` rejects the plan.

### Accounts may be affected

- As far as this project could check, xAI's [Terms of Service](https://x.ai/terms-of-service) and [Acceptable Use Policy](https://x.ai/legal/acceptable-use-policy) do not mention third-party OAuth clients at all. They neither allow nor forbid them explicitly.
- The terms do prohibit sharing credentials or letting others use your account, bypassing rate limits or other safeguards, reaching the service through unauthorized automation such as bots and scripts, and scraping or reselling output. Violations may lead to a limited, suspended, or terminated account.
- No reliable case of an account being banned for ordinary personal use was found, but that is no guarantee. xAI can change its policies or detection at any time, and the latest terms govern.
- Recommended: sign in with your own account only, never share the account or its tokens, avoid unattended bulk calls, and use an official API key from <https://console.x.ai> for important accounts, production, or commercial work.

### Disclaimer

- The mod is provided "as is" under AGPL-3.0 (sections 15 and 16), without warranty of any kind. To the extent permitted by law, the author is not liable for account limits or bans, lost quota, data exposure, service interruption, or other consequences of using it.
- Your conversations are sent to xAI and are subject to its terms and privacy policy.
- The mod runs in the same process as Everywhere with no extra sandbox. Install only mods you trust.

## More

- Source, changelog, and issues: <https://github.com/Luoning77/grok-oauth-for-everywhere>
- License: AGPL-3.0
