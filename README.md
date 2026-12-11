# Void.Template

基于 .NET 10 的多项目 Web API 解决方案模板包，内置 DryIoc、Mediator Pipeline、EF Core（PostgreSQL）、DbUp、Redis、Hangfire、Scalar OpenAPI 以及 JWT / API Key / OAuth 认证体系。

## 仓库结构

```text
.
├── Void.Template.csproj              # NuGet 模板打包项目
├── README.md
└── templates/
    └── Void/                         # 模板源码（可直接打开调试）
        ├── .template.config/
        │   └── template.json
        ├── Dockerfile
        ├── docker-compose.yml
        ├── entrypoint.sh
        ├── .dockerignore
        ├── .env.example
        ├── Void.Template.slnx
        ├── Agent.md
        └── src/
            ├── Void.Api/
            ├── Void.Composition/
            ├── Void.Core/
            ├── Void.Message/
            ├── Void.UnitTest/
            └── Void.IntegrationTest/
```

## 安装模板

### 方式一：直接从本地目录安装（开发调试推荐）

```bash
dotnet new install ./templates/Void
```

### 方式二：打包为 NuGet 模板包安装（分发 / 推送至 NuGet 源）

```bash
dotnet pack Void.Template.csproj -c Release -o ./artifacts
dotnet new install ./artifacts/Void.Template.1.0.0.nupkg
```

推送至 NuGet / 私有源后，可通过包 ID 安装：

```bash
dotnet new install Void.Template
```

## 使用模板创建项目

```bash
# 示例 1：普通单体应用（默认 --AuthMode Local）
dotnet new void-api -n MyApp

# 示例 2：微服务 — 账号中心端（含集中式 RBAC 与 OAuth 2.1 Server，自动启用 ApiKey 用于内部通信）
dotnet new void-api -n Acme.Identity \
  --AuthMode Local \
  --IncludeRBAC true \
  --IncludeOAuthServer true

# 示例 3：微服务 — 业务端（通过账号中心 JWKS 验签 + 缓存快照方式接入账号中心 RBAC）
dotnet new void-api -n Acme.Order \
  --AuthMode Remote \
  --IncludeRBAC true
```

### 模板参数

| 参数 | 类型 | 默认值 | 说明 |
| --- | --- | --- | --- |
| `--HttpPort` | `integer` | `3399` | 本地启动与容器默认 HTTP 端口 |
| `--AuthMode` | `Local` / `Remote` | `Local` | `Local`：单体或微服务账号中心（本地账号 + JWT `Issuer`/JWKS + RBAC Center）；`Remote`：业务微服务（裁剪本地账号/登录/OAuth，通过 JWKS 验签 + RBAC Client） |
| `--IncludeOAuthServer` | `bool` | `false` | 包含 OAuth 2.1 / OIDC 对外授权服务与第三方应用管理（仅 `AuthMode=Local` 生效） |
| `--IncludeOAuthClient` | `bool` | `false` | 包含第三方 OAuth 平台登录/注册/绑定接入（仅 `AuthMode=Local` 生效） |
| `--IncludeApiKey` | `bool` | `false` | 包含 System / User API Key 认证与 Redis 活跃追踪（`AuthMode=Local` 且开启 `IncludeRBAC` 时自动启用，用于保护内部跨服务接口） |
| `--IncludeRBAC` | `bool` | `false` | `AuthMode=Local` 下生成完整 RBAC Center（角色树、互斥矩阵、有效期、SuperAdmin 引导保护、权限/菜单树、多服务端点表与内部快照接口）；`AuthMode=Remote` 下生成轻量 RBAC Client（`[Security]` 过滤器、启动自动上报端点与 Redis 缓存权限快照） |
| `--IncludeTwoFactor` | `bool` | `true` | `AuthMode=Local` 下生成完整 TOTP 双因素认证（加密密钥落库、时间步防重放、一次性恢复码、登录校验、Step-up 换票与 JWT `amr` / `mfa_enabled` 声明）；`AuthMode=Remote` 下生成轻量 JWT Claim 解析与 `[RequireTwoFactor]` 管道拦截（零跨服务调用） |

> **微服务联调提示**：账号中心端需在 `Jwt:SigningKeys` 中配置非对称私钥（如 `RS256` / `ES256`，通过 `/.well-known/jwks.json` 暴露公钥），并生成一枚 `SystemApiKey` 分发给业务端；业务端配置 `Jwt:Authority` / `Jwt:Issuer` / `Jwt:Audience` 及 `Security:CenterBaseUrl` / `Security:CenterApiKey` / `Security:ServiceName` 即可自动完成 JWKS 验签、端点上报与权限快照校验。

以 `-n Acme.Shop` 为例，完整名称用于标识解决方案与配置，点号前的 `Acme` 用于项目、命名空间与核心类前缀：

| 项目 | 模板占位 | 生成结果 |
| --- | --- | --- |
| 解决方案文件 | `Void.Template.slnx` | `Acme.Shop.slnx` |
| 项目与命名空间 | `Void.*` | `Acme.*`（Api / Composition / Core / Message / UnitTest / IntegrationTest） |
| DbContext 类与文件 | `VoidDbContext` | `AcmeDbContext` |
| 统一响应类与文件 | `VoidResponse` | `AcmeResponse` |
| PostgreSQL 数据库名 | `void_template` | `acme_shop` |
| Serilog / JWT 配置 | `Void.Template.Api` / `Void.Template` / `Void.Template.Client` | `Acme.Shop.Api` / `Acme.Shop` / `Acme.Shop.Client` |
| Portal 页面标题 | `Void` | `Acme` |
| 默认 HTTP 端口 | `3399` | 默认 `3399`（可通过 `--HttpPort` 自定义） |
| Docker 镜像与启动入口 | `void_template-app` / `Void.Api.dll` | `acme_shop-app` / `Acme.Api.dll` |

## 安全与算法切换（Crypto Agility）

模板在 `Void.Core/Cryptography` 内置通用算法注册表（`IAlgorithmRegistry<T>` / `IActiveAlgorithmRegistry<T>`），支持通过配置平滑切换密码哈希与 JWT 签名算法，不中断在线用户与存量数据：

* **JWT 多密钥环（`Jwt:SigningKeys`）**：
  * 内置 `RS256`、`ES256`（P-256）、`HS256` 处理器；本地开发默认自带一条 `HS256` 占位密钥（容器部署可通过 `.env` 的 `JWT_SECRET` 覆盖 `Jwt__SigningKeys__0__Secret`）。
  * 密钥环中必须有且仅有 **1 条 `IsActive: true`** 用于签发新 Token；轮换密钥或切换算法时，将旧密钥改为 `IsActive: false` 保留至旧 Token 过期，验签会严格绑定 `(kid, alg)` 防止算法混淆，非对称公钥自动按 `kty`（RSA / EC）发布到 `/.well-known/jwks.json`。
* **密码哈希无感升级（`Crypto:PasswordHashing`）**：
  * 内置 `pbkdf2-sha256`（`v1`）与 `pbkdf2-sha512`（`v2`），默认 `pbkdf2-sha256`、210,000 次迭代。
  * 切换 `ActiveAlgorithm` 或调高迭代次数后，存量密码按密文前缀兼容校验，并在用户登录成功时自动用新策略重算写回数据库（Lazy Rehash）。
* **凭据加密密钥环（`Crypto:EncryptionKeys`）**：
  * 与 `Jwt:SigningKeys` 采用相同的密钥环配置模型，每条声明 `KeyId`、`Algorithm`（内置 `aes-256-gcm`）、`Secret`（至少 32 字符，例如 `openssl rand -base64 32` 输出，内部经 `HKDF-SHA256` 派生出 32 字节密钥）和 `IsActive`（有且仅有 1 条 `IsActive: true`；容器部署可通过 `.env` 的 `ENCRYPTION_SECRET` 覆盖）。
  * 通过 `ISecretEncryptor` 按业务 `purpose` 绑定 AAD 并严格绑定 `(KeyId, Algorithm)` 加密外部 OAuth AccessToken / RefreshToken 等可逆凭据；轮换密钥或切换算法时新增 `IsActive: true` 项并将旧项置为 `IsActive: false`，历史密文可无感解密并在读取时自动重加密升级（Lazy Reencrypt）。

## 容器运行（生成项目后）

```bash
# 仅启动基础设施（PostgreSQL + Redis + Seq），本地 IDE 调试 API
docker compose up -d postgres redis seq

# 或启动全栈（含 app 容器）
cp .env.example .env
docker compose up -d --build
```

## 卸载模板

```bash
# 按安装方式二选一
dotnet new uninstall ./templates/Void
dotnet new uninstall Void.Template
```
