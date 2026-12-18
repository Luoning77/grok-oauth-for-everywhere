# Grok OAuth for Everywhere

## 仓库结构

- 根目录即 mod 工程：`Luoning.GrokOAuth.csproj`，使用 `Everywhere.Modding.Sdk` 包，不依赖 `Directory.Build.props`。
- `Auth/`：xAI OAuth 协议、账号存储、令牌会话、模型目录与请求注入。
- `I18N/`：`Strings.resx` 与 `Strings.zh-Hans.resx`。
- `Assets/Icon.svg`：mod 图标，上限 32 KiB。
- `scripts/generate-version.mjs`：根据 git 记录生成版本号。
- `.github/actions/prepare-host`：CI 与 Release 共用的宿主准备步骤。
- `.github/workflows/ci.yml`：只做检查。`.github/workflows/release.yml`：只做发布。
- `README.md` 为中文说明，`README_EN.md` 为英文说明。
- `docs/mod/README.md` 与 `docs/mod/README.zh-Hans.md`：模组详情页说明，经 csproj 的 `EverywhereModLocalization/Readme` 打包进模组。详情页渲染禁用 HTML 与本地链接，只允许 HTTPS 图片与链接，因此这两份文件独立成篇，不复用根目录 README。

## 技术栈

- .NET 11（`net11.0`），C#，界面类型经 Everywhere 宿主程序集引用。
- 使用宿主能力：`Everywhere.Authentication`、`Everywhere.Modding.Abstractions`、`Everywhere.Configuration`、`Everywhere.I18N` 等。
- 通过 `EverywhereHost` 解析宿主引用，不引用宿主源码，也不打包宿主程序集。

## 版本

- `VERSION`：`YY.MM.<7 位短哈希>`，由 `scripts/generate-version.mjs` 从 git 生成，已加入 `.gitignore`。
- `VERSION.semver`：`YY.MM.<当月提交数>+<短哈希>`，构建实际使用的包版本，已加入 `.gitignore`。
- `<Version>` 由 csproj 读取 `VERSION.semver`，不手写；zip 文件名去掉 `+`，避免下载地址编码问题。
- 两个文件都不要合并成一个 `YY.MM.<短哈希>`：`Everywhere.Modding.Sdk` 只用 `<Version>` 决定程序集版本、包内版本和 zip 名（没有单独的 `EverywhereModVersion`），宿主按 `Everywhere.Common.SemanticVersion` 解析，要求第三段是纯数字，哈希段会直接构建失败。

## 构建与验证

```bash
node scripts/generate-version.mjs
dotnet build -c Release -t:EverywherePack -p:EverywhereHost=<Everywhere.Core.csproj 或 .app>
```

- `EverywhereHost` 必须可加载：源码 `.csproj`，或含 `Contents/MonoBundle/mod-host.json` 的 `.app`。
- 宿主版本需满足 `EverywhereHostVersion`（当前 `[1.0.0-0,)`）。
- 产物位于 `bin/Release/<tfm>/luoning.grok-oauth-<版本>.zip`。

## CI 与发布边界

- CI 在推送到主分支和合并请求时触发，执行格式检查、静态检查（警告按错误处理）与构建，不上传任何产物；纯文档改动按 `paths-ignore` 跳过。
- 发布由 `release.yml` 在推送 `v*` 标签或手动触发时完成。
- 两者都不编译 Everywhere 应用，宿主取自官方 canary 安装包。
- 分发走本仓库的 GitHub Release，以及自建源 `Luoning77/everywhere-mod-registry`（ECDSA P-256 签名的 `index.json`）；不向 Everywhere 官方模组源提交。模组本身不联网检查更新，升级由宿主或用户手动完成。
- 发布公告写在 `RELEASE_NOTES.md`，先列全部中文条目再列全部英文条目，两版数量与顺序一一对应；`release.yml` 直接读取该文件作为 Release 说明，不使用自动生成的变更日志。

## 项目约束

- 不修改宿主源码，不提交宿主构建产物。
- 令牌只存放在模组受保护存储中，不得写入 `settings.json`。
- mod id 固定为 `luoning.grok-oauth`，不使用 `everywhere` 或 `sylinko` 相关标识。
