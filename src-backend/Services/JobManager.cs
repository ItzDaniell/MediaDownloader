using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using MediaDownloader.Core.Models;

namespace MediaDownloader.Core.Services
{
    public class DownloadJob
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Url { get; set; } = string.Empty;
        public string Format { get; set; } = "mp3";
        public string DownloadPath { get; set; } = string.Empty;
        public string Platform { get; set; } = string.Empty;
        public string Status { get; set; } = "queued";
        public double Progress { get; set; } = 0;
        public string LastMessage { get; set; } = "En cola";
        public string? ErrorMessage { get; set; }

        public CancellationTokenSource Cts { get; } = new CancellationTokenSource();
        public Channel<DownloadProgressEvent> Channel { get; } = System.Threading.Channels.Channel.CreateUnbounded<DownloadProgressEvent>(
            new UnboundedChannelOptions { SingleReader = false, SingleWriter = true });
    }

    public class JobManager
    {
        private readonly ConcurrentDictionary<string, DownloadJob> _jobs = new();

        public DownloadJob CreateJob(string url, string format, string? customPath)
        {
            string defaultPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), 
                "Downloads", 
                "MediaDownloader");

            string finalPath = string.IsNullOrWhiteSpace(customPath) ? defaultPath : customPath;

            var job = new DownloadJob
            {
                Url = url,
                Format = format,
                DownloadPath = finalPath
            };

            _jobs[job.Id] = job;
            return job;
        }

        public DownloadJob? GetJob(string jobId)
        {
            _jobs.TryGetValue(jobId, out var job);
            return job;
        }

        public bool CancelJob(string jobId)
        {
            if (_jobs.TryGetValue(jobId, out var job))
            {
                job.Cts.Cancel();
                job.Status = "cancelled";
                job.LastMessage = "Cancelado por el usuario";
                job.Channel.Writer.TryWrite(new DownloadProgressEvent
                {
                    JobId = job.Id,
                    Progress = job.Progress,
                    Status = "cancelled",
                    Message = "Descarga cancelada por el usuario"
                });
                return true;
            }
            return false;
        }

        public async Task StartJobAsync(DownloadJob job)
        {
            job.Status = "running";
            var service = new DownloadService(job.DownloadPath);
            job.Platform = service.GetPlatform(job.Url);

            service.StatusChanged += (s, msg) =>
            {
                job.LastMessage = msg;
                job.Channel.Writer.TryWrite(new DownloadProgressEvent
                {
                    JobId = job.Id,
                    Progress = job.Progress,
                    Status = "running",
                    Message = msg
                });
            };

            service.ProgressChanged += (s, percent) =>
            {
                job.Progress = Math.Clamp(percent, 0, 100);
                job.Channel.Writer.TryWrite(new DownloadProgressEvent
                {
                    JobId = job.Id,
                    Progress = job.Progress,
                    Status = "running",
                    Message = job.LastMessage
                });
            };

            _ = Task.Run(async () =>
            {
                try
                {
                    bool success = await service.DownloadAsync(job.Url, job.Format, job.Cts.Token);
                    if (success)
                    {
                        job.Status = "completed";
                        job.Progress = 100;
                        job.LastMessage = "Extracción completada con éxito.";
                        job.Channel.Writer.TryWrite(new DownloadProgressEvent
                        {
                            JobId = job.Id,
                            Progress = 100,
                            Status = "completed",
                            Message = "Extracción completada con éxito.",
                            TargetPath = job.DownloadPath
                        });
                    }
                    else if (!job.Cts.IsCancellationRequested)
                    {
                        job.Status = "error";
                        job.ErrorMessage = job.LastMessage;
                        job.Channel.Writer.TryWrite(new DownloadProgressEvent
                        {
                            JobId = job.Id,
                            Progress = job.Progress,
                            Status = "error",
                            Message = job.LastMessage,
                            ErrorMessage = job.ErrorMessage
                        });
                    }
                }
                catch (Exception ex)
                {
                    job.Status = "error";
                    job.ErrorMessage = ex.Message;
                    job.Channel.Writer.TryWrite(new DownloadProgressEvent
                    {
                        JobId = job.Id,
                        Progress = job.Progress,
                        Status = "error",
                        Message = $"Error: {ex.Message}",
                        ErrorMessage = ex.Message
                    });
                }
                finally
                {
                    job.Channel.Writer.TryComplete();
                }
            });
        }
    }
}
