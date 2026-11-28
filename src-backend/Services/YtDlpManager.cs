using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;

namespace MediaDownloader.Core.Services
{
    public class YtDlpManager
    {
        private static readonly string AppDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MediaDownloader",
            "yt-dlp");

        private static readonly string BaseDirFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "yt-dlp");

        private static readonly HttpClient _httpClient = new HttpClient();

        public static string GetYtDlpFolder()
        {
            if (File.Exists(Path.Combine(BaseDirFolder, "yt-dlp.exe")))
                return BaseDirFolder;

            return AppDataFolder;
        }

        public static string GetYtDlpPath()
        {
            // 1. Portable junto al ejecutable
            string baseDirExe = Path.Combine(BaseDirFolder, "yt-dlp.exe");
            if (File.Exists(baseDirExe))
                return baseDirExe;

            // 2. LocalAppData
            string appDataExe = Path.Combine(AppDataFolder, "yt-dlp.exe");
            if (File.Exists(appDataExe))
                return appDataExe;

            // 3. PATH del sistema
            string? systemPath = FindInSystemPath();
            if (systemPath != null)
                return systemPath;

            return "yt-dlp";
        }

        public static async Task<bool> EnsureYtDlpAsync(Action<string>? onStatus = null)
        {
            string currentPath = GetYtDlpPath();
            if (File.Exists(currentPath))
            {
                onStatus?.Invoke("yt-dlp encontrado y listo.");
                return true;
            }

            string? systemPath = FindInSystemPath();
            if (systemPath != null)
            {
                onStatus?.Invoke($"yt-dlp detectado en el sistema: {systemPath}");
                return true;
            }

            onStatus?.Invoke("Descargando yt-dlp portable...");
            string targetFolder = GetYtDlpFolder();
            Directory.CreateDirectory(targetFolder);

            return await DownloadYtDlpAsync(targetFolder, onStatus);
        }

        public static async Task<string?> GetVersionAsync()
        {
            string ytDlpPath = GetYtDlpPath();

            try
            {
                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = ytDlpPath,
                        Arguments = "--version",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    }
                };

                process.Start();
                string version = (await process.StandardOutput.ReadToEndAsync()).Trim();
                await process.WaitForExitAsync();

                return string.IsNullOrEmpty(version) ? null : version;
            }
            catch
            {
                return null;
            }
        }

        private static async Task<bool> DownloadYtDlpAsync(string targetFolder, Action<string>? onStatus = null)
        {
            const string downloadUrl = "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe";
            string targetExe = Path.Combine(targetFolder, "yt-dlp.exe");

            try
            {
                using var response = await _httpClient.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead);
                response.EnsureSuccessStatusCode();

                var totalBytes = response.Content.Headers.ContentLength;
                using var contentStream = await response.Content.ReadAsStreamAsync();
                using var fileStream = new FileStream(targetExe, FileMode.Create, FileAccess.Write, FileShare.None);

                var buffer = new byte[81920];
                long bytesRead = 0;
                int read;
                int lastPercent = -1;

                while ((read = await contentStream.ReadAsync(buffer, 0, buffer.Length)) > 0)
                {
                    await fileStream.WriteAsync(buffer, 0, read);
                    bytesRead += read;

                    if (totalBytes.HasValue && totalBytes > 0)
                    {
                        int percent = (int)(bytesRead * 100 / totalBytes.Value);
                        if (percent != lastPercent && percent % 10 == 0)
                        {
                            lastPercent = percent;
                            onStatus?.Invoke($"Descargando yt-dlp... {percent}%");
                        }
                    }
                }

                onStatus?.Invoke("yt-dlp descargado correctamente.");
                return File.Exists(targetExe);
            }
            catch (Exception ex)
            {
                onStatus?.Invoke($"Error descargando yt-dlp: {ex.Message}");
                try { if (File.Exists(targetExe)) File.Delete(targetExe); } catch { }
                return false;
            }
        }

        private static string? FindInSystemPath()
        {
            try
            {
                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "where",
                        Arguments = "yt-dlp",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    }
                };
                process.Start();
                string result = process.StandardOutput.ReadToEnd().Trim();
                process.WaitForExit();

                if (process.ExitCode == 0 && !string.IsNullOrEmpty(result))
                {
                    string firstLine = result.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)[0];
                    if (File.Exists(firstLine))
                        return firstLine;
                }
            }
            catch { }

            return null;
        }
    }
}
