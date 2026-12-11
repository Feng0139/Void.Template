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
Logging → Validation → UnifyResponse → UnitOfWork → Handler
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
- 一次性消费语义使用 `TakeAsync`（Redis `GETDEL` 语义）。
- OAuth State、注册票据、交换票据、对外授权请求与授权码等临时数据全部走缓存，带 TTL。

## 8. OAuth 设计

配置统一收拢在 `OAuth` 节点下，拆分为 `OAuth:Client`（接入外部平台）与 `OAuth:Server`（对外开放 OAuth 2.1 / OIDC 授权）。

### 8.1 外部接入（OAuth Client）

- `IOAuthProvider` 只定义平台无关的授权/回调接口，不实现具体平台。
- `IOAuthClientService` 负责编排：Authorize、Callback、Exchange、Register、Bind、Unlink。
- OAuth 流程分三种：`Login`、`Register`、`Bind`。
- `state` 必须一次性、带过期时间，并校验 provider 一致。
- 使用 PKCE：`code_verifier` 与 `code_challenge`。
- Provider AccessToken 不返回前端；回调使用一次性 exchange code 换 Token。

### 8.2 对外开放（OAuth 2.1 / OIDC Server）

- 仅在 `Jwt:Mode = Issuer` 时暴露相关端点（标注 `[TokenIssuingEndpoint]`），并补全 `/.well-known/openid-configuration` 与 `/.well-known/jwks.json`。
- `IOAuthAppService` 管理注册的第三方应用，用户自助接口严格按 `CreatedBy == currentUser.Id` 归属隔离；`ClientSecret` 仅在创建与轮换时明文返回一次，持久化只存哈希并常量时间比对。
- `IOAuthServerService` 实现 `authorization_code`（强制 PKCE `S256`）、`refresh_token`（原子轮换）、`client_credentials`、OIDC `id_token` / `userinfo`、RFC 7009 `revoke` 与用户 Consent 管理。
- 协议端点（`/oauth/*`）直接遵循 RFC 6749 / 6750 原生响应与错误格式（`{ error, error_description }`），不包裹 `VoidResponse`；前后端交互与管理接口（`/api/oauth/*`）继续走 Mediator + `VoidResponse`。
- `redirect_uri` 必须与注册列表精确匹配，非法 `client_id` 或 `redirect_uri` 禁止重定向；`authorization_code` 经 Redis `TakeAsync` 严格单次消费；`id_token` 的 `aud` 绑定 `client_id` 与资源 API 隔离。

### 8.3 RBAC 权限模块（`--IncludeRBAC`）与微服务拓扑（`--AuthMode`）

- **`AuthMode=Local`（单体 / 账号中心 — RBAC Center）**：
  - 包含角色树（`Role`）、角色互斥矩阵（`RoleConflictMatrix`）、用户角色及过期时间（`UserRole`）、首个注册账号原子认领 `SuperAdmin`（`SecurityBootstrapClaim`）、权限树（`Permission`）、菜单树（`Menu`）、多服务端点注册表（`ServiceEndpoint`）以及按 `ServiceName` 隔离的 `[Security]` 接口鉴权（`PermissionEndpoint`）。
  - 仅活跃 `SuperAdmin` 可指派/撤销 `SuperAdmin`；系统始终至少保留 1 名活跃 `SuperAdmin`；后来的 `SuperAdmin` 不得撤销或过期初始引导 `SuperAdmin`；内置角色不可删除。
  - 自动启用 API Key 模块，通过 `SystemApiKeyPolicy`（仅允许 `SystemApiKey`）保护内部跨服务接口：`PUT /api/security/internal/endpoints`（业务端启动上报端点目录，使用 PostgreSQL 咨询锁防多副本并发冲突并始终跟随最新清单，不影响 `PermissionEndpoint` 已有绑定）与 `GET /api/security/internal/users/{accountId}/endpoints?serviceName=...`（拉取用户授权快照）。
- **`AuthMode=Remote`（业务微服务 — RBAC Client）**：
  - 裁剪本地账号、密码登录、JWKS 签发与 OAuth 模块，仅通过 `Jwt:Authority`（JWKS）验签；`IncludeRBAC=true` 时不建本地 RBAC 表、不包含管理端控制器。
  - 启动时由 `RemoteEndpointRegistrationHostedService` 自动扫描受保护端点并上报至账号中心；运行时由 `RemoteSecurityService`（实现 `IEndpointAuthorizationService`）按 `(accountId, serviceName)` 拉取授权快照并写入 Redis 缓存（`Security:CacheTtlSeconds`，默认 30 秒），在本地毫秒级完成 `[Security]` 校验。

## 9. 安全

- 密码使用 PBKDF2-HMAC-SHA256，210,000 次迭代，随机 salt，常量时间比较。
- 密码永远不存明文，不使用可逆加密或纯 SHA/MD5。
- RefreshToken 只存哈希，支持撤销与轮换。
- 登录失败不区分“账号不存在”与“密码错误”。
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