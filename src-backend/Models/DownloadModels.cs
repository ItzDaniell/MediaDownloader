using System;

namespace MediaDownloader.Core.Models
{
    public class DownloadRequest
    {
        public string Url { get; set; } = string.Empty;
        public string Format { get; set; } = "mp3"; // "mp3" | "mp4"
        public string? DownloadPath { get; set; }
    }

    public class ValidateUrlRequest
    {
        public string Url { get; set; } = string.Empty;
    }

    public class ValidateUrlResponse
    {
        public bool IsValid { get; set; }
        public string Platform { get; set; } = "Desconocida";
        public string CleanedUrl { get; set; } = string.Empty;
    }

    public class DownloadStartResponse
    {
        public string JobId { get; set; } = string.Empty;
        public string Status { get; set; } = "queued";
        public string Platform { get; set; } = string.Empty;
    }

    public class ToolsStatusResponse
    {
        public bool YtDlpInstalled { get; set; }
        public string? YtDlpPath { get; set; }
        public string? YtDlpVersion { get; set; }
        public bool FFmpegInstalled { get; set; }
        public string? FFmpegPath { get; set; }
    }

    public class DownloadProgressEvent
    {
        public string JobId { get; set; } = string.Empty;
        public double Progress { get; set; }
        public string Status { get; set; } = "running"; // "running" | "completed" | "error" | "cancelled"
        public string Message { get; set; } = string.Empty;
        public string? ErrorMessage { get; set; }
        public string? TargetPath { get; set; }
    }
}
