//#if (EnableOAuthServer)
using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Void.Api.Controllers;
using Void.Core.Services.OAuth;
using Void.Message.Dto.OAuthServer;
//#endif
using Correlate.AspNetCore;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.HttpOverrides;
using Scalar.AspNetCore;
using Serilog;
//#if (EnableApiKey)
using Void.Api.Authentication.ApiKey;
//#endif
using Void.Api.Authentication.Jwt;
using Hangfire;
using Void.Api.Filters;
//#if (IncludeRBAC)
using Void.Api.HostedServices;
//#endif
using Void.Api.Jobs;
//#if (IncludeMcp)
using Void.Api.Mcp;
//#endif
using Void.Api.OpenApi;
using Void.Api.Services;
using Void.Composition;
using Void.Composition.Extensions;
using Void.Core.Extensions;
using Void.Core.Options;
using Void.Core.Services.Identity;

using CoreScalarOptions = Void.Core.Options.ScalarOptions;

namespace Void.Api.Extensions;

public static class HostExtensions
{
    public static WebApplicationBuilder AddHost(this WebApplicationBuilder builder)
    {
        var configuration = builder.Configuration;

        builder.Host.UseServiceProviderFactory(CompositionRoot.CreateServiceProviderFactory());

        builder.Host.UseSerilog((context, services, loggerConfiguration) =>
            loggerConfiguration
                .ReadFrom.Configuration(context.Configuration)
                .ReadFrom.Services(services)
                .Enrich.FromLogContext());

        builder.Services.AddHttpContextAccessor();
        builder.Services.AddHealthChecks();
        builder.Services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });
        builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
        builder.Services.AddComposition(configuration);
//#if (EnableRbacCenter)
        builder.Services.AddHostedService<EndpointInitializationHostedService>();
//#endif
/*#if (EnableRbacClient)
        builder.Services.AddHostedService<RemoteEndpointRegistrationHostedService>();
#endif*/
        builder.Services.AddApiAuthentication();
//#if (IncludeMcp)
        builder.Services.AddMcpModule(configuration);
//#endif
//#if (EnableOAuthServer)

        var dcrOptions = OptionsExtensions.BindOptions<OAuthOptions>(configuration).Server.DynamicClientRegistration;
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.Headers.CacheControl = "no-store";
                context.HttpContext.Response.Headers.Pragma = "no-cache";
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }

                await context.HttpContext.Response.WriteAsJsonAsync(
                    new OAuthErrorResponse(
                        OAuthServerConstants.Errors.InvalidRequest,
                        "Too many dynamic client registration requests. Please retry later."),
                    cancellationToken);
            };

            options.AddPolicy(OAuthServerController.DynamicClientRegistrationRateLimitPolicy, httpContext =>
            {
                var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = Math.Max(1, dcrOptions.RateLimitPermitLimit),
                    Window = TimeSpan.FromSeconds(Math.Max(1, dcrOptions.RateLimitWindowSeconds)),
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
            });
        });
//#endif

        builder.Services.AddRequestLocalization(options =>
        {
            var supportedCultures = new[] { "zh-CN", "en" };
            options.SetDefaultCulture("zh-CN")
                .AddSupportedCultures(supportedCultures)
                .AddSupportedUICultures(supportedCultures);
        });

        builder.Services.AddControllers(options =>
        {
            options.Filters.Add<ExceptionFilter>();
//#if (IsLocalAuth)
            var jwtOptions = OptionsExtensions.BindOptions<JwtOptions>(configuration);
            options.Conventions.Add(new TokenIssuingEndpointConvention(jwtOptions));
//#endif
        });

        builder.Services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
//#if (EnableApiKey)
            options.AddDocumentTransformer<ApiKeySecuritySchemeTransformer>();
//#endif
            options.AddDocumentTransformer<OpenApiTagOrderDocumentTransformer>();
        });

        return builder;
    }

    public static WebApplication UseHost(this WebApplication app)
    {
        var configuration = app.Configuration;
        var scalarOptions = OptionsExtensions.BindOptions<CoreScalarOptions>(configuration);
        var hangfireOptions = OptionsExtensions.BindOptions<HangfireOptions>(configuration);

        app.UseForwardedHeaders();

        app.UseCorrelate();

        app.UseSerilogRequestLogging();

        app.UseRequestLocalization();

//#if (EnableOAuthServer)
        app.UseRateLimiter();

//#endif
        app.UseApiAuthentication();

        // Serve static web assets (e.g. /portal) regardless of Scalar being enabled.
        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = context =>
            {
                if (context.Context.Request.Path.StartsWithSegments("/portal"))
                    context.Context.Response.Headers.CacheControl = "no-cache";
            }
        });

        // Hangfire dashboard. Requires Hangfire itself to be enabled; additionally toggled by "Hangfire:Dashboard:Enable".
        if (hangfireOptions.Enable && hangfireOptions.Dashboard.Enable)
        {
            // Browser navigation gets a static denial page; API/AJAX requests keep their 401/403.
            app.Use(async (context, next) =>
            {
                var isDashboard = context.Request.Path.StartsWithSegments(hangfireOptions.Dashboard.Path);
                if (isDashboard)
                    context.Response.Headers.CacheControl = "no-store";

                await next();

                if (isDashboard && !context.Response.HasStarted
                    && HttpMethods.IsGet(context.Request.Method)
                    && context.Request.Headers.Accept.Any(value => value?.Contains("text/html", StringComparison.OrdinalIgnoreCase) == true)
                    && context.Response.StatusCode is StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden)
                {
                    var reason = context.Response.StatusCode == StatusCodes.Status403Forbidden ? "forbidden" : "unauthenticated";
                    context.Response.Redirect($"{context.Request.PathBase}/portal/denied?reason={reason}");
                }
            });

            app.UseHangfireDashboard(hangfireOptions.Dashboard.Path, new DashboardOptions
            {
//#if (IncludeRBAC)
                Authorization = [],
                AsyncAuthorization = [new HangfireDashboardAuthorizationFilter(hangfireOptions.Dashboard.Path)],
                IsReadOnlyFunc = HangfireDashboardAuthorizationFilter.IsReadOnly,
//#endif
/*#if (!IncludeRBAC)
                Authorization = [new HangfireDashboardAuthorizationFilter(hangfireOptions.Dashboard.AdminUserNames)],
#endif*/
            });
        }

        if (scalarOptions.Enable)
        {
            app.MapOpenApi();
            // This literal route takes precedence over Scalar's /scalar/{documentName?} UI route.
            app.MapGet("/scalar/config.js", (IWebHostEnvironment environment, HttpContext context) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                return Results.File(Path.Combine(environment.WebRootPath, "scalar", "config.js"), "text/javascript; charset=utf-8");
            }).AllowAnonymous().ExcludeFromDescription();

            app.MapScalarApiReference((options, context) =>
            {
                options.WithTheme(ScalarTheme.Kepler);
                options.WithJavaScriptConfiguration("/scalar/config.js");
                options.ShowDeveloperTools = DeveloperToolsVisibility.Never;

                if (scalarOptions.ForceHttps)
                {
                    var serverUrl = UriHelper.BuildAbsolute(Uri.UriSchemeHttps, context.Request.Host, context.Request.PathBase);
                    options.AddServer(serverUrl);
                }
            });
        }

        app.MapHealthChecks("/health").AllowAnonymous();

        app.MapControllers();

//#if (IncludeMcp)
        app.MapMcpModule();

//#endif
        app.MapPortalEndpoints();

        return app;
    }
}