using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace MediaDownloader.Core.Services
{
    public class DownloadService
    {
        private readonly string _downloadPath;
        private static readonly HttpClient _httpClient = new HttpClient();

        public event EventHandler<string>? StatusChanged;
        public event EventHandler<double>? ProgressChanged;

        public DownloadService(string downloadPath = "")
        {
            _downloadPath = string.IsNullOrEmpty(downloadPath)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "MediaDownloader")
                : downloadPath;

            Directory.CreateDirectory(_downloadPath);
        }

        public async Task<bool> DownloadAsync(string url, string format, CancellationToken cancellationToken = default)
        {
            try
            {
                url = CleanUrl(url);
                string platform = GetPlatform(url);

                NotifyStatus($"Iniciando descarga de {platform}...");

                // Asegurar yt-dlp
                NotifyStatus("Verificando componentes...");
                bool ytDlpReady = await YtDlpManager.EnsureYtDlpAsync(msg => NotifyStatus(msg));
                if (!ytDlpReady)
                {
                    NotifyStatus("Error: No se pudo obtener yt-dlp. Verifica tu conexión a internet.");
                    return false;
                }

                // Asegurar FFmpeg si no está disponible para MP3 o MP4
                bool ffmpegReady = await FFmpegManager.EnsureFFmpegAsync(msg => NotifyStatus(msg));

                if (!ffmpegReady && format.Equals("mp3", StringComparison.OrdinalIgnoreCase))
                {
                    NotifyStatus("Aviso: FFmpeg no disponible. Descargando como WebM...");
                    format = "webm";
                }

                string downloadUrl = url;
                string? customTitle = null;

                // Para X (Twitter), resolver stream directo primero si es posible
                if (platform == "X")
                {
                    NotifyStatus("Obteniendo video de X...");
                    var (directUrl, title) = await TryResolveXVideoAsync(url);
                    if (!string.IsNullOrEmpty(directUrl))
                    {
                        downloadUrl = directUrl;
                        customTitle = title;
                    }
                }

                var args = BuildYtDlpArguments(downloadUrl, format, customTitle);
                NotifyStatus("Conectando y descargando...");

                var (exitCode, output, error) = await ExecuteYtDlpAsync(args, cancellationToken);

                if (cancellationToken.IsCancellationRequested)
                {
                    NotifyStatus("Descarga cancelada por el usuario.");
                    return false;
                }

                if (exitCode != 0 && platform == "X" && downloadUrl != url)
                {
                    NotifyStatus("Reintentando con método alternativo...");
                    args = BuildYtDlpArguments(url, format);
                    (exitCode, output, error) = await ExecuteYtDlpAsync(args, cancellationToken);
                }

                if (exitCode == 0)
                {
                    NotifyStatus("Descarga completada correctamente.");
                    ProgressChanged?.Invoke(this, 100);
                    return true;
                }
                else
                {
                    var errorMsg = ParseError(error);
                    NotifyStatus($"Error: {errorMsg}");
                    return false;
                }
            }
            catch (OperationCanceledException)
            {
                NotifyStatus("Descarga cancelada.");
                return false;
            }
            catch (Exception ex)
            {
                NotifyStatus($"Error: {ex.Message}");
                return false;
            }
        }

        private async Task<(string? directUrl, string? title)> TryResolveXVideoAsync(string url)
        {
            try
            {
                var match = Regex.Match(
                    url,
                    @"(?:twitter\.com|x\.com)\/(?:#!\/)?(\w+)\/status\/(\d+)(?:\/video\/(\d+))?",
                    RegexOptions.IgnoreCase);

                if (!match.Success)
                    return (null, null);

                string username = match.Groups[1].Value;
                string statusId = match.Groups[2].Value;
                int requestedIndex = 0;
                if (match.Groups[3].Success && int.TryParse(match.Groups[3].Value, out int idx) && idx > 0)
                {
                    requestedIndex = idx - 1;
                }

                string[] endpoints = new[]
                {
                    $"https://api.fxtwitter.com/{username}/status/{statusId}",
                    $"https://api.vxtwitter.com/{username}/status/{statusId}"
                };

                foreach (var endpoint in endpoints)
                {
                    try
                    {
                        using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
                        request.Headers.UserAgent.ParseAdd("MediaDownloader/1.0");
                        request.Headers.Accept.ParseAdd("application/json");

                        using var response = await _httpClient.SendAsync(request);
                        if (!response.IsSuccessStatusCode)
                            continue;

                        var json = await response.Content.ReadAsStringAsync();
                        using var doc = JsonDocument.Parse(json);
                        var root = doc.RootElement;

                        // Esquema 1: fxtwitter (tweet.media.videos[])
                        if (root.TryGetProperty("tweet", out var tweet) &&
                            tweet.TryGetProperty("media", out var media) &&
                            media.TryGetProperty("videos", out var videos) &&
                            videos.ValueKind == JsonValueKind.Array &&
                            videos.GetArrayLength() > 0)
                        {
                            int targetIdx = Math.Clamp(requestedIndex, 0, videos.GetArrayLength() - 1);
                            var targetVideo = videos[targetIdx];
                            if (targetVideo.TryGetProperty("url", out var urlElem))
                            {
                                string? videoUrl = urlElem.GetString();
                                if (!string.IsNullOrEmpty(videoUrl))
                                    return (videoUrl, $"{username}_{statusId}");
                            }
                        }

                        // Esquema 2: vxtwitter (media_extended[])
                        if (root.TryGetProperty("media_extended", out var mediaExt) &&
                            mediaExt.ValueKind == JsonValueKind.Array &&
                            mediaExt.GetArrayLength() > 0)
                        {
                            var videoUrls = new List<string>();
                            foreach (var item in mediaExt.EnumerateArray())
                            {
                                string? type = item.TryGetProperty("type", out var typeElem) ? typeElem.GetString() : null;
                                string? itemUrl = item.TryGetProperty("url", out var urlElem) ? urlElem.GetString() : null;

                                if (!string.IsNullOrEmpty(itemUrl) &&
                                    (string.Equals(type, "video", StringComparison.OrdinalIgnoreCase) ||
                                     string.Equals(type, "gif", StringComparison.OrdinalIgnoreCase)))
                                {
                                    videoUrls.Add(itemUrl);
                                }
                            }

                            if (videoUrls.Count > 0)
                            {
                                int targetIdx = Math.Clamp(requestedIndex, 0, videoUrls.Count - 1);
                                return (videoUrls[targetIdx], $"{username}_{statusId}");
                            }
                        }
                    }
                    catch { }
                }
            }
            catch { }

            return (null, null);
        }

        public string CleanUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return url;

            if (url.Contains("youtube.com/watch") || url.Contains("youtu.be/"))
            {
                try
                {
                    var uri = new Uri(url);
                    if (uri.Host.Contains("youtu.be"))
                    {
                        string videoId = uri.AbsolutePath.TrimStart('/');
                        if (!string.IsNullOrEmpty(videoId))
                            return $"https://www.youtube.com/watch?v={videoId}";
                    }
                    else if (uri.Host.Contains("youtube.com"))
                    {
                        var query = HttpUtility.ParseQueryString(uri.Query);
                        string? videoId = query["v"];
                        if (!string.IsNullOrEmpty(videoId))
                            return $"https://www.youtube.com/watch?v={videoId}";
                    }
                }
                catch { }
            }

            return url;
        }

        private string BuildYtDlpArguments(string url, string format, string? customOutputName = null)
        {
            var args = new List<string>
            {
                "--no-warnings",
                "--no-playlist",
                "--newline",
                "--concurrent-fragments",
                "4"
            };

            string ffmpegPath = FFmpegManager.GetFFmpegPath();

            if (format.Equals("mp3", StringComparison.OrdinalIgnoreCase))
            {
                args.Add("-x");
                args.Add("--audio-format");
                args.Add("mp3");
                args.Add("--audio-quality");
                args.Add("192");

                if (!ffmpegPath.Equals("ffmpeg", StringComparison.OrdinalIgnoreCase))
                {
                    args.Add("--ffmpeg-location");
                    args.Add(ffmpegPath);
                }
            }
            else if (format.Equals("webm", StringComparison.OrdinalIgnoreCase))
            {
                args.Add("-f");
                args.Add("bestaudio[ext=webm]");
            }
            else if (format.Equals("mp4", StringComparison.OrdinalIgnoreCase))
            {
                args.Add("-f");
                args.Add("bv*[vcodec^=avc1]+ba[ext=m4a]/bv*[vcodec^=mp4v]+ba/b[ext=mp4]/best");

                if (!ffmpegPath.Equals("ffmpeg", StringComparison.OrdinalIgnoreCase))
                {
                    args.Add("--ffmpeg-location");
                    args.Add(ffmpegPath);
                }
            }

            args.Add("-o");
            string outputTemplate = string.IsNullOrEmpty(customOutputName)
                ? Path.Combine(_downloadPath, "%(title)s.%(ext)s")
                : Path.Combine(_downloadPath, $"{customOutputName}.%(ext)s");
            args.Add(outputTemplate);

            args.Add(url);

            return string.Join(" ", args.Select(a => a.Contains(" ") ? $"\"{a}\"" : a));
        }

        private async Task<(int exitCode, string output, string error)> ExecuteYtDlpAsync(string arguments, CancellationToken cancellationToken)
        {
            return await Task.Run(() =>
            {
                var outputBuilder = new StringBuilder();
                var errorBuilder = new StringBuilder();

                try
                {
                    using var process = new Process();
                    process.StartInfo = new ProcessStartInfo
                    {
                        FileName = YtDlpManager.GetYtDlpPath(),
                        Arguments = arguments,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8
                    };

                    process.OutputDataReceived += (s, e) =>
                    {
                        if (!string.IsNullOrWhiteSpace(e.Data))
                        {
                            string line = e.Data.Trim();

                            if (line.Contains("[download]") && line.Contains("%"))
                            {
                                NotifyStatus(line);

                                var match = Regex.Match(line, @"(\d+(\.\d+)?)%");
                                if (match.Success && double.TryParse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture, out double percent))
                                {
                                    ProgressChanged?.Invoke(this, percent);
                                }
                            }
                            else if (line.StartsWith("[youtube]") || line.StartsWith("[twitter]") || line.StartsWith("[generic]"))
                            {
                                NotifyStatus("Analizando enlace y obteniendo metadatos...");
                            }
                            else if (line.StartsWith("[info]"))
                            {
                                NotifyStatus("Seleccionando mejor calidad disponible...");
                            }
                            else if (line.StartsWith("[download] Destination:"))
                            {
                                NotifyStatus("Iniciando transferencia de datos...");
                            }
                            else if (line.StartsWith("[ExtractAudio]"))
                            {
                                NotifyStatus("Convirtiendo audio a MP3 con FFmpeg...");
                                ProgressChanged?.Invoke(this, 96);
                            }
                            else if (line.StartsWith("[Merger]") || line.StartsWith("[Fixup"))
                            {
                                NotifyStatus("Combinando video y audio con FFmpeg...");
                                ProgressChanged?.Invoke(this, 97);
                            }

                            outputBuilder.AppendLine(e.Data);
                        }
                    };

                    process.ErrorDataReceived += (s, e) =>
                    {
                        if (!string.IsNullOrWhiteSpace(e.Data))
                        {
                            errorBuilder.AppendLine(e.Data);
                        }
                    };

                    process.Start();
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();

                    while (!process.WaitForExit(500))
                    {
                        if (cancellationToken.IsCancellationRequested)
                        {
                            try { process.Kill(true); } catch { }
                            return (-1, "", "Descarga cancelada.");
                        }
                    }

                    return (process.ExitCode, outputBuilder.ToString(), errorBuilder.ToString());
                }
                catch (Exception ex)
                {
                    return (-1, "", ex.Message);
                }
            }, cancellationToken);
        }

        private string ParseError(string error)
        {
            if (string.IsNullOrEmpty(error))
                return "Error desconocido en la descarga";

            if (error.Contains("No video could be found in this tweet", StringComparison.OrdinalIgnoreCase))
                return "Este tweet no contiene ningún video disponible (o es solo imagen/texto)";

            if (error.Contains("unavailable") || error.Contains("This video is unavailable"))
                return "El video no está disponible (puede estar restringido por país o eliminado)";

            if (error.Contains("not available") || error.Contains("removed") || error.Contains("deleted"))
                return "El contenido no está disponible (privado, eliminado o restringido)";

            if (error.Contains("403") || error.Contains("access denied", StringComparison.OrdinalIgnoreCase))
                return "Acceso denegado (posible bloqueo temporal)";

            if (error.Contains("private") || error.Contains("protected"))
                return "El contenido es privado o protegido";

            if (error.Contains("sign in") || error.Contains("authentication"))
                return "Se requiere iniciar sesión o verificación captcha";

            if (error.Contains("404") || error.Contains("not found"))
                return "URL no encontrada (video eliminado)";

            var lines = error.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            return lines.LastOrDefault(l => !l.StartsWith("WARNING:")) ?? lines.FirstOrDefault() ?? "Error en la descarga";
        }

        private void NotifyStatus(string message)
        {
            StatusChanged?.Invoke(this, message);
        }

        public bool IsValidUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return false;

            url = url.ToLowerInvariant();
            return (url.Contains("youtube.com") || url.Contains("youtu.be")) ||
                   (url.Contains("twitter.com") || url.Contains("x.com"));
        }

        public string GetPlatform(string url)
        {
            url = url.ToLowerInvariant();

            if (url.Contains("youtube.com") || url.Contains("youtu.be"))
                return "YouTube";
            if (url.Contains("twitter.com") || url.Contains("x.com"))
                return "X";

            return "Desconocida";
        }

        public string GetDownloadPath() => _downloadPath;
    }
}
