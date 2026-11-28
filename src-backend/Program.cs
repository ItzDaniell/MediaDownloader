using System.Diagnostics;
using System.Text.Json;
using MediaDownloader.Core.Models;
using MediaDownloader.Core.Services;

// Watchdog de proceso padre: si Tauri se cierra abruptamente, el sidecar .NET termina automáticamente
if (Environment.GetEnvironmentVariable("PARENT_PID") is string pidStr && int.TryParse(pidStr, out int parentPid))
{
    _ = Task.Run(async () =>
    {
        try
        {
            using var parent = Process.GetProcessById(parentPid);
            await parent.WaitForExitAsync();
            Environment.Exit(0);
        }
        catch
        {
            Environment.Exit(0);
        }
    });
}

var builder = WebApplication.CreateBuilder(args);

// Configurar CORS para permitir peticiones desde Tauri y Vite dev
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.SetIsOriginAllowed(_ => true)
              .AllowAnyMethod()
              .AllowAnyHeader()
              .AllowCredentials();
    });
});

builder.Services.AddSingleton<JobManager>();

// Configuración de puertos: configurable vía argumentos o variable de entorno
string port = Environment.GetEnvironmentVariable("PORT") ?? "5123";
builder.WebHost.UseUrls($"http://127.0.0.1:{port}");

var app = builder.Build();

app.UseCors("AllowAll");

// 1. Health check
app.MapGet("/health", () => Results.Ok(new
{
    status = "ok",
    app = "MediaDownloader.Core",
    version = "1.0.0",
    timestamp = DateTime.UtcNow
}));

// 2. Ruta predeterminada de descargas
app.MapGet("/api/default-path", () =>
{
    string defaultPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        "Downloads",
        "MediaDownloader");

    return Results.Ok(new { path = defaultPath });
});

// 3. Estado de herramientas (yt-dlp y FFmpeg)
app.MapGet("/api/tools/status", async () =>
{
    string ytDlpPath = YtDlpManager.GetYtDlpPath();
    bool ytDlpInstalled = File.Exists(ytDlpPath);
    string? ytDlpVersion = ytDlpInstalled ? await YtDlpManager.GetVersionAsync() : null;

    string ffmpegPath = FFmpegManager.GetFFmpegPath();
    bool ffmpegInstalled = !ffmpegPath.Equals("ffmpeg", StringComparison.OrdinalIgnoreCase) ||
                           File.Exists(Path.Combine(ffmpegPath, "ffmpeg.exe"));

    return Results.Ok(new ToolsStatusResponse
    {
        YtDlpInstalled = ytDlpInstalled,
        YtDlpPath = ytDlpPath,
        YtDlpVersion = ytDlpVersion,
        FFmpegInstalled = ffmpegInstalled,
        FFmpegPath = ffmpegPath
    });
});

// 4. Asegurar/descargar herramientas
app.MapPost("/api/tools/ensure", async () =>
{
    bool ytReady = await YtDlpManager.EnsureYtDlpAsync();
    bool ffmpegReady = await FFmpegManager.EnsureFFmpegAsync();

    return Results.Ok(new
    {
        ytDlp = ytReady,
        ffmpeg = ffmpegReady,
        success = ytReady && ffmpegReady
    });
});

// 5. Validar URL
app.MapPost("/api/validate-url", (ValidateUrlRequest request) =>
{
    var service = new DownloadService();
    bool isValid = service.IsValidUrl(request.Url);
    string platform = service.GetPlatform(request.Url);
    string cleaned = service.CleanUrl(request.Url);

    return Results.Ok(new ValidateUrlResponse
    {
        IsValid = isValid,
        Platform = platform,
        CleanedUrl = cleaned
    });
});

// 6. Iniciar descarga
app.MapPost("/api/download/start", async (DownloadRequest request, JobManager jobManager) =>
{
    if (string.IsNullOrWhiteSpace(request.Url))
        return Results.BadRequest(new { error = "La URL es requerida" });

    var service = new DownloadService();
    if (!service.IsValidUrl(request.Url))
        return Results.BadRequest(new { error = "La URL no pertenece a una plataforma soportada (YouTube o X)" });

    string format = request.Format?.ToLowerInvariant() == "mp4" ? "mp4" : "mp3";
    var job = jobManager.CreateJob(request.Url, format, request.DownloadPath);
    await jobManager.StartJobAsync(job);

    return Results.Ok(new DownloadStartResponse
    {
        JobId = job.Id,
        Status = job.Status,
        Platform = job.Platform
    });
});

// 7. Cancelar descarga
app.MapPost("/api/download/{jobId}/cancel", (string jobId, JobManager jobManager) =>
{
    bool cancelled = jobManager.CancelJob(jobId);
    if (!cancelled)
        return Results.NotFound(new { error = "Trabajo no encontrado" });

    return Results.Ok(new { status = "cancelled" });
});

// 7b. Consultar estado actual del trabajo (respaldo polling)
app.MapGet("/api/download/{jobId}/status", (string jobId, JobManager jobManager) =>
{
    var job = jobManager.GetJob(jobId);
    if (job == null)
        return Results.NotFound(new { error = "Trabajo no encontrado" });

    return Results.Ok(new DownloadProgressEvent
    {
        JobId = job.Id,
        Progress = job.Progress,
        Status = job.Status,
        Message = job.LastMessage,
        ErrorMessage = job.ErrorMessage,
        TargetPath = job.Status == "completed" ? job.DownloadPath : null
    });
});

// 8. Server-Sent Events (SSE) para progreso en tiempo real
var sseJsonOptions = new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
};

app.MapGet("/api/download/{jobId}/progress", async (string jobId, JobManager jobManager, HttpContext context, CancellationToken ct) =>
{
    var job = jobManager.GetJob(jobId);
    if (job == null)
    {
        context.Response.StatusCode = 404;
        await context.Response.WriteAsync("Job not found", ct);
        return;
    }

    context.Response.Headers.Append("Content-Type", "text/event-stream");
    context.Response.Headers.Append("Cache-Control", "no-cache");
    context.Response.Headers.Append("Connection", "keep-alive");

    // Enviar estado inicial inmediato
    var initialEvent = new DownloadProgressEvent
    {
        JobId = job.Id,
        Progress = job.Progress,
        Status = job.Status,
        Message = job.LastMessage,
        ErrorMessage = job.ErrorMessage,
        TargetPath = job.Status == "completed" ? job.DownloadPath : null
    };
    await context.Response.WriteAsync($"data: {JsonSerializer.Serialize(initialEvent, sseJsonOptions)}\n\n", ct);
    await context.Response.Body.FlushAsync(ct);

    // Si ya completó o falló, cerrar
    if (job.Status is "completed" or "error" or "cancelled")
        return;

    var reader = job.Channel.Reader;
    while (await reader.WaitToReadAsync(ct))
    {
        while (reader.TryRead(out var progressEvent))
        {
            string payload = JsonSerializer.Serialize(progressEvent, sseJsonOptions);
            await context.Response.WriteAsync($"data: {payload}\n\n", ct);
            await context.Response.Body.FlushAsync(ct);

            if (progressEvent.Status is "completed" or "error" or "cancelled")
                return;
        }
    }
});

app.Run();
