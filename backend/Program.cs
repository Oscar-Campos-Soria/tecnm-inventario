using System.Text;
using FluentValidation;
using Mediator;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.IdentityModel.Tokens;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Middleware;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Common.Storage;
using TecnmInventario.Api.Data;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Authorization;
using TecnmInventario.Api.Features.Documents;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Deletion;
using TecnmInventario.Api.Features.Auth.Shared;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

// QuestPDF Community: gratis para instituciones públicas/educativas y organizaciones con
// ingresos menores a 1 M USD (https://www.questpdf.com/license/). El TecNM califica.
QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

builder.Services.AddDbContext<TecnmInventarioDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

builder.Services.AddMediator(options =>
{
    options.ServiceLifetime = ServiceLifetime.Scoped;
});
builder.Services.AddValidatorsFromAssembly(typeof(Program).Assembly);
builder.Services.AddBusinessPipeline();

builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
builder.Services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();

builder.Services.Configure<AuthOptions>(builder.Configuration.GetSection(AuthOptions.SectionName));
builder.Services.AddScoped<IAuthCookieWriter, AuthCookieWriter>();
builder.Services.AddScoped<IAuthSessionIssuer, AuthSessionIssuer>();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();

builder.Services.Configure<FileStorageOptions>(builder.Configuration.GetSection(FileStorageOptions.SectionName));
// Storage:LocalPath puede ser relativa (recomendado): se resuelve contra el
// ContentRoot de la API para no depender de rutas absolutas de la máquina.
builder.Services.PostConfigure<FileStorageOptions>(options =>
    options.LocalPath = StoragePathResolver.Resolve(
        options.LocalPath, builder.Environment.ContentRootPath));
builder.Services.AddSingleton<IFileStorageService, LocalDiskFileStorageService>();

var jwtSecret = builder.Configuration["Jwt:Secret"] ?? string.Empty;
var jwtIssuer = builder.Configuration["Jwt:Issuer"]
    ?? throw new InvalidOperationException("Falta configurar Jwt:Issuer en user-secrets.");
var jwtAudience = builder.Configuration["Jwt:Audience"]
    ?? throw new InvalidOperationException("Falta configurar Jwt:Audience en user-secrets.");

var authOptions = builder.Configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>() ?? new AuthOptions();

// Falla al arrancar (no en la primera petición) si la configuración de
// seguridad es insegura: secreto JWT débil o de ejemplo, o cookies sin Secure
// fuera de Development.
SecurityStartupValidator.Validate(jwtSecret, builder.Environment.IsDevelopment(), authOptions.CookieSecure);

var externalCookiePolicy = authOptions.CookieSecure ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;

var authentication = builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        // La SPA manda el JWT en la cookie HttpOnly; el header Bearer se
        // conserva para curl y tests.
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (string.IsNullOrEmpty(context.Request.Headers.Authorization) &&
                    context.Request.Cookies.TryGetValue(AuthCookies.AccessToken, out var token))
                {
                    context.Token = token;
                }
                return Task.CompletedTask;
            }
        };
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    })
    // Identidad externa de corta vida: OIDC la deja aquí y el callback la
    // consume para abrir la sesión propia.
    .AddCookie(AuthCookies.ExternalScheme, options =>
    {
        options.Cookie.Name = "tecnm_ext";
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = externalCookiePolicy;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(5);
    });

// response_mode=query (no form_post) para que las cookies de correlación
// funcionen con SameSite=Lax también en desarrollo sobre HTTP.
void ConfigureOidc(OpenIdConnectOptions options, string authority, string clientId, string clientSecret, string callbackPath)
{
    options.SignInScheme = AuthCookies.ExternalScheme;
    options.Authority = authority;
    options.ClientId = clientId;
    options.ClientSecret = clientSecret;
    options.ResponseType = "code";
    options.ResponseMode = "query";
    options.UsePkce = true;
    options.CallbackPath = callbackPath;
    options.MapInboundClaims = false;
    options.SaveTokens = false;
    options.Scope.Clear();
    options.Scope.Add("openid");
    options.Scope.Add("profile");
    options.Scope.Add("email");
    options.CorrelationCookie.SameSite = SameSiteMode.Lax;
    options.CorrelationCookie.SecurePolicy = externalCookiePolicy;
    options.NonceCookie.SameSite = SameSiteMode.Lax;
    options.NonceCookie.SecurePolicy = externalCookiePolicy;
}

if (authOptions.Entra.IsConfigured)
{
    authentication.AddOpenIdConnect(AuthCookies.MicrosoftScheme, "Microsoft", options =>
        ConfigureOidc(options,
            $"https://login.microsoftonline.com/{authOptions.Entra.TenantId}/v2.0",
            authOptions.Entra.ClientId, authOptions.Entra.ClientSecret, "/api/auth/signin-microsoft"));
}

if (authOptions.Google.IsConfigured)
{
    authentication.AddOpenIdConnect(AuthCookies.GoogleScheme, "Google", options =>
    {
        ConfigureOidc(options, "https://accounts.google.com",
            authOptions.Google.ClientId, authOptions.Google.ClientSecret, "/api/auth/signin-google");

        // "hd" solo filtra la pantalla de Google; la validación real del
        // dominio está en ExternalLoginCallbackHandler.
        if (!string.IsNullOrEmpty(authOptions.Google.HostedDomain))
        {
            options.Events.OnRedirectToIdentityProvider = context =>
            {
                context.ProtocolMessage.SetParameter("hd", authOptions.Google.HostedDomain);
                return Task.CompletedTask;
            };
        }
    });
}

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddScoped<IRolePermissionService, RolePermissionService>();
builder.Services.AddScoped<IDocumentAccessAuthorizer, DocumentAccessAuthorizer>();
builder.Services.AddScoped<IAuditLogService, AuditLogService>();
builder.Services.AddScoped<ISoftDeleteAuditor, SoftDeleteAuditor>();
builder.Services.AddScoped<TecnmInventario.Api.Features.Assets.Shared.IAssetStatusChanger, TecnmInventario.Api.Features.Assets.Shared.AssetStatusChanger>();
builder.Services.AddScoped<TecnmInventario.Api.Features.Incidents.Shared.IncidentResolver>();
builder.Services.AddScoped<TecnmInventario.Api.Features.BulkImport.Shared.AssetImportChecker>();
// Asistente IA local (servicio "ia"): conversión de archivos para la carga masiva.
builder.Services.Configure<TecnmInventario.Api.Common.Ai.AiOptions>(
    builder.Configuration.GetSection(TecnmInventario.Api.Common.Ai.AiOptions.SectionName));
// 5 min es el tope de la carga masiva (una imagen); el asistente pone su propio límite por petición.
builder.Services.AddHttpClient<TecnmInventario.Api.Common.Ai.ILocalAiClient,
    TecnmInventario.Api.Common.Ai.LocalAiClient>(c => c.Timeout = TimeSpan.FromMinutes(5));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<TecnmInventario.Api.Features.BulkImport.Shared.Ai.AiImportJobs>();
builder.Services.AddScoped<TecnmInventario.Api.Features.BulkImport.Shared.Ai.AiImportProcessor>();
builder.Services.AddHostedService<TecnmInventario.Api.Features.BulkImport.Shared.Ai.AiImportWorker>();
// Asistente ("Pregúntale a la IA"): herramientas de solo lectura sobre queries existentes.
builder.Services.AddSingleton<TecnmInventario.Api.Features.Assistant.Shared.ConversationStore>();
builder.Services.AddSingleton<TecnmInventario.Api.Features.Assistant.Shared.ManualIndex>();
builder.Services.AddScoped<TecnmInventario.Api.Features.Assistant.Shared.AssistantOrchestrator>();
foreach (var tool in typeof(Program).Assembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false }
             && typeof(TecnmInventario.Api.Features.Assistant.Shared.IAssistantTool).IsAssignableFrom(t)))
    builder.Services.AddScoped(typeof(TecnmInventario.Api.Features.Assistant.Shared.IAssistantTool), tool);
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();

builder.Services.Configure<TecnmInventario.Api.Features.Tickets.Shared.TicketOptions>(
    builder.Configuration.GetSection(TecnmInventario.Api.Features.Tickets.Shared.TicketOptions.SectionName));
builder.Services.AddHostedService<TecnmInventario.Api.Features.Tickets.Shared.TicketAutoCloseService>();
builder.Services.AddHostedService<RefreshTokenCleanupService>();

// Producción: pantallas (nginx, :6010) y API (nginx -> api, :6011) en orígenes distintos.
// Solo los orígenes listados pueden llamar con cookies; Content-Disposition se expone
// para que las descargas conserven el nombre del archivo.
var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
if (corsOrigins.Length > 0)
{
    builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
        .WithOrigins(corsOrigins)
        .AllowCredentials()
        .WithHeaders("Content-Type", AuthCookies.CsrfHeader)
        .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
        .WithExposedHeaders("Content-Disposition")));
}

// Detrás de nginx: la IP real llega en X-Forwarded-For. Solo se cree a los proxies de
// las redes configuradas (la red de Docker); sin configurar, se usa la IP de conexión.
var trustedProxyNetworks = builder.Configuration.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? [];
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    options.KnownProxies.Clear();
    options.KnownIPNetworks.Clear();
    foreach (var network in trustedProxyNetworks)
        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
});

// Freno a la fuerza bruta en el login (rate limiter integrado de ASP.NET, sin librerías).
// shortcut: se limita por IP (la real si ForwardedHeaders:KnownNetworks está configurado);
// en una red con NAT compartida habría que sumar un límite por usuario.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(AuthRateLimits.LoginPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = AuthRateLimits.LoginAttemptsPerMinute,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
    options.OnRejected = async (context, ct) =>
    {
        context.HttpContext.Response.Headers.RetryAfter = "60";
        await context.HttpContext.Response.WriteAsJsonAsync(new
        {
            title = "Demasiados intentos",
            status = StatusCodes.Status429TooManyRequests,
            detail = "Demasiados intentos de inicio de sesión. Espera un minuto e intenta de nuevo."
        }, ct);
    };
});





builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

var app = builder.Build();

if (trustedProxyNetworks.Length > 0)
{
    app.UseForwardedHeaders();
}

app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
if (corsOrigins.Length > 0)
{
    app.UseCors();
}
app.UseMiddleware<CsrfMiddleware>();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();

// Salud para el CLI y Docker: API arriba y BD alcanzable. Sin datos del inventario.
app.MapGet("/api/health", async (TecnmInventarioDbContext db, CancellationToken ct) =>
{
    var databaseUp = await db.Database.CanConnectAsync(ct);
    return databaseUp
        ? Results.Ok(new { status = "ok", database = "ok" })
        : Results.Json(new { status = "degradado", database = "sin conexión" }, statusCode: StatusCodes.Status503ServiceUnavailable);
}).AllowAnonymous();

app.Run();
