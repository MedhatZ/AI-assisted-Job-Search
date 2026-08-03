using JobAgent.Application.Interfaces;
using JobAgent.Application.Options;
using JobAgent.Application.Phase7;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using System.Security.Cryptography;

namespace JobAgent.Infrastructure.BackgroundJobs;

public sealed class BackupJob(
    IAppDbContext db,
    IOptions<BackupOptions> options,
    IOperationalAlertService alerts,
    ILogger<BackupJob> logger)
{
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (!options.Value.Enabled)
        {
            logger.LogInformation("Backup job skipped because Backup:Enabled=false");
            return;
        }

        Directory.CreateDirectory(options.Value.Path);
        var fileName = $"jobagent-{DateTime.UtcNow:yyyyMMdd-HHmmss}.dump";
        var fullPath = Path.Combine(options.Value.Path, fileName);
        var record = new BackupRecord
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            Status = "Running",
            PathOrNote = fullPath,
            DatabaseVersion = "PostgreSQL"
        };
        db.BackupRecords.Add(record);
        await db.SaveChangesAsync(cancellationToken);

        try
        {
            var connection = Environment.GetEnvironmentVariable("CONNECTIONSTRINGS__DEFAULTCONNECTION")
                ?? throw new InvalidOperationException("CONNECTIONSTRINGS__DEFAULTCONNECTION is required for backups.");
            var psi = new ProcessStartInfo
            {
                FileName = "pg_dump",
                ArgumentList = { "--format=custom", $"--file={fullPath}", connection },
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                UseShellExecute = false
            };
            using var process = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start pg_dump.");
            var stderr = await process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException(string.IsNullOrWhiteSpace(stderr) ? $"pg_dump exited {process.ExitCode}" : stderr);
            }

            var bytes = await File.ReadAllBytesAsync(fullPath, cancellationToken);
            record.SizeBytes = bytes.LongLength;
            record.Checksum = Convert.ToHexString(SHA256.HashData(bytes));
            record.Status = "Succeeded";
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("BackupSucceeded Path={Path} Bytes={Bytes}", fullPath, record.SizeBytes);

            var cutoff = DateTime.UtcNow.AddDays(-Math.Max(1, options.Value.RetentionDays));
            var stale = await db.BackupRecords.Where(x => x.CreatedAt < cutoff).ToListAsync(cancellationToken);
            foreach (var old in stale)
            {
                if (!string.IsNullOrWhiteSpace(old.PathOrNote) && File.Exists(old.PathOrNote))
                {
                    File.Delete(old.PathOrNote);
                }
            }
        }
        catch (Exception ex)
        {
            record.Status = "Failed";
            record.PathOrNote = $"{fullPath}; {ex.Message}";
            await db.SaveChangesAsync(cancellationToken);
            await alerts.RaiseAsync(AlertType.BackupFailure, AlertSeverity.Critical, "BackupJob", ex.Message, "backup-failure", cancellationToken);
            throw;
        }
    }
}
