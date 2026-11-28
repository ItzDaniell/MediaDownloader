using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;

namespace MediaDownloader.Core.Services
{
    public class FFmpegManager
    {
        private static readonly string AppDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MediaDownloader",
            "ffmpeg");

        private static readonly string BaseDirFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg");
        private static readonly HttpClient _httpClient = new HttpClient();

        public static string GetFFmpegFolder()
        {
            if (File.Exists(Path.Combine(BaseDirFolder, "ffmpeg.exe")))
                return BaseDirFolder;

            return AppDataFolder;
        }

        public static string GetFFmpegPath()
        {
            // 1. Portable junto al ejecutable
            string baseDirExe = Path.Combine(BaseDirFolder, "ffmpeg.exe");
            if (File.Exists(baseDirExe))
                return BaseDirFolder;

            // 2. LocalAppData
            string appDataExe = Path.Combine(AppDataFolder, "ffmpeg.exe");
            if (File.Exists(appDataExe))
                return AppDataFolder;

            // 3. Subcarpeta con ffmpeg.exe
            if (Directory.Exists(AppDataFolder))
            {
                var subExe = Directory.GetFiles(AppDataFolder, "ffmpeg.exe", SearchOption.AllDirectories).FirstOrDefault();
                if (subExe != null)
                {
                    return Path.GetDirectoryName(subExe)!;
                }
            }

            // 4. PATH del sistema
            try
            {
                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "where",
                        Arguments = "ffmpeg",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    }
                };
                process.Start();
                string result = process.StandardOutput.ReadToEnd().Trim();
                process.WaitForExit();

                if (!string.IsNullOrEmpty(result))
                {
                    string firstLine = result.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
                    if (!string.IsNullOrEmpty(firstLine))
                    {
                        return Path.GetDirectoryName(firstLine) ?? firstLine;
                    }
                }
            }
            catch { }

            return "ffmpeg";
        }

        public static async Task<bool> EnsureFFmpegAsync(Action<string>? onStatus = null)
        {
            string currentPath = GetFFmpegPath();
            if (!currentPath.Equals("ffmpeg", StringComparison.OrdinalIgnoreCase) || File.Exists(Path.Combine(currentPath, "ffmpeg.exe")))
            {
                onStatus?.Invoke("FFmpeg encontrado y listo.");
                return true;
            }

            string targetFolder = GetFFmpegFolder();
            Directory.CreateDirectory(targetFolder);

            try
            {
                onStatus?.Invoke("Descargando FFmpeg (~70 MB)...");
                return await DownloadFFmpegAsync(targetFolder, onStatus);
            }
            catch (Exception ex)
            {
                onStatus?.Invoke($"Error descargando FFmpeg: {ex.Message}");
                return false;
            }
        }

        private static async Task<bool> DownloadFFmpegAsync(string targetFolder, Action<string>? onStatus = null)
        {
            const string downloadUrl = "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-gpl-shared.zip";
            string zipPath = Path.Combine(targetFolder, "ffmpeg.zip");

            try
            {
                using (var response = await _httpClient.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead))
                {
                    response.EnsureSuccessStatusCode();
                    using (var fs = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        await response.Content.CopyToAsync(fs);
                    }
                }

                onStatus?.Invoke("Extrayendo FFmpeg...");
                ZipFile.ExtractToDirectory(zipPath, targetFolder, overwriteFiles: true);

                var ffmpegExe = Directory.GetFiles(targetFolder, "ffmpeg.exe", SearchOption.AllDirectories).FirstOrDefault();
                if (ffmpegExe != null)
                {
                    string binDir = Path.GetDirectoryName(ffmpegExe)!;
                    if (!string.Equals(binDir, targetFolder, StringComparison.OrdinalIgnoreCase))
                    {
                        foreach (var file in Directory.GetFiles(binDir))
                        {
                            string destFile = Path.Combine(targetFolder, Path.GetFileName(file));
                            File.Copy(file, destFile, overwrite: true);
                        }
                    }
                    onStatus?.Invoke("FFmpeg instalado correctamente.");
                }

                try { File.Delete(zipPath); } catch { }

                return File.Exists(Path.Combine(targetFolder, "ffmpeg.exe"));
            }
            catch (Exception ex)
            {
                onStatus?.Invoke($"Error extrayendo FFmpeg: {ex.Message}");
                return false;
            }
        }
    }
}
