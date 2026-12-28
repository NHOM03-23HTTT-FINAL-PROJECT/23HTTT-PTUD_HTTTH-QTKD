using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Microsoft.AspNetCore.Http.Features;
using QTKD.Api.Authentication;
using QTKD.Api.BackgroundServices;
using QTKD.Application.Features.Customers;
using QTKD.Infrastructure.Customers;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Notifications;
using QTKD.Application.Features.Audit;
using QTKD.Application.Features.Areas;
using QTKD.Domain.Contracts;
using QTKD.Api.Authorization;
using QTKD.Application.Features.ContractApprovals;
using QTKD.Application.Features.Workflows;
using QTKD.Application.Features.Identity;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Identity;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using QTKD.Application.Features.Signatures;
using QTKD.Infrastructure.Signatures;
using TokenOptions = QTKD.Application.Features.Identity.TokenOptions;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 21 * 1024 * 1024);
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true).AddEnvironmentVariables();
builder.Logging.AddSimpleConsole(options =>
{
    options.SingleLine = true;
    options.TimestampFormat = "HH:mm:ss ";
});
builder.Services.AddOptions<TokenOptions>().BindConfiguration("Jwt").ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddOptions<DatabaseOptions>().BindConfiguration("ConnectionStrings").ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddSingleton(TimeProvider.System);

// One translator for the whole app. The options lambda runs per request scope; a new translator each time
// makes EF build a new internal service provider per request and throw ManyServiceProvidersCreatedWarning
// after 20, which turned every later request into 500 SYSTEM_ERROR.
var enumNames = QtkdPersistence.EnumNames;
builder.Services.AddIdentityCore<UserAccount>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 12;
    options.Password.RequireUppercase = options.Password.RequireLowercase = options.Password.RequireDigit = options.Password.RequireNonAlphanumeric = true;
}).AddUserStore<UserAccountStore>();
builder.Services.AddScoped<IPasswordHasher<UserAccount>, BcryptPasswordHasher>();
builder.Services.AddScoped<IAccessTokenIssuer, TokenIssuer>();
builder.Services.AddScoped<RequestIdentity>();
builder.Services.AddScoped<IIdentityService, IdentityService>();
builder.Services.AddScoped<PasswordRecoveryService>();
builder.Services.AddOptions<PasswordRecoveryMailOptions>().BindConfiguration("PasswordRecovery:Smtp")
    .Validate(options => options.IsValid(), "Password recovery SMTP configuration is incomplete.").ValidateOnStart();
