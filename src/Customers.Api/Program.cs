using Customers.Api.Domain;
using Customers.Api.Features.Auth.Login;
using Customers.Api.Features.Auth.Logout;
using Customers.Api.Features.Auth.Refresh;
using Customers.Api.Features.GetCustomerById;
using Customers.Api.Features.RegisterCustomer;
using Customers.Api.Features.SeedDemoCustomers;
using Customers.Api.Infrastructure;
using Customers.Api.Infrastructure.Logging;
using Customers.Api.Infrastructure.RateLimiting;
using Customers.Api.Infrastructure.Security;
using Customers.Api.Infrastructure.Seed;

using MassTransit;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

using RabbitMQ.Client;

using Serilog;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, config) => config
    // Config may set only MinimumLevel: a sink added via config would bypass CpfMaskingFormatter.
    .ReadFrom.Configuration(ctx.Configuration)
    .Destructure.With(new SensitiveDataDestructuringPolicy())
    .Destructure.With(new CpfDestructuringPolicy())
    // Last line of defence: masks any CPF in the final text, including EF Core and exception messages.
    .WriteTo.Console(new CpfMaskingFormatter(new RenderedCompactJsonFormatter())));

builder.Services.AddDbContext<CustomersDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Customers"))
        // SQL Server unique-violation messages carry the key value (the CPF), so keep them out of Error logs.
        .ConfigureWarnings(w => w.Log(
            (CoreEventId.SaveChangesFailed, LogLevel.Debug), (RelationalEventId.CommandError, LogLevel.Debug))));

var rabbitHost = builder.Configuration["RabbitMq:Host"]
    ?? throw new InvalidOperationException("RabbitMq:Host is not configured");
var rabbitUser = builder.Configuration["RabbitMq:Username"]
    ?? throw new InvalidOperationException("RabbitMq:Username is not configured");
var rabbitPassword = builder.Configuration["RabbitMq:Password"]
    ?? throw new InvalidOperationException("RabbitMq:Password is not configured");

builder.Services.AddMassTransit(x =>
{
    x.AddEntityFrameworkOutbox<CustomersDbContext>(o =>
    {
        o.UseSqlServer();
        o.UseBusOutbox();
    });
    x.UsingRabbitMq((ctx, cfg) =>
    {
        cfg.Host(rabbitHost, "/", h =>
        {
            h.Username(rabbitUser);
            h.Password(rabbitPassword);
        });
        cfg.ConfigureEndpoints(ctx);
    });
});

// MassTransit's own bus check only watches receive endpoints; this service has none, so it never notices a lost broker.
builder.Services.AddHealthChecks()
    .AddDbContextCheck<CustomersDbContext>()
    .AddAsyncCheck("rabbitmq", async ct =>
    {
        var factory = new ConnectionFactory
        {
            HostName = rabbitHost,
            UserName = rabbitUser,
            Password = rabbitPassword,
            RequestedConnectionTimeout = TimeSpan.FromSeconds(3),
        };
        try
        {
            await using var connection = await factory.CreateConnectionAsync(ct);
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return HealthCheckResult.Unhealthy($"RabbitMQ unreachable: {ex.GetType().Name}");
        }
    });

builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.Configure<PasswordHasherOptions>(o => o.IterationCount = PasswordHashing.IterationCount);
builder.Services.AddSingleton<IPasswordHasher<Customer>, PasswordHasher<Customer>>();
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection("Jwt"));
builder.Services.AddOptions<PasswordBreachCheckOptions>()
    .Bind(builder.Configuration.GetSection("PasswordBreachCheck"))
    .Validate(o => o.TimeoutSeconds > 0, "PasswordBreachCheck:TimeoutSeconds must be > 0")
    .ValidateOnStart();
builder.Services.AddHttpClient<IBreachedPasswordChecker, HibpPasswordChecker>(c =>
{
    c.BaseAddress = new Uri("https://api.pwnedpasswords.com/");
    c.DefaultRequestHeaders.UserAgent.ParseAdd("lastro-customers");
})
// The request URL carries the SHA-1 prefix of the password; default HttpClient logging would write it.
.RemoveAllLoggers();
builder.Services.AddSingleton(sp =>
{
    var path = sp.GetRequiredService<IOptions<JwtOptions>>().Value.PrivateKeyPath;
    // Relative paths resolve against the content root, not the working directory.
    var full = string.IsNullOrWhiteSpace(path) ? path : Path.GetFullPath(path, builder.Environment.ContentRootPath);
    return RsaKeyLoader.LoadPrivate(full);
});
builder.Services.AddSingleton<JwtTokenIssuer>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
// Verifies with the public part of the signing key this service already loads; no extra config.
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<RsaSecurityKey, IOptions<JwtOptions>>((o, key, jwt) =>
    {
        o.MapInboundClaims = false;
        o.IncludeErrorDetails = false; // don't tell callers which check failed
        o.TokenValidationParameters = JwtValidation.Parameters(jwt.Value, key);
    });
builder.Services.AddAuthorization();
builder.Services.AddScoped<ICustomerRepository, CustomerRepository>();
builder.Services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
builder.Services.AddSingleton<IRefreshTokenGenerator, CryptoRefreshTokenGenerator>();
builder.Services.AddSingleton<DummyPasswordHash>();
builder.Services.AddScoped<LoginHandler>();
builder.Services.AddScoped<RefreshHandler>();
builder.Services.AddScoped<LogoutHandler>();
builder.Services.AddScoped<RegisterCustomerHandler>();
builder.Services.AddScoped<GetCustomerByIdHandler>();
builder.Services.AddScoped<DemoCustomersSeeder>();
builder.Services.AddHostedService<DemoSeedHostedService>();

var registerLimit = builder.Configuration.GetSection("RateLimiting:Register").Get<RegisterRateLimitOptions>()
    ?? new RegisterRateLimitOptions();
var loginLimit = builder.Configuration.GetSection("RateLimiting:Login").Get<LoginRateLimitOptions>()
    ?? new LoginRateLimitOptions();
var refreshLimit = builder.Configuration.GetSection("RateLimiting:Refresh").Get<RefreshRateLimitOptions>()
    ?? new RefreshRateLimitOptions();
builder.Services.AddRateLimiter(o =>
{
    // One shared handler: the fallback Retry-After must cover the longest window of any policy.
    o.OnRejected = RateLimitPolicies.OnRejected(Math.Max(registerLimit.WindowSeconds, Math.Max(loginLimit.WindowSeconds, refreshLimit.WindowSeconds)));
    o.AddPolicy(RateLimitPolicies.Register, ctx => RateLimitPolicies.RegisterPartition(ctx, registerLimit));
    o.AddPolicy(RateLimitPolicies.Login, ctx => RateLimitPolicies.LoginPartition(ctx, loginLimit));
    o.AddPolicy(RateLimitPolicies.Refresh, ctx => RateLimitPolicies.RefreshPartition(ctx, refreshLimit));
});

// Trust X-Forwarded-For only from configured proxies; the defaults trust loopback and would allow IP spoofing.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
    ForwardedHeadersSetup.Configure(
        o, builder.Configuration.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? []));

var app = builder.Build();

// Fail fast at startup if the embedded password blocklist is missing, instead of on the first registration.
_ = CommonPasswords.Contains(string.Empty);

// Fail fast if the JWT private key is missing or invalid. After Build() so `dotnet ef` (which stops at Build) needs no key.
_ = app.Services.GetRequiredService<JwtTokenIssuer>();

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapRegisterCustomer();
app.MapLogin();
app.MapRefresh();
app.MapLogout();
app.MapGetCustomerById();

app.Run();
