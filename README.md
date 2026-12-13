<p align="center">
  <img src="Assets/Icon.svg" width="110" alt="Grok OAuth" />
</p>

<h1 align="center">Grok OAuth</h1>

<p align="center">Everywhere 的 Grok 登录模组：用 SuperGrok 或 X Premium+ 账号通过 xAI OAuth 登录，在 Everywhere 里直接消耗订阅额度，不需要单独的 <code>XAI_API_KEY</code>。</p>

<p align="center">登录后可在任意助手的「认证方式」中选择 Grok，支持多账号、令牌自动续期和模型目录同步；令牌保存在模组自己的加密存储里，不写入 <code>settings.json</code>。</p>

<p align="center">
  <a href="https://github.com/Luoning77/grok-oauth-for-everywhere/releases/latest"><img src="https://img.shields.io/github/v/release/Luoning77/grok-oauth-for-everywhere?label=release" alt="Release" /></a>
  <img src="https://img.shields.io/badge/license-AGPL--3.0-blue" alt="License: AGPL-3.0" />
  <img src="https://img.shields.io/badge/host-Everywhere-3D8EEA" alt="Host: Everywhere" />
  <img src="https://img.shields.io/badge/.NET-11-512BD4?logo=dotnet&logoColor=white" alt=".NET 11" />
</p>

🌐 [English](README_EN.md) | 简体中文

> 版本号由构建流程根据提交日期与 Git 记录自动生成，格式为 `YY.MM.<当月提交数>+<短哈希>`。

## 📦 下载

预编译包由 GitHub Actions 在推送 `v*` 标签时构建并发布，前往 [Releases](https://github.com/Luoning77/grok-oauth-for-everywhere/releases) 下载最新的 `luoning.grok-oauth-*.zip`，在 Everywhere 的**模组**页面导入后启用。

## ✨ 特性

- **浏览器 PKCE 授权**：`S256` code challenge 配合 `state` 校验，回调由本机 `http://127.0.0.1:56121/callback` 接收。
- **加密隔离存储**：令牌存放在模组自己的受保护存储里，不写入 `settings.json`。
- **多账号管理**：可在模组设置页或任意助手的「认证方式」中登录、切换、重新授权与退出，退出时撤销 refresh token。
- **自动续期**：遇到 `401 Unauthorized` 时单次刷新令牌并重放请求，支持刷新令牌轮换。
- **模型目录**：登录后从 `api.x.ai/v1/models` 拉取可用模型，不可用时回退到内置列表，默认 `grok-4.7`。
- **端点白名单**：只允许通过 HTTPS 访问 `api.x.ai` 与 `cli-chat-proxy.grok.com`。

## 🚀 使用方式

本模组为 universal 包，面向 Everywhere 桌面端（1.0.0 及以上），Windows、macOS 与 Linux 均可加载。

1. 在 Everywhere 的**模组**页面启用本模组。
2. 打开 **设置 > 模组 > Grok OAuth**，或在助手配置的**认证方式**中选择 **Grok（SuperGrok）** 登录。浏览器会打开授权页，确认后自动返回。
3. 助手协议选 **OpenAI Responses**，接口填 `https://api.x.ai/v1`，认证方式选 **Grok（SuperGrok）**。
4. 选择模型，例如 `grok-4.7`。

> 如果 `api.x.ai` 对你的订阅返回 402 或 403，把接口改成 `https://cli-chat-proxy.grok.com/v1`。

## 🔧 构建

需要 .NET 11 SDK，以及一份 Everywhere 源码或已安装的 Everywhere 作为宿主引用：

```bash
node scripts/generate-version.mjs
dotnet build -c Release -t:EverywherePack -p:EverywhereHost=<Everywhere.Core.csproj 或安装目录>
```

产物位于 `bin/Release/<tfm>/luoning.grok-oauth-<版本>.zip`。

## ⚠️ 说明

本模组复用了 xAI 公开的 Grok CLI OAuth 客户端。它不是 xAI 或 Everywhere 的官方产品，xAI 以后可能修改或停用这个客户端。
