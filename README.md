<p align="center">
  <img src="Assets/Icon.svg" width="110" alt="Grok OAuth" />
</p>

<h1 align="center">Grok OAuth</h1>

<p align="center">Everywhere 的 Grok 登录模组：用 SuperGrok 或 X Premium+ 账号通过 xAI OAuth 登录，在 Everywhere 里直接消耗订阅额度，不需要单独的 <code>XAI_API_KEY</code>。</p>

<p align="center">登录后可在助手的「认证方式」里选中 Grok，支持多账号、令牌按需续期和模型目录同步；令牌只存放在模组自己的加密存储中，不写入 <code>settings.json</code>。</p>

<p align="center">
  <a href="https://github.com/Luoning77/grok-oauth-for-everywhere/releases/latest"><img src="https://img.shields.io/github/v/release/Luoning77/grok-oauth-for-everywhere?label=release" alt="Release" /></a>
  <img src="https://img.shields.io/badge/license-AGPL--3.0-blue" alt="License: AGPL-3.0" />
  <img src="https://img.shields.io/badge/host-Everywhere-3D8EEA" alt="Host: Everywhere" />
  <img src="https://img.shields.io/badge/.NET-11-512BD4?logo=dotnet&logoColor=white" alt=".NET 11" />
</p>

<p align="center">
  <a href="https://everywhere.sylinko.com/mods/add-source?url=https%3A%2F%2Fgithub.com%2FLuoning77%2Feverywhere-mod-registry%2Freleases%2Fdownload%2Findex%2Findex.json&amp;id=luoning.mods">
    <picture>
      <source media="(prefers-color-scheme: dark)" srcset="https://everywhere.sylinko.com/badges/source.svg?theme=dark&amp;lang=zh" />
      <img alt="订阅 Everywhere 模组源" src="https://everywhere.sylinko.com/badges/source.svg?theme=light&amp;lang=zh" height="42" />
    </picture>
  </a>
  <a href="https://everywhere.sylinko.com/mods/install/luoning.grok-oauth?sourceUrl=https%3A%2F%2Fgithub.com%2FLuoning77%2Feverywhere-mod-registry%2Freleases%2Fdownload%2Findex%2Findex.json">
    <picture>
      <source media="(prefers-color-scheme: dark)" srcset="https://everywhere.sylinko.com/badges/mod.svg?theme=dark&amp;lang=zh" />
      <img alt="一键安装至 Everywhere" src="https://everywhere.sylinko.com/badges/mod.svg?theme=light&amp;lang=zh" height="42" />
    </picture>
  </a>
</p>

🌐 [English](README_EN.md) | 简体中文

> **⚠️ 非官方项目，使用前请阅读文末的「风险说明」。**
> 本模组与 xAI（SpaceX Super Intelligence）、Everywhere（Sylinko）没有任何隶属或背书关系，借用的是 Grok CLI 的公开 OAuth 客户端。xAI 可能随时修改或停用该客户端，导致模组失效；xAI 对这种用法没有公开表态，账号是否受影响无法保证。风险自负，重要账号、生产或商业用途请改用官方 API Key。

> 版本号由构建流程根据提交日期与 Git 记录自动生成，格式为 `YY.MM.<当月提交数>+<短哈希>`。发行标签形如 `v26.12.13`，对应的包名为 `luoning.grok-oauth-26.12.13.zip`。

## 📦 安装

本模组为 universal 包，面向 Everywhere 桌面端（1.0.0 及以上），Windows、macOS 与 Linux 均可加载。

**一键安装（推荐）**：点上方「一键安装至 Everywhere」徽章，客户端会自动添加自建源并装上最新版本。

