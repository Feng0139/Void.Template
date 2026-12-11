using Correlate.AspNetCore;
using Microsoft.AspNetCore.Http.Extensions;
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
        builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
        builder.Services.AddComposition(configuration);
//#if (EnableRbacCenter)
        builder.Services.AddHostedService<EndpointInitializationHostedService>();
//#endif
/*#if (EnableRbacClient)
        builder.Services.AddHostedService<RemoteEndpointRegistrationHostedService>();
#endif*/
        builder.Services.AddApiAuthentication();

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

        app.UseCorrelate();

        app.UseSerilogRequestLogging();

        app.UseRequestLocalization();

        app.UseApiAuthentication();

        // Serve static web assets (e.g. /portal) regardless of Scalar being enabled.
        app.UseStaticFiles();

        // Hangfire dashboard. Requires Hangfire itself to be enabled; additionally toggled by "Hangfire:Dashboard:Enable".
        // Access is restricted to the users listed in "Hangfire:Dashboard:AdminUserNames".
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
                Authorization = [new HangfireDashboardAuthorizationFilter(hangfireOptions.Dashboard.AdminUserNames)],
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

        app.MapPortalEndpoints();

        return app;
    }
}