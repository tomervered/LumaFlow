using System.IO.Compression;
using Microsoft.AspNetCore.ResponseCompression;
using LumaFlow;
using LumaFlow.Configuration;
using LumaFlow.Security;
using LumaFlow.Web;
using System.Threading.RateLimiting;

System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.PerMonitorV2);
if (args.Contains("--verify-capture"))
{
    using var capture = new LumaFlow.Effects.ScreenInputs();
    var watch = System.Diagnostics.Stopwatch.StartNew();
    var frame = capture.Capture(0, null);
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new { ready = frame is not null, width = frame?.Width, height = frame?.Height, milliseconds = watch.Elapsed.TotalMilliseconds, status = capture.Status }));
    if (frame is null) Environment.ExitCode = 2;
    return;
}
if (args.Contains("--verify-package"))
{
    var web = Path.Combine(AppContext.BaseDirectory, "wwwroot");
    var assets = new[] { "index.html", "ui.js", "ui.css", "icon.svg", "manifest.json", "theme-init.js" };
    var report = new
    {
        version = AppOptions.Version,
        runtime = Environment.Version.ToString(),
        displays = System.Windows.Forms.Screen.AllScreens.Length,
        effects = LumaFlow.Effects.EffectFields.Catalog.Length,
        assets = assets.All(f => File.Exists(Path.Combine(web, f)))
    };
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(report));
    if (!report.assets)
        Environment.ExitCode = 2;
    return;
}

var settings = Settings.Load(AppOptions.DataDirectory(args));
var options = AppOptions.Resolve(args, settings);
if (!options.DiagnosticsOnly && !args.Contains("--headless"))
{
    try
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(1) };
        var url = $"http://127.0.0.1:{options.Port}";
        var health = await client.GetFromJsonAsync<System.Text.Json.JsonElement>(url + "/health");
        if (health.TryGetProperty("desktop", out var desktop) && desktop.GetBoolean())
        {
            if (args.Contains("--background")) return;
            var auth = await client.GetFromJsonAsync<System.Text.Json.JsonElement>(url + "/api/bootstrap");
            client.DefaultRequestHeaders.Authorization = new("Bearer", auth.GetProperty("token").GetString());
            await client.PostAsync(url + "/api/desktop/show", null);
            return;
        }
    }
    catch { }
}
settings.Save();
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = [],
    ContentRootPath = AppContext.BaseDirectory,
    WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot")
});
builder.WebHost.UseUrls(options.ListenUrl);
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 131072);
builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole();
builder.Services.AddResponseCompression(o => o.MimeTypes = ["text/html", "text/css", "text/javascript", "application/javascript", "application/json", "image/svg+xml"]);
builder.Services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
builder.Services.AddSingleton(settings);
builder.Services.AddSingleton(options);
builder.Services.AddSingleton<LumaFlow.Runtime.RuntimeDemand>();
builder.Services.AddSingleton<PairingService>();
builder.Services.AddSingleton<LumaFlow.Desktop.DesktopHost>();
builder.Services.AddRateLimiter(limits =>
{
    limits.RejectionStatusCode = 429;
    limits.AddPolicy("pairing", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
builder.Services.AddSingleton<HardwareService>();
builder.Services.AddSingleton<LightingService>();
builder.Services.AddSingleton<DiscoveryService>();
if (!options.DiagnosticsOnly)
{
    builder.Services.AddHostedService(s => s.GetRequiredService<HardwareService>());
    builder.Services.AddHostedService(s => s.GetRequiredService<LightingService>());
    builder.Services.AddHostedService(s => s.GetRequiredService<DiscoveryService>());
}

await using var app = builder.Build();
app.UseApiSecurity();
app.UseRateLimiter();
app.UseWhen(c => c.Request.Path != "/api/bootstrap" && c.Request.Path != "/api/pair", branch => branch.UseResponseCompression());
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = c =>
    {
        if (c.Context.Request.Query["v"] == AppOptions.Version && c.File.Name is "ui.js" or "ui.css")
            c.Context.Response.Headers.CacheControl = "public,max-age=31536000,immutable";
    }
});
app.MapDashboardEndpoints();
app.MapCoolingEndpoints();
app.MapLightingEndpoints();
app.MapConnectionEndpoints();
var desktopEnabled = !args.Contains("--headless") && (!options.DiagnosticsOnly || args.Contains("--desktop-preview"));
app.MapPost("/api/desktop/show", (HttpContext context) =>
    LumaFlow.Web.ApiSecurity.IsLocal(context) && desktopEnabled && app.Services.GetRequiredService<LumaFlow.Desktop.DesktopHost>().Show()
    ? Results.Ok(new
    {
        ok = true
    }) : Results.StatusCode(403));
await app.StartAsync();
if (desktopEnabled) app.Services.GetRequiredService<LumaFlow.Desktop.DesktopHost>().Start(args.Contains("--background"));
await app.WaitForShutdownAsync();