**订阅模组源**：先点「订阅 Everywhere 模组源」，把 [Luoning77/everywhere-mod-registry](https://github.com/Luoning77/everywhere-mod-registry) 加进 Everywhere，之后在模组页面里自行安装与升级。

**手动安装**：预编译包由 GitHub Actions 在推送 `v*` 标签时构建并发布，前往 [Releases](https://github.com/Luoning77/grok-oauth-for-everywhere/releases) 下载最新的 `luoning.grok-oauth-*.zip`，在 Everywhere 的**模组**页面导入后启用。宿主提示已存在同 id 的模组时，先移除旧版再导入。

自建源的索引地址（已启用 ECDSA P-256 签名）：

```text
https://github.com/Luoning77/everywhere-mod-registry/releases/download/index/index.json
```

本模组不在 Everywhere 官方模组源中分发，官方源也不接受这类依赖非公开接入方式的模组。

## 🚀 快速开始

1. 在 Everywhere 的**模组**页面启用本模组。
2. 打开 **设置 > 模组 > Grok OAuth**，在「Grok 账号」里点登录；也可以直接在助手的**认证方式**里选 **Grok（SuperGrok）**。浏览器会打开 xAI 的授权页，同意后自动回到 Everywhere。
3. 在助手的模型设置里把协议设为 **OpenAI (Responses API)**，**OpenAI (Chat Completions)** 也能用；接口填 `https://api.x.ai/v1`，认证方式选 **Grok（SuperGrok）**。
4. 选择模型，默认是 `grok-4.7`。

> `api.x.ai` 对你的订阅返回 402 或 403 时，把接口改成 `https://cli-chat-proxy.grok.com/v1`。

## ✨ 特性

- **浏览器 PKCE 授权**：`S256` code challenge 配合 `state` 校验，回调由本机 `http://127.0.0.1:56121/callback` 接收。
- **加密隔离存储**：令牌存放在模组自己的受保护存储里，不写入 `settings.json`。
- **多账号管理**：可在模组设置页或任意助手的「认证方式」中登录、切换、重新授权与退出；退出时先请 xAI 撤销 refresh token，确认本地令牌已删除后才从账号列表移除。
- **按需续期**：访问令牌确实过期后，下一次请求才会续期，不提前续期，也没有后台轮询或后台重试；续期因网络问题失败时保留已保存的凭据，下次请求再试，不会因此要求重新登录。
- **模型目录**：登录后先从 `api.x.ai/v1/models` 拉取可用模型，失败或没有结果时改拉 `cli-chat-proxy.grok.com/v1/models`，两者都失败才回退到内置列表（`grok-4.7`、`grok-4.6`、`grok-4.5`、`grok-4.3`、`grok-build-0.1`）。
- **端点白名单**：令牌只会附加到 `api.x.ai` 或 `cli-chat-proxy.grok.com` 上的 `GET /v1/models`、`POST /v1/responses` 和 `POST /v1/chat/completions`（HTTPS）。
- **错误信息可定位**：会话不可用时错误码会带上真实原因（例如 `session_renewal_outcome_unknown`），不再一律显示 `session_missing`。

## 🔍 常见问题

- **点了登录，浏览器没打开**：`56121` 端口可能被别的程序占着，关掉占用者再试；本机回环被防火墙拦截时也会这样。
- **提示当前订阅无法访问这个接口**：`api.x.ai` 不接受这个套餐，换成 `https://cli-chat-proxy.grok.com/v1`；仍然失败说明该套餐不被支持，只能改用官方 API Key。
- **提示额度已用完**：订阅额度耗尽，等额度恢复，或改用 <https://console.x.ai> 的 API Key。
- **提示 `endpoint_not_allowed`**：接口地址不在允许范围内，检查是不是误填了其他域名或路径。
- **提示 `session_missing` 或 `session_` 开头的错误码**：助手绑定的账号本地没有可用会话，后缀就是真实原因。`invalid_grant`、`invalid_token` 这类表示服务端明确拒绝续期，重新登录一次即可恢复。
- **提示 `id_token_aud_mismatch`、`id_token_nonce_mismatch` 这类错误码**：身份令牌校验没通过。把错误码和版本号一起反馈到仓库 Issues，方便对照排查。
- **模型列表是空的**：两个模型接口都拉取失败时会退回内置列表，可以稍后重新刷新。

## 🔧 构建

需要 .NET 11 SDK，以及一份 Everywhere 源码或已安装的 Everywhere 作为宿主引用：

```bash
node scripts/generate-version.mjs
dotnet build -c Release -t:EverywherePack -p:EverywhereHost=<Everywhere.Core.csproj 或安装目录>
```

产物位于 `bin/Release/<tfm>/luoning.grok-oauth-<版本>.zip`。

## ⚠️ 风险说明

使用本模组即表示你已阅读并接受下列风险。

### 非官方项目

- 本模组由个人开发，与 xAI / SpaceX Super Intelligence（SpaceXSI）、Everywhere / Sylinko 均无隶属、合作或背书关系。Grok、xAI 等名称归各自所有者。
- xAI 公开宣布可用 SuperGrok / X Premium 订阅登录的第三方应用目前有 Hermes Agent、OpenClaw、OpenCode、Kilo Code 和 Warp（见 [OpenCode](https://grok.com/news/grok-opencode)、[Kilo Code](https://grok.com/news/grok-kilocode)、[Warp](https://grok.com/news/grok-warp) 等公告），本模组不在其中。
- xAI 面向开发者的 [OAuth 应用](https://docs.grok.com/build/agents-window/security/oauth-applications)目前只对部分合作伙伴开放，个人开发者无法自行注册，所以本模组没有属于自己的 OAuth 客户端。

### 借用 Grok CLI 客户端

- 登录使用 Grok CLI 公开的 OAuth 客户端（client id `b1a00492-073a-47ea-816f-4c329264a828`），回调固定为 `http://127.0.0.1:56121/callback`。在 xAI 看来，登录来自该客户端。固定端口被其他程序占用时无法登录。
- xAI 可能随时更换、限制或停用这个客户端，或收紧套餐、额度、客户端版本等校验。届时模组会无法登录或请求失败，社区里常见的报错是 402、403、426。这类变化不会有预告，也不一定能修复。
- `cli-chat-proxy.grok.com` 是 Grok CLI 使用的后端地址，不是 xAI 公开文档中的 API，行为与可用性没有任何承诺。仅当 `api.x.ai` 对你的套餐返回 402 或 403 时才建议改用。

### 账号风险

- 据查阅，xAI 的[服务条款](https://x.ai/terms-of-service)和[使用政策](https://x.ai/legal/acceptable-use-policy)没有提到第三方 OAuth 客户端，既没有明确允许，也没有明确禁止。
- 条款明确禁止：共享账号凭据或让他人使用你的账号；绕过速率限制或保护措施；通过未经授权的自动化手段（机器人、脚本）访问服务；抓取、转售输出内容。违反者的账号可能被限制、暂停或终止。
- 目前没有发现因个人正常使用而被封号的可靠案例，但这不是任何形式的保证，xAI 也可能随时调整政策或检测方式。条款以 xAI 最新版本为准。
- 建议：只使用自己的账号，不要共享账号或令牌；不要批量、无人值守地自动化调用；重要账号、生产环境或商业用途请改用官方 API Key（<https://console.x.ai>）。

### 安全说明

已做到：

- 令牌保存在宿主为每个模组提供的加密受保护存储中，不写入 `settings.json`，模组代码不输出日志。
- 登录使用浏览器 PKCE（S256）加 `state`，回调只监听本机 `127.0.0.1`。
- 令牌只会通过 HTTPS（443 端口）发送给 `api.x.ai` 与 `cli-chat-proxy.grok.com`。登录、续期和撤销只访问 `auth.x.ai`，模组不访问其他地址，源码可自行审计。
- 访问令牌只附加到这三条请求：`GET /v1/models`、`POST /v1/responses`、`POST /v1/chat/completions`。路径会先规范化，带查询参数或其他路径的请求会被拒绝。助手配置的自定义请求头不会发出。
- 身份令牌会校验签发方必须是 `https://auth.x.ai`、算法只能是 ES256，并用 `https://auth.x.ai/.well-known/jwks.json` 的 P-256 公钥验签；同时检查过期时间，受众必须包含客户端 `b1a00492-073a-47ea-816f-4c329264a828`。登录会带上随机 `nonce`，令牌里如果有 `nonce` 就必须一致。
- 退出时先从 OIDC 发现文档读取撤销地址，失败则回退到 `https://auth.x.ai/oauth2/revoke`，最多重试 3 次；只有确认本地令牌已经删除，才会从账号列表里移除。
- 服务端返回的错误码和错误信息会先过滤字符、限制长度，再显示出来，其中不会包含令牌。
- 路由白名单、错误过滤和身份令牌校验有自动化测试。

当前版本的局限：

- 登录仍借用 Grok CLI 的公开客户端，回调端口固定为 `127.0.0.1:56121`。
- xAI 没有公开说明身份令牌的 `aud` 和 `nonce` 实际行为。校验失败时界面会给出具体错误码（例如 `id_token_aud_mismatch`），便于对照。
- 模组与 Everywhere 在同一进程中运行，没有沙箱。请只安装你信任的模组。

### 免责声明

- 本模组依 AGPL-3.0（第 15、16 条）"按现状"提供，不附带任何担保。在适用法律允许的范围内，因使用本模组导致的账号限制或封禁、额度损失、数据泄露、服务中断等后果，作者不承担责任。
- 你的对话内容会发送给 xAI，受其条款与隐私政策约束。

## 📄 许可

本项目以 [AGPL-3.0](LICENSE) 发布。
