using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using FitPlan.Api;
using FitPlan.Api.Auth;
using FitPlan.Api.Data;
using FitPlan.Api.Domain;
using FitPlan.Api.Endpoints;
using FitPlan.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// Le richieste dell'API sono piccole: niente upload, body limitato a 64 KB.
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 64 * 1024);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<FitPlanDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Default") ?? "Data Source=fitplan.db"));

// --- JWT ---
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.Section));
var jwt = builder.Configuration.GetSection(JwtOptions.Section).Get<JwtOptions>() ?? new JwtOptions();
JwtOptions.EnsureSafe(jwt, builder.Environment);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.MapInboundClaims = false;
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = jwt.Issuer,
        ValidAudience = jwt.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        NameClaimType = "name",
        RoleClaimType = "role",
        ClockSkew = TimeSpan.FromMinutes(1),
    };
    // Il token vale finché l'utente esiste, è attivo e ha ancora lo stesso ruolo
    // (dopo il reset notturno i vecchi token di utenti ricreati con altri id smettono di funzionare).
    o.Events = new JwtBearerEvents
    {
        OnTokenValidated = async ctx =>
        {
            var db = ctx.HttpContext.RequestServices.GetRequiredService<FitPlanDbContext>();
            var sub = ctx.Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub);
            var email = ctx.Principal?.FindFirstValue(JwtRegisteredClaimNames.Email);
            var role = ctx.Principal?.FindFirstValue("role");
            var ok = int.TryParse(sub, out var id)
                     && Enum.TryParse<UserRole>(role, out var r)
                     && await db.Users.AsNoTracking().AnyAsync(u => u.Id == id && u.Email == email && u.IsActive && u.Role == r);
            if (!ok) ctx.Fail("Utente non più valido");
        },
    };
});
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policies.Professional, p => p.RequireRole(nameof(UserRole.Professional)));

// --- Dietro un proxy (Render, Fly, Azure) l'IP del client arriva in X-Forwarded-For ---
var trustProxy = builder.Configuration.GetValue<bool>("Proxy:TrustForwardedHeaders");
if (trustProxy)
{
    builder.Services.Configure<ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        o.ForwardLimit = 1; // solo l'hop aggiunto dal proxy della piattaforma
        o.KnownIPNetworks.Clear();
        o.KnownProxies.Clear();
    });
}

// --- Rate limiting: login, scritture e reset della demo ---
static string ClientIp(HttpContext ctx) => ctx.Connection.RemoteIpAddress?.ToString() ?? "anon";
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(ClientIp(ctx),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy("reset", ctx => RateLimitPartition.GetFixedWindowLimiter("global",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 3, Window = TimeSpan.FromMinutes(10) }));
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
        HttpMethods.IsGet(ctx.Request.Method) || HttpMethods.IsHead(ctx.Request.Method)
            ? RateLimitPartition.GetNoLimiter("read")
            : RateLimitPartition.GetFixedWindowLimiter(ClientIp(ctx),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 90, Window = TimeSpan.FromMinutes(1) }));
});

builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.AddProblemDetails();

builder.Services.AddScoped<PasswordService>();
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<AccessGuard>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<ClientService>();
builder.Services.AddScoped<NutritionService>();
builder.Services.AddScoped<TrainingService>();
builder.Services.AddScoped<DemoSeeder>();
builder.Services.Configure<DemoOptions>(builder.Configuration.GetSection(DemoOptions.Section));
builder.Services.AddHostedService<NightlyResetService>();
// La pagina di attesa sul sito del portfolio interroga /health mentre la demo si riavvia.
var loaderOrigins = builder.Configuration.GetSection("Demo:LoaderOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddPolicy("loader", p => p.WithOrigins(loaderOrigins).WithMethods("GET")));
builder.Services.AddHealthChecks().AddDbContextCheck<FitPlanDbContext>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new OpenApiInfo { Title = "FitPlan Demo API", Version = "v1", Description = "API REST del gestionale dimostrativo per nutrizionisti e personal trainer. Dati di fantasia." });
    o.AddSecurityDefinition("bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT",
        Description = "Token ottenuto da POST /api/auth/login",
    });
    o.AddSecurityRequirement(doc => new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("bearer", doc)] = [] });
});

var app = builder.Build();

if (trustProxy) app.UseForwardedHeaders();

// Errori di dominio → ProblemDetails con lo status corretto; nessun dettaglio interno al client.
app.UseExceptionHandler(e => e.Run(async ctx =>
{
    var ex = ctx.Features.Get<IExceptionHandlerFeature>()?.Error;
    var (status, detail) = ex switch
    {
        DomainException d => (d.StatusCode, d.Message),
        BadHttpRequestException b => (b.StatusCode, "Richiesta non valida"),
        _ => (500, "Errore imprevisto"),
    };
    ctx.Response.StatusCode = status;
    await Results.Problem(detail, statusCode: status).ExecuteAsync(ctx);
}));

app.Use(SecurityHeaders.Apply);

using (var scope = app.Services.CreateScope())
    await scope.ServiceProvider.GetRequiredService<DemoSeeder>().EnsureSeededAsync();

app.UseSwagger();
app.UseSwaggerUI(o => o.DocumentTitle = "FitPlan Demo API");
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapFitPlanApi();
app.MapHealthChecks("/health").DisableRateLimiting().RequireCors("loader");

app.Run();

public partial class Program;