builder.Services.AddSingleton<IPasswordRecoveryMailSender, SmtpPasswordRecoveryMailSender>();
builder.Services.AddSingleton<PasswordRecoveryQueue>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<PasswordRecoveryQueue>());
builder.Services.AddAuthOpenApi();
builder.Services.AddOutputsOpenApi();
builder.Services.AddPaymentsOpenApi();
builder.Services.AddScoped<ContractApprovalService>();
builder.Services.AddSingleton<WorkflowEngine>();
builder.Services.AddScoped<ContractCoordinationService>();
builder.Services.AddScoped<ApprovalAssignmentService>();
builder.Services.AddScoped<IContractApprovalEngine, ContractApprovalEngine>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddSingleton<Microsoft.Extensions.Options.IOptionsChangeTokenSource<JwtBearerOptions>>(
    new Microsoft.Extensions.Options.ConfigurationChangeTokenSource<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, builder.Configuration.GetSection("Jwt")));
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme).Configure<IConfiguration>((options, configuration) =>
{
    options.MapInboundClaims = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = configuration["Jwt:Issuer"] ?? "qtkd-api",
        ValidateAudience = true, ValidAudience = configuration["Jwt:Audience"] ?? "qtkd-web",
        ValidateLifetime = true, RequireExpirationTime = true, RequireSignedTokens = true,
        ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Jwt:SigningKey"] ?? "")),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256], ClockSkew = TimeSpan.FromSeconds(60), NameClaimType = "sub"
    };
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            if (!Guid.TryParse(context.Principal?.FindFirstValue("sub"), out var userId)
                || !Guid.TryParse(context.Principal?.FindFirstValue("sid"), out var sessionId)) { context.Fail("Invalid token subject/session"); return; }
            try
            {
                var session = await context.HttpContext.RequestServices.GetRequiredService<IIdentityService>().Session(userId, sessionId, false, context.HttpContext.RequestAborted);
                var claims = (ClaimsIdentity)context.Principal!.Identity!;
                foreach (var claim in claims.FindAll("must_change_password").ToArray()) claims.RemoveClaim(claim);
                claims.AddClaim(new("must_change_password", session.User.MustChangePassword ? "true" : "false"));
            }
            catch (IdentityFailure error) when (error.Status == 401) { context.HttpContext.Items["auth-error"] = error.Code; context.Fail("Session ended"); }
        },
        OnChallenge = async context =>
        {
            context.HandleResponse(); context.Response.StatusCode = 401; context.Response.Headers.WWWAuthenticate = "Bearer";
            await context.Response.WriteAsJsonAsync(new { code = context.HttpContext.Items["auth-error"] as string ?? "SESSION_ENDED", traceId = context.HttpContext.TraceIdentifier });
        },
        OnForbidden = context =>
        {
            context.Response.StatusCode = 403;
            return context.Response.WriteAsJsonAsync(new { code = context.HttpContext.User.FindFirstValue("must_change_password") == "true" ? "PASSWORD_CHANGE_REQUIRED" : "FORBIDDEN", traceId = context.HttpContext.TraceIdentifier });
        }
    };
});
builder.Services.AddScoped<IAuthorizationHandler, IdentityPolicyHandler>();
builder.Services.AddScoped<IAuthorizationHandler, BusinessReadyHandler>();
builder.Services.AddScoped<IAuthorizationHandler, ResourceAccessHandler>();
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().AddRequirements(new BusinessReady()).Build();
    foreach (var code in PermissionCatalog.Codes) options.AddPolicy(code, policy => policy.RequireAuthenticatedUser().AddRequirements(new BusinessReady(), new PermissionRequirement(code)));
    options.AddPolicy("ResourceAccess", policy => policy.RequireAuthenticatedUser().AddRequirements(new BusinessReady(), new ResourceRequirement()));
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.OnRejected = (context, ct) => new ValueTask(context.HttpContext.Response.WriteAsJsonAsync(
        new { code = "RATE_LIMITED", traceId = context.HttpContext.TraceIdentifier }, ct));
    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("password-recovery", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
var allowedOrigins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy.WithOrigins(allowedOrigins)
    .WithExposedHeaders("X-QTKD-Handover").WithMethods("GET", "POST", "PUT", "PATCH", "DELETE").WithHeaders("Content-Type", "Authorization", "X-QTKD-CSRF", "Idempotency-Key").AllowCredentials()));

builder.Services.AddDataProtection();
builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
});
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = 21 * 1024 * 1024);
builder.Services.AddScoped<ICurrentActor, CurrentActor>();
builder.Services.AddScoped<IContractFileStorage>(_ => new ContractFileStorage(
    Path.GetFullPath(builder.Configuration["Storage:Root"] ?? Path.Combine(builder.Environment.ContentRootPath, ".data", "uploads"))));
builder.Services.AddScoped<ContractService>();
builder.Services.AddScoped<QTKD.Application.Features.Contracts.Renewals.ContractRenewalService>();
builder.Services.AddScoped<ContractWithdrawalService>();
builder.Services.AddScoped<AppendixService>();
builder.Services.AddScoped<ContractAreaService>();
builder.Services.AddScoped<QTKD.Application.Features.ContractExits.ContractExitService>();
builder.Services.AddScoped<QTKD.Application.Features.Drafts.DocumentDraftService>();
builder.Services.AddScoped<QTKD.Application.Features.Drafts.IDraftScope, ContractDraftScope>();
builder.Services.AddScoped<QTKD.Application.Features.Drafts.IDraftScope, QTKD.Application.Features.Areas.AreaDraftScope>();
builder.Services.AddScoped<QTKD.Application.Features.Drafts.IDraftScope, QTKD.Application.Features.Customers.CustomerDraftScope>();
builder.Services.AddScoped<QTKD.Application.Features.Drafts.IDraftScope, QTKD.Application.Features.Prices.PriceDraftScope>();
builder.Services.AddScoped<QTKD.Application.Features.Drafts.IDraftScope, QTKD.Application.Features.Outputs.OutputDraftScope>();
builder.Services.AddScoped<QTKD.Application.Features.Pricing.PriceListService>();
builder.Services.AddScoped<IOutputRepository, OutputRepository>();
builder.Services.AddScoped<QTKD.Application.Features.ContractExits.IContractExitBasis, ContractExitBasisRepository>();
builder.Services.AddScoped<QTKD.Application.Features.Outputs.OutputService>();
builder.Services.AddScoped<QTKD.Application.Features.Pricing.PriceConfirmationService>();
builder.Services.AddScoped<QTKD.Application.Features.Payments.PaymentCancellationService>();
builder.Services.AddScoped<QTKD.Application.Features.Pricing.PriceLookupService>();
builder.Services.AddScoped<QTKD.Application.Features.Pricing.PriceApprovalService>();
builder.Services.AddScoped<QTKD.Application.Features.ContractApprovals.IApprovalGuard, QTKD.Application.Features.Pricing.PriceApprovalGuard>();
builder.Services.AddSingleton<QTKD.Application.Common.Interfaces.IPriceMailSender, QTKD.Infrastructure.Signatures.PriceMailSender>();
builder.Services.AddScoped<EffectiveContractService>();
builder.Services.AddScoped<BillingDossierService>();
builder.Services.AddScoped<ContractVolumeService>();
builder.Services.AddScoped<SigningService>();
builder.Services.AddScoped<IBoardSignApproval, BoardSignApproval>();
builder.Services.AddScoped<QTKD.Application.Features.Payments.PaymentWorkflowService>();
builder.Services.AddScoped<QTKD.Application.Features.Payments.PaymentSigningService>();
builder.Services.AddSingleton<IPaymentPdfRenderer, QTKD.Infrastructure.Reports.PaymentPdfRenderer>();
builder.Services.AddSingleton<ISigningPdfRenderer, QTKD.Infrastructure.Reports.SigningPdfRenderer>();
builder.Services.AddSingleton(sp => sp.GetRequiredService<IConfiguration>().GetSection("Signing").Get<SigningOptions>() ?? new SigningOptions());
// The existing OTP relay can also deliver signing mail. An explicit SigningMail section owns
// all signing-mail settings when present, so credentials are never mixed across two relays.
builder.Services.AddOptions<SigningMailOptions>().Configure<IConfiguration, IHostEnvironment>((options, configuration, environment) =>
{
    configuration.GetSection(configuration.GetSection("SigningMail").Exists() ? "SigningMail" : "PasswordRecovery:Smtp").Bind(options);
    options.PrintLinksToConsole = environment.IsDevelopment() && configuration.GetValue<bool>("Signing:DevelopmentPrintLinks");
    if (options.PrintLinksToConsole) options.Enabled = true;
});
builder.Services.AddSingleton<ISigningMailSender>(sp => sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<SigningMailOptions>>().Value.PrintLinksToConsole
    ? new DevelopmentSigningMailSender(sp.GetRequiredService<ILogger<DevelopmentSigningMailSender>>())
    : new SmtpSigningMailSender(sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<SigningMailOptions>>()));
if (!builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddHostedService<SigningMailWorker>();
    builder.Services.AddHostedService<PaymentSigningWorker>();
    builder.Services.AddHostedService<ContractLifecycleWorker>();
    builder.Services.AddHostedService<QTKD.Infrastructure.Contracts.ContractDeliveryWorker>();
    builder.Services.AddHostedService<QTKD.Infrastructure.Payments.PaymentNoticeWorker>();
}
builder.Services.AddQtkdPersistence(
    sp => sp.GetRequiredService<IConfiguration>().GetConnectionString("Identity") ?? throw new InvalidOperationException("ConnectionStrings:Identity is required."),
    enumNames);
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<QTKD.Application.Features.Payments.PaymentService>();
builder.Services.AddScoped<QTKD.Application.Features.Payments.PaymentRevisionService>();
builder.Services.AddScoped<QTKD.Application.Features.Payments.PaymentApprovalService>();
builder.Services.AddScoped<QTKD.Application.Features.Payments.PaymentIssueService>();
builder.Services.AddScoped<QTKD.Application.Features.Dashboard.SalesDashboardService>();
builder.Services.AddScoped<QTKD.Application.Features.Dashboard.SalesManagerDashboardService>();
builder.Services.AddScoped<QTKD.Application.Features.Dashboard.AccountingDashboardService>();
builder.Services.AddScoped<QTKD.Application.Features.Dashboard.LegalDashboardService>();
builder.Services.AddScoped<QTKD.Application.Features.Dashboard.BoardDashboardService>();
builder.Services.AddScoped<QTKD.Application.Features.Dashboard.AdminActivityService>();
builder.Services.AddScoped<QTKD.Application.Features.Dashboard.OperationsStaffDashboardService>();
builder.Services.AddScoped<QTKD.Application.Features.Dashboard.OperationsManagerDashboardService>();
builder.Services.AddScoped<ICustomerStatusSource, PostgresCustomerStatusSource>();
builder.Services.AddScoped<CustomerContractLookupService>();
builder.Services.AddScoped<CustomerService>();
builder.Services.AddScoped<CustomerHistoryService>();
builder.Services.AddScoped<QTKD.Application.Features.Prices.PriceVersionService>();
builder.Services.AddScoped<QTKD.Application.Features.Prices.IPriceRepository, QTKD.Infrastructure.Repositories.PriceRepository>();
builder.Services.AddOptions<QTKD.Infrastructure.Pricing.PriceEffectivityOptions>().BindConfiguration("Pricing:Effectivity");
if (builder.Configuration.GetValue("Pricing:Effectivity:Enabled", !builder.Environment.IsEnvironment("Testing")))
    builder.Services.AddHostedService<QTKD.Infrastructure.Pricing.PriceEffectivityWorker>();
builder.Services.AddOptions<NotificationDeliveryOptions>().BindConfiguration("Notifications:Delivery")
    .Validate(o => o.BatchSize is >= 1 and <= 1000 && o.PollSeconds is >= 1 and <= 300,
        "Notification delivery batch size or polling interval is invalid.").ValidateOnStart();
builder.Services.AddHostedService<NotificationDeliveryWorker>();
builder.Services.AddScoped<AuditLogService>();
builder.Services.AddScoped<AreasService>();
builder.Services.AddScoped<QTKD.Application.Features.Areas.Import.AreaImportService>();
builder.Services.AddScoped<IAreaImportRepository, QTKD.Infrastructure.Repositories.AreaImportRepository>();
builder.Services.AddSingleton<IAreaImportWorkbook, QTKD.Infrastructure.Reports.AreaImportWorkbook>();
builder.Services.AddHttpClient<IAreaGeocoder, QTKD.Infrastructure.Reports.NominatimGeocoder>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Geocoding:BaseUrl"] ?? "https://nominatim.openstreetmap.org/");
    client.Timeout = TimeSpan.FromSeconds(10);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("QTKD-ERP/1.0");
});

var app = builder.Build();
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["Cache-Control"] = "no-store";
    context.Response.Headers["X-Correlation-ID"] = context.TraceIdentifier;
    try { await next(context); }
    catch (BusinessException error)
    {
        context.Response.StatusCode = error.Status;
        var body = System.Text.Json.JsonSerializer.SerializeToNode(error.Details ?? new { }, System.Text.Json.JsonSerializerOptions.Web)!.AsObject();
        body["code"] = error.Code;
        await context.Response.WriteAsJsonAsync(body);
    }
    catch (NpgsqlException error)
    {
        app.Logger.LogError(error, "DB_ERROR: Postgres driver error");
        context.Response.StatusCode = 500;
        await context.Response.WriteAsJsonAsync(new { code = "SYSTEM_ERROR", traceId = context.TraceIdentifier });
    }
    catch (ReviewFailure error)
    {
        context.Response.StatusCode = error.Status;
        await context.Response.WriteAsJsonAsync(new { code = error.Code, traceId = context.TraceIdentifier });
    }
    catch (IdentityFailure error)
    {
        context.Response.StatusCode = error.Status;
        await context.Response.WriteAsJsonAsync(new { code = error.Code, remainingAttempts = error.RemainingAttempts, lockedUntil = error.LockedUntil, traceId = context.TraceIdentifier });
    }
    catch (ArgumentException error)
    {
        context.Response.StatusCode = 400;
        await context.Response.WriteAsJsonAsync(new { code = "VALIDATION", message = error.Message, traceId = context.TraceIdentifier });
    }
    // Npgsql's execution strategy wraps transient database failures in InvalidOperationException.
    catch (InvalidOperationException error) when ((error.InnerException is DbUpdateException update ? update.InnerException : error.InnerException) is NpgsqlException or TimeoutException)
    {
        app.Logger.LogError(error, "DB_UNAVAILABLE: transient database failure {TraceId}", context.TraceIdentifier);
        context.Response.StatusCode = 503;
        await context.Response.WriteAsJsonAsync(new { code = "DATABASE_UNAVAILABLE", traceId = context.TraceIdentifier });
    }
    catch (InvalidOperationException error)
    {
        context.Response.StatusCode = 400;
        await context.Response.WriteAsJsonAsync(new { code = "BUSINESS_RULE_VIOLATION", message = error.Message, traceId = context.TraceIdentifier });
    }
    catch (KeyNotFoundException error)
    {
        context.Response.StatusCode = 404;
        await context.Response.WriteAsJsonAsync(new { code = "NOT_FOUND", message = error.Message, traceId = context.TraceIdentifier });
    }
    catch (DbUpdateConcurrencyException)
    {
        context.Response.StatusCode = 409;
        await context.Response.WriteAsJsonAsync(new { code = "CONCURRENCY_CONFLICT", message = "Dữ liệu đã bị thay đổi bởi người khác. Vui lòng tải lại trang.", traceId = context.TraceIdentifier });
    }
    catch (Exception error)
    {
        // Never log raw provider exceptions: they may contain connection details or SQL values.
        app.Logger.LogError(error, "REQUEST_FAILED {ExceptionType}: {ErrorMessage} {TraceId}", error.GetType().Name, error.Message, context.TraceIdentifier);
        context.Response.StatusCode = 500;
        await context.Response.WriteAsJsonAsync(new { code = "SYSTEM_ERROR", message = error.Message, traceId = context.TraceIdentifier });
    }
});
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "QTKD Authentication API");
        options.SwaggerEndpoint("/openapi/outputs.json", "QTKD Outputs API");
        options.SwaggerEndpoint("/openapi/payments.json", "QTKD Payments API");
    });
}
app.UseCors();
app.UseAuthentication();
var temporaryPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
{ "/api/v1/auth/login", "/api/v1/auth/session", "/api/v1/auth/activity", "/api/v1/auth/refresh", "/api/v1/auth/logout", "/api/v1/auth/password/change" };
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true && !temporaryPaths.Contains(context.Request.Path) && context.User.FindFirstValue("must_change_password") == "true")
    {
        context.Response.StatusCode = 403;
        await context.Response.WriteAsJsonAsync(new { code = "PASSWORD_CHANGE_REQUIRED", traceId = context.TraceIdentifier });
        return;
    }
    await next(context);
});
app.UseAuthorization();

app.UseRateLimiter();

app.MapGet("/health/live", () => Results.Ok(new { status = "up" })).AllowAnonymous();
app.MapControllers();
app.MapGet("/api/health", () => Results.Ok(new { status = "ok", database = "not-checked" })).AllowAnonymous();
app.Run();

public partial class Program;
