# Void.Template 开发规范

本文档是项目新增功能、修复和重构时的默认约定。优先遵循现有实现；如需调整规范，先确认影响范围，再做最小必要修改。

## 1. 代码排版

### 1.1 换行规则

- 只在**明显太长**时才换行，不按固定字符数机械换行。
- 普通方法签名、参数列表、简单条件、简单对象初始化保持一行。
- 链式调用、长 LINQ、长条件表达式确实过长时才分行。
- 构造函数参数过多时允许按参数换行。

### 1.2 接口与实现排版一致

- 服务接口和实现放在**同一个文件**，**接口在上，实现在下**。
- 接口方法的换行方式必须与实现类中的方法保持一致。
- 接口方法一行写下的，实现方法也一行；接口方法按参数换行的，实现也按参数换行。

示例：

```csharp
public interface IAccountService
{
    Task<AccountEntity?> FindByIdAsync(Guid accountId, CancellationToken cancellationToken = default);
}

public sealed class AccountService(/* ... */) : IAccountService
{
    public Task<AccountEntity?> FindByIdAsync(Guid accountId, CancellationToken cancellationToken = default)
    {
        // ...
    }
}
```

### 1.3 文件命名

- 服务文件使用 `<Domain>Service.cs`，接口与实现同文件。
- 只有暂时没有实现、或实现在其他项目的接口，才单独使用 `I<Name>.cs`。

## 2. 项目结构

```text
Void.Api
  └── Void.Composition
        └── Void.Core
              └── Void.Message
```

- `Void.Api`：HTTP 边界、Controller、认证、Host 组装。
- `Void.Composition`：DI 容器选择（DryIoc）、缓存/迁移/Job 等基础设施装配。
- `Void.Core`：业务服务、Handler、Pipeline、Persistence、Jobs、Caching。
- `Void.Message`：消息契约、DTO、Response、Enum、Attribute。

依赖只能沿调用链向下；`Void.Message` 不得依赖 `Void.Core` 或 `Void.Api`。

## 3. DI 与容器

- 使用 DryIoc 作为运行时容器，由 `Void.Composition` 注册。
- `Void.Core` 只依赖 `Microsoft.Extensions.DependencyInjection.Abstractions`，不直接引用 DryIoc。
- 所有可执行入口统一调用 `AddComposition()`，以保证迁移、Hangfire、缓存等基础设施一致装配。
- 服务通过 `AddDependencies()` 按 `IDependency` 标记自动注册：
  - `ISingletonDependency` → Singleton
  - `IScopedDependency` → Scoped
  - `ITransientDependency` → Transient

## 4. Mediator Pipeline

- 使用 `Mediator.SourceGenerator`，统一在 `Void.Core` 配置。

### 4.1 消息契约

- 消息的响应类型直接声明在接口上，例如 `ICommand<VoidResponse<T>>`、`IQuery<VoidResponse<T>>`。
- `VoidResponse` / `VoidResponse<T>` 是响应体，不是消息基类，也不继承 `ICommand` / `IQuery`。
- Command 负责写操作，Query 负责读操作，Event 使用 `INotification`。
- 一个消息对应一个 Handler，Handler 保持薄：取消息、调 Service、返回 `VoidResponse`。

```csharp
public sealed record LoginCommand(string Login, string Password)
    : ICommand<VoidResponse<AuthTokenDto>>;
```

### 4.2 Service 方法参数

- Service 方法优先直接接收对应的 Command / Query 对象，不只传零散字段。
- 需要当前用户时从 `ICurrentUser` 获取，不把 `accountId` 作为方法参数透传。
- 只有内部查询类方法才使用零散参数，例如 `FindByIdAsync(Guid accountId)`。

```csharp
// 推荐
Task LogoutAsync(LogoutCommand command, CancellationToken cancellationToken = default);
Task BindAsync(OAuthBindCommand command, CancellationToken cancellationToken = default);

// 避免
Task LogoutAsync(string refreshToken, CancellationToken cancellationToken = default);
```

### 4.3 管道

全局管道顺序固定为：

```text
Logging → Validation → TwoFactor(启用时) → UnifyResponse → UnitOfWork → Handler
```

- Command / Event 由 `UnitOfWorkBehavior` 自动开启事务与提交；Query 保持只读。
- 嵌套 Command 只有最外层负责 `SaveChanges`、提交与回滚。
- 支持 `TransactionIsolationAttribute` 指定隔离级别。
- 支持 `IUnitOfWorkExecutionContext.EnqueueAfterCommit` 登记提交后回调。

## 5. Response 规范

- 统一响应用 `VoidResponse` / `VoidResponse<T>`。
- 分页结构用 `PagedResult<T>`，包在外层：`VoidResponse<PagedResult<T>>`。
- HTTP 状态码表达结果，不用 `200 OK + success=false`。
- 业务错误抛 `BusinessException` 派生异常，由全局异常处理转换。
- Controller 只负责发送消息并返回：

```csharp
var response = await _mediator.Send(command, cancellationToken);
return Ok(response);
```

## 6. Persistence

- `VoidDbContext` 负责 EF Core、实体扫描和审计字段。
- 实体实现 `IEntity` / `IEntity<TKey>` / `IEntityAudit<TKey>`。
- `IRepository<TEntity>` 只封装通用增删改查，不承载业务规则。
- 原生非实体查询或写语句（如 `ON CONFLICT`、咨询锁、报表聚合查询）统一通过 `IDbSqlExecutor` 执行，业务 Service 不直接注入 `VoidDbContext` 或 `IUnitOfWork`。
- Repository 不主动 `SaveChanges`，由 UnitOfWork 统一提交。
- 读取默认使用 `QueryNoTracking()`，需要修改时才用 `Query()`。
- 数据库迁移使用 DbUp，脚本放在 `Void.Core/Persistence/Db/Scripts`，启动时由 HostedService 执行。

## 7. Caching

- 只使用 Redis，不提供内存缓存实现。
- `ICacheManager` 定义于 `Void.Core`，Redis 实现在 `Void.Composition`。
- 通过 `Cache:KeyPrefix` 为当前服务的所有 Redis Key 统一追加命名空间前缀（默认按项目名生成，如 `void_identity:`），支持多微服务共享 `db 0` 并兼容 Redis Cluster。
- 一次性消费语义使用 `TakeAsync`（Redis `GETDEL` 语义）。
- OAuth State、注册票据、交换票据、对外授权请求与授权码等临时数据全部走缓存，带 TTL。

## 8. OAuth 设计

配置统一收拢在 `OAuth` 节点下，拆分为 `OAuth:Client`（接入外部平台）与 `OAuth:Server`（对外开放 OAuth 2.1 / OIDC 授权）。

### 8.1 外部接入（OAuth Client）

- `IOAuthProvider` 只定义平台无关的授权、回调与可选的 `RefreshTokenAsync` 令牌刷新接口，不实现具体平台。
- `IOAuthClientService` 负责编排：Authorize、Callback、Exchange、Register、Bind、Unlink、绑定列表查询、外部身份反查与有效令牌获取/自动刷新。
- OAuth 流程分三种：`Login`、`Register`、`Bind`。
- `state` 必须一次性、带过期时间，并校验 provider 一致。
- 使用 PKCE：`code_verifier` 与 `code_challenge`。
- Provider AccessToken / RefreshToken 通过 `ISecretEncryptor`（AES-256-GCM + `purpose` AAD）加密持久化，并在 `OAuthRegistrationStore` 中以密文暂存；不返回前端，面向用户仅暴露 `GET /api/auth/oauth/bindings` 元数据列表。
- 启用 API Key 时，通过 `SystemApiKeyPolicy` 保护内部跨服务接口：`GET /api/auth/oauth/internal/users/{accountId}/bindings/{provider}`（按 `AccountId` 与平台正向只读查询绑定元数据，不解密也不刷新令牌）、`POST /api/auth/oauth/internal/users/{accountId}/bindings/{provider}/token`（获取解密后的有效第三方 AccessToken，临近过期时使用 `pg_advisory_xact_lock` 串行自动刷新，使用 `POST` 避免出站 `HttpClient` 幂等自动重试误刷轮换型 `refresh_token`）与 `GET /api/auth/oauth/internal/bindings/{provider}?providerUserId=...`（按外部身份反查 `AccountId`，query 参数兼容含特殊字符的外部 ID）；启用 RBAC 时上述内部端点纳入 `[Security]` 端点表，通过 `SystemApiKeyRole` 为不同下游服务按最小权限授权。

### 8.2 对外开放（OAuth 2.1 / OIDC Server）

- 仅在 `Jwt:Mode = Issuer` 时暴露相关端点（标注 `[TokenIssuingEndpoint]`），并补全 `/.well-known/openid-configuration` 与 `/.well-known/jwks.json`。
- `IOAuthAppService` 管理注册的第三方应用，用户自助接口严格按 `CreatedBy == currentUser.Id` 归属隔离；`ClientSecret` 仅在创建与轮换时明文返回一次，持久化只存哈希并常量时间比对。
- `IOAuthServerService` 实现 `authorization_code`（强制 PKCE `S256`）、`refresh_token`（原子轮换）、`client_credentials`、OIDC `id_token` / `userinfo`、RFC 7009 `revoke` 与用户 Consent 管理。
- 协议端点（`/oauth/*`）直接遵循 RFC 6749 / 6750 原生响应与错误格式（`{ error, error_description }`），不包裹 `VoidResponse`；前后端交互与管理接口（`/api/oauth/*`）继续走 Mediator + `VoidResponse`。
- `redirect_uri` 必须与注册列表精确匹配，非法 `client_id` 或 `redirect_uri` 禁止重定向；`authorization_code` 经 Redis `TakeAsync` 严格单次消费；`id_token` 的 `aud` 绑定 `client_id` 与资源 API 隔离。

### 8.3 RBAC 权限模块（`--IncludeRBAC`）与微服务拓扑（`--AuthMode`）

- **`AuthMode=Local`（单体 / 账号中心 — RBAC Center）**：
  - 包含角色树（`Role`）、角色互斥矩阵（`RoleConflictMatrix`）、用户角色及过期时间（`UserRole`）、首个注册账号原子认领 `SuperAdmin`（`SecurityBootstrapClaim`）、权限树（`Permission`）、菜单树（`Menu`）、多服务端点注册表（`ServiceEndpoint`）以及按 `ServiceName` 隔离的 `[Security]` 接口鉴权（`PermissionEndpoint`）。
  - 仅活跃 `SuperAdmin` 可指派/撤销 `SuperAdmin`；首位注册账号认领的初始引导 `SuperAdmin` 角色永久受保护，任何人（含本人）均不可撤销、替换移除或设置有效期；同时系统始终至少保留 1 名永久（`Deadline == null`）且账号处于 `Active` 状态的 `SuperAdmin`（禁止撤销最后一个永久活跃超管或为其设置任何有效期）；内置角色不可删除。
  - 启动时由 `EndpointInitializationHostedService` / `RemoteEndpointRegistrationHostedService` 自动扫描受保护 Controller 端点，并在启用 Hangfire 仪表盘时自动注册 `GET /hangfire`（只读查看）与 `POST /hangfire`（触发/重试/删除等写操作）至 `ServiceEndpoint`；启用 RBAC 时仪表盘与 `/portal/session` 统一通过 `IEndpointAuthorizationService` 动态鉴权（活跃 `SuperAdmin` 自动拥有读写权限，仅具 `GET` 权限的用户以只读模式打开仪表盘并拦截写操作），未启用 RBAC 时回退至 `Hangfire:Dashboard:AdminUserNames`。
  - `SystemApiKey` 不再免检跳过 `[Security]`，改为通过 `SystemApiKeyRole` 表（与 `UserRole` 对称，禁止分配 `SuperAdmin`）按角色与有效期动态授权端点权限；内部跨服务接口（`/api/security/internal/*`、`/api/auth/oauth/internal/*`）同时受 `SystemApiKeyPolicy` 与 `[Security]` 双重保护，按需分配给对应的下游服务 Key。
- **`AuthMode=Remote`（业务微服务 — RBAC Client）**：
  - 裁剪本地账号、密码登录、JWKS 签发与 OAuth 模块，仅通过 `Jwt:Authority`（JWKS）验签；`IncludeRBAC=true` 时不建本地 RBAC 表、不包含管理端控制器。
  - 启动时由 `RemoteEndpointRegistrationHostedService` 自动扫描受保护端点（含 Hangfire 与启用 MCP 时的工具虚拟端点）并上报至账号中心；运行时由 `RemoteSecurityService`（实现 `IEndpointAuthorizationService`）分别按 `(accountId, serviceName)` 与 `(systemApiKeyId, serviceName)` 拉取授权快照并写入 Redis 缓存（`Security:CacheTtlSeconds`，默认 30 秒），在本地毫秒级完成用户与 System API Key 的 `[Security]` 及 MCP 批量鉴权。

### 8.4 双因素认证模块（`--IncludeTwoFactor`）

- **`AuthMode=Local`（账号中心 — TwoFactor Center）**：
  - 使用独立表 `UserAccountTwoFactor`（TOTP 密钥经 `ISecretEncryptor` 加密存储，并记录 `LastUsedTimeStep` 防止同一时间步重放）与 `UserAccountTwoFactorRecoveryCode`（按账号加盐 SHA-256 哈希，单次消费），不入侵 `UserAccount` 表结构；`UserAccountRefreshToken` 扩展 `IsTwoFactorAuthenticated` 以在刷新令牌时保留 2FA 认证态。
  - 提供 `/api/auth/two-factor/*`（`status`、`setup`、`enable`、`disable`、`recovery-codes/regenerate`、`verify` Step-up 换票），启用/关闭 2FA 后自动调用 `RevokeAllAsync` 作废全部旧刷新令牌；所有 2FA 变更和核验使用 `pg_advisory_xact_lock` 串行化。
  - 签发 JWT 时写入标准 `mfa_enabled` 与 `amr`（包含 `mfa`）声明；第三方 OAuth 登录默认不携带 `amr: mfa`，访问标注 `[RequireTwoFactor]` 的敏感操作时需先调 `/api/auth/two-factor/verify` 完成 Step-up 换票。
- **`AuthMode=Remote`（业务微服务 — TwoFactor Client）**：
  - 裁剪 2FA 表、TOTP、服务与控制器，仅保留 `ICurrentUser` 对 JWT `amr` / `mfa_enabled` 的解析与 `TwoFactorBehavior` 管道，对标注 `[RequireTwoFactor]` 的命令/查询零跨服务调用即可本地拦截。

### 8.5 API Key 模块（`--IncludeApiKey`）

- **`AuthMode=Local`（账号中心 — API Key Center）**：
  - 启用 `IncludeApiKey`（或开启 `IncludeRBAC`）时暴露 `ApiKeyController`（`/api/api-keys`）：
    - **System API Key（管理面）**：`GET /api/api-keys/system`、`POST /api/api-keys/system`、`POST /api/api-keys/system/{id}/revoke`，受 `[Security]`（启用 RBAC 时）与 `[RequireTwoFactor]`（启用 2FA 时）保护；配合 `SecurityController` 的 `system-api-keys/{id}/roles` 接口动态管理下游 Remote 服务的接入与最小权限。
    - **User API Key（用户自助面）**：`GET /api/api-keys/me`、`POST /api/api-keys/me`、`POST /api/api-keys/me/{id}/revoke`，标注 `[SkipPermissionCheck]`（不进入 RBAC 端点表），严格按 `AccountId == currentUser.Id` 隔离，创建与吊销受 `[RequireTwoFactor]` 保护。
    - **内部跨服务核验**：`POST /api/api-keys/internal/verify`（`SystemApiKeyPolicy` + `[Security]`），供下游 Remote 微服务核验 `Account` 签发的 User / System API Key，并在核验成功时于账号中心统一记录 `LastUsedAt` 活跃度。
  - 明文密钥（`sk_*` / `uk_*`，32 字节随机熵）仅在创建时返回一次，数据库只存 `ApiKeyManagementService.HashApiKey` 的 SHA-256 哈希；日志脱敏器自动屏蔽 `ApiKey` 字段。
- **`AuthMode=Remote`（业务微服务 — API Key Client）**：
  - 裁剪本地 API Key 表、管理端控制器与活跃度刷新任务，保留 `SmartScheme`（JWT + `X-Api-Key`）与 `ApiKeyAuthenticationHandler`。
  - 通过 `RemoteApiKeyService` + `RemoteApiKeyClient` 调用账号中心 `POST /api/api-keys/internal/verify` 完成校验，并将有效结果以明文 Key 的 SHA-256 哈希为 Redis 键做短效缓存（TTL 受 `ApiKey:CacheTtlSeconds` 与密钥 `ExpiresAt` 双重收敛；无效 Key 不缓存，中心异常时 fail-closed）；`ApiKey:CenterBaseUrl` / `CenterApiKey` 留空且启用 `EnableRbacClient` 时自动回退读取 `Security:CenterBaseUrl` / `CenterApiKey`。

### 8.6 MCP Server 模块（`--IncludeMcp`）

- 基于官方 `ModelContextProtocol.AspNetCore`（Streamable HTTP，默认路由 `/mcp`、`Stateless = true`、`MaxResultChars = 32768`），由 `McpOptions` 控制，与 `AuthMode=Local|Remote` 正交；通过 `AddMcpModule(configuration, configure)` 与 `McpModuleBuilder` 支持零侵入扩展工具程序集、调用中间件、主体鉴权器、异常映射器与错误下一步提示器。
- 认证复用 `SmartScheme`（JWT Bearer + User / System API Key）并挂载独立授权策略 `McpAccess`。
- 工具注册通过 `McpToolRegistrar` 与 `McpToolServiceProvider` 包装 `IServiceProviderIsService`，避免 DryIoc 将 `IReadOnlyList<T>` / `List<T>` / `T[]` 等集合入参误判为 DI 服务而从 `InputSchema` 中移除；序列化统一共享 `McpJsonOptions`（含 `JsonStringEnumConverter`）。
- `tools/call` 采用洋葱模型 `IMcpToolCallMiddleware` 管道，内置顺序为 `ExceptionHandlingMcpCallMiddleware (100)` → `RbacMcpCallMiddleware (200, 启用 RBAC 时)` → `TruncationMcpCallMiddleware (300)`；成功响应同时输出文本与 `StructuredContent`（`{ data, truncated }`），超长载荷按 UTF-16 代理对安全截断并附带 `nextStep`；异常与错误通过可插拔 `IMcpExceptionMapper` + `IMcpNextStepResolver` 统一输出结构化 `CallToolResult(IsError = true)`。
- 启用 `IncludeRBAC=true` 时，启动阶段自动扫描注册的 `McpServerTool`（跳过 `[AllowAnonymous]` 与 `[SkipPermissionCheck]`），以 `Controller = "Mcp"`、`Method = "MCP"`、`Endpoint = "/mcp/tools/{tool_name}"` 写入 `ServiceEndpoint`；运行时通过可插拔 `IMcpPrincipalAuthorizer`（内置 `SystemApiKeyMcpAuthorizer`、`UserAccountMcpAuthorizer`）在 `tools/list` 批量过滤可见工具并在 `tools/call` 强校验权限。
- 业务工具推荐注入 `IMcpToolExecutor` 分发 `IMediator` 命令/查询以复用完整业务管道；模板仅内置只读诊断工具 `get_current_identity`（标注 `[SkipPermissionCheck]`），不自动反射暴露 HTTP Controller。

## 9. 安全

- 密码学扩展统一基于 `Void.Core/Cryptography` 的 `IAlgorithmRegistry<T>` / `IActiveAlgorithmRegistry<T>` 注册表动态解析，通过 DI `GetServices<T>()` 收集实现，支持算法平滑切换。
- `Void.Core/Cryptography` 按能力划分子目录（`PasswordHashing/`、`Signing/`、`Encryption/`），子目录内**按算法家族拆分文件**——同家族变体放同一文件且文件名不带具体位宽/哈希后缀（如 `Pbkdf2PasswordHashAlgorithms.cs`、`RsaSigningHandlers.cs`、`EcdsaSigningHandlers.cs`、`HmacSigningHandlers.cs`、`AesGcmEncryptionAlgorithm.cs`），不同算法家族不得混放在同一文件。
- 密码哈希通过 `Crypto:PasswordHashing` 配置（默认 `pbkdf2-sha256`，内置 `v1` PBKDF2-HMAC-SHA256 与 `v2` PBKDF2-HMAC-SHA512，210,000 次迭代，随机 salt，常量时间比较）；登录校验通过后若检测到旧算法或低迭代次数，在当前 `UnitOfWork` 事务内自动重算升级（Lazy Rehash）。
- 可逆敏感凭据加密通过 `Crypto:EncryptionKeys` 密钥环配置（与 `Jwt:SigningKeys` 一致，每条声明 `KeyId` / `Algorithm` / `Secret` / `IsActive`，有且仅有 1 条 `IsActive = true`，默认 `aes-256-gcm`；`Secret` 至少 32 字符，经 `HKDF-SHA256` 派生出算法所需长度的密钥）；解密时严格绑定 `(KeyId, Algorithm)` 与 `purpose` AAD，读取时检测到旧密钥或旧算法自动重加密升级（Lazy Reencrypt）。
- 密码永远不存明文，不使用可逆加密或纯 SHA/MD5。
- JWT 签发与验签统一通过 `Jwt:SigningKeys` 密钥环配置（内置 `RS256` / `ES256` / `HS256`），必须有且仅有 1 条 `IsActive = true` 的活跃签发密钥，其余 `IsActive = false` 密钥用于过渡期验签；Issuer 模式验签严格按 `(kid, alg)` 绑定防止算法混淆，JWKS 按密钥 `kty` 动态导出非对称公钥（对称密钥绝不发布）。
- RefreshToken 只存哈希，支持撤销与轮换。
- 登录失败不区分“账号不存在”与“密码错误”（账号不存在时使用与当前活跃算法一致的预计算 `DummyHash` 做常量时间校验）。
- 日志敏感字段统一脱敏，输出 `[REDACTED]`。

## 10. 日志

- Serilog 配置以 `appsettings.json` 的 `Serilog` 节点为唯一来源。
- 代码中只保留 `ReadFrom.Configuration`、`ReadFrom.Services` 和 `Enrich.FromLogContext()`。
- `Enrich.FromLogContext` 用于把 `CorrelationId` 写入日志。
- 日志对象序列化使用 `LogSanitizer`，检测循环引用并输出 `[CIRCULAR]`。
- 不使用 `Enrich` / `WriteTo` 的代码与配置重复声明。

## 11. HttpClient

- 出站 HTTP 统一由 `Void.Composition` 的 `AddHttpClients()` 装配，自动附加 `CorrelateRequests()`、弹性策略（`Microsoft.Extensions.Http.Resilience`）与脱敏日志 `HttpLoggingHandler`。
- 自动重试默认仅对幂等方法（`GET` / `HEAD` / `OPTIONS` / `PUT` / `DELETE`）生效，跳过 `POST` / `PATCH`；如需放开，在 `HttpClient:Resilience:RetryNonIdempotent` 中显式配置。
- 通用请求或临时地址使用 `Void.Core` 定义的 `IHttpClientService`；稳定下游服务使用 `AddTypedHttpClient<TInterface, TClient>()` 绑定 `HttpClient:Clients:<Name>` 配置。
- Typed `HttpClient` 实现类与 `DelegatingHandler` 不得实现 `IDependency`，避免绕过 `IHttpClientFactory` 连接池管理。

## 12. 测试与交付

- Service 业务分支优先写单元测试；数据库、Mediator 管道、认证写集成测试。
- 测试优先通过 Message 契约调用，不直接测试 Controller 内部实现。
- 除非用户明确要求，不主动提交、合并或创建 PR。