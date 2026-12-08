using System.Globalization;
using System.Threading.RateLimiting;
using CodeViva.Api.Data;
using CodeViva.Api.Services;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

string contentRoot = Directory.Exists(Path.Combine(Directory.GetCurrentDirectory(), "wwwroot"))
    ? Directory.GetCurrentDirectory()
    : (Directory.Exists(Path.Combine(AppContext.BaseDirectory, "wwwroot"))
        ? AppContext.BaseDirectory
        : Directory.GetCurrentDirectory());

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = contentRoot
});

if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddUserSecrets<Program>(optional: true);
}

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

string connectionString = ResolveSqliteConnectionString(builder.Configuration);
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(connectionString));

builder.Services.Configure<AiOptions>(builder.Configuration.GetSection(AiOptions.SectionName));
var aiOptions = builder.Configuration.GetSection(AiOptions.SectionName).Get<AiOptions>() ?? new AiOptions();

if (aiOptions.UseMock)
{
    builder.Services.AddScoped<IAiService, MockAiService>();
}
else
{
    builder.Services.AddHttpClient<IAiService, LlmAiService>(client =>
    {
        client.Timeout = TimeSpan.FromSeconds(Math.Clamp(aiOptions.TimeoutSeconds, 5, 120));
    });
}

// Rate limiting for endpoints that call the AI service.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter =
                ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }

        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsJsonAsync(
            new { error = "Too many AI requests. Please wait a minute and try again." },
            cancellationToken);
    };

    options.AddPolicy("ai-endpoints", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // Azure App Service proxies requests from an internal non-loopback address.
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAngular", policy =>
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod());
});

var app = builder.Build();

// Apply any pending EF Core migrations safely on startup.
using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Database.Migrate();

        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WEBSITE_SITE_NAME")))
        {
            // Avoid WAL file-locking issues on Azure App Service's network-mounted /home share.
            db.Database.ExecuteSqlRaw("PRAGMA journal_mode=DELETE; PRAGMA busy_timeout=5000;");
        }
    }
    catch (Exception ex)
    {
        logger.LogCritical(ex, "Database migration failed during startup.");
        throw;
    }
}

// Global error handling: return clean JSON without leaking stack traces or code.
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
        var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        if (exception is not null)
        {
            logger.LogError(exception, "Unhandled error processing {Method} {Path}", context.Request.Method, context.Request.Path);
        }

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new { error = "An unexpected server error occurred." });
    });
});

app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

var noCacheIndexOptions = new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        if (string.Equals(ctx.File.Name, "index.html", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers.CacheControl = "no-cache, no-store, must-revalidate";
        }
    }
};

app.UseDefaultFiles();
app.UseStaticFiles(noCacheIndexOptions);

app.UseCors("AllowAngular");
app.UseRateLimiter();

app.MapControllers();
app.MapFallback("/api/{**slug}", () =>
    Results.NotFound(new { error = "API endpoint not found." }));
app.MapFallbackToFile("index.html", noCacheIndexOptions);

app.Run();

static string ResolveSqliteConnectionString(IConfiguration configuration)
{
    string? configured = configuration.GetConnectionString("DefaultConnection");
    bool isRunningOnAzure = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WEBSITE_SITE_NAME"));

    if (isRunningOnAzure &&
        (string.IsNullOrWhiteSpace(configured) || configured.Equals("Data Source=codeviva.db", StringComparison.OrdinalIgnoreCase)))
    {
        string homeDir = Environment.GetEnvironmentVariable("HOME")
            ?? (OperatingSystem.IsWindows() ? AppContext.BaseDirectory : "/home");
        string dataDir = Path.Combine(homeDir, "data");
        Directory.CreateDirectory(dataDir);
        string dbPath = Path.Combine(dataDir, "codeviva.db");
        return $"Data Source={dbPath};Pooling=False;Default Timeout=30";
    }

    return string.IsNullOrWhiteSpace(configured) ? "Data Source=codeviva.db" : configured;
}
