using JobAgent.Application.Common;
using JobAgent.Application.DTOs;
using JobAgent.Application.Interfaces;
using JobAgent.Application.Options;
using JobAgent.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JobAgent.Application.Services;

public sealed class CvService : ICvService
{
    private readonly IAppDbContext _db;
    private readonly IFileStorage _fileStorage;
    private readonly FileStorageOptions _options;

    public CvService(IAppDbContext db, IFileStorage fileStorage, IOptions<FileStorageOptions> options)
    {
        _db = db;
        _fileStorage = fileStorage;
        _options = options.Value;
    }

    public async Task<IReadOnlyList<CvDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        return await _db.CVs
            .OrderByDescending(c => c.IsPrimary)
            .ThenByDescending(c => c.UploadedAt)
            .Select(c => new CvDto(
                c.Id,
                c.CandidateProfileId,
                c.FileName,
                c.ContentType,
                c.FileSizeBytes,
                c.IsPrimary,
                c.UploadedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<CvDto> UploadAsync(
        Stream content,
        string fileName,
        string contentType,
        long length,
        CancellationToken cancellationToken = default)
    {
        var profile = await _db.CandidateProfiles.OrderBy(p => p.CreatedAt).FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Candidate profile not found. Create a profile before uploading a CV.");

        ValidateFile(fileName, length);

        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        var safeContentType = extension switch
        {
            ".pdf" => "application/pdf",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            _ => contentType
        };

        var storageKey = await _fileStorage.SaveAsync(content, fileName, safeContentType, cancellationToken);
        var hasPrimary = await _db.CVs.AnyAsync(c => c.CandidateProfileId == profile.Id && c.IsPrimary, cancellationToken);

        var cv = new CV
        {
            Id = Guid.NewGuid(),
            CandidateProfileId = profile.Id,
            FileName = Path.GetFileName(fileName),
            StorageKey = storageKey,
            ContentType = safeContentType,
            FileSizeBytes = length,
            IsPrimary = !hasPrimary,
            UploadedAt = DateTime.UtcNow
        };

        _db.CVs.Add(cv);
        await _db.SaveChangesAsync(cancellationToken);

        return new CvDto(cv.Id, cv.CandidateProfileId, cv.FileName, cv.ContentType, cv.FileSizeBytes, cv.IsPrimary, cv.UploadedAt);
    }

    public async Task SetPrimaryAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var cv = await _db.CVs.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException($"CV '{id}' was not found.");

        var siblings = await _db.CVs
            .Where(c => c.CandidateProfileId == cv.CandidateProfileId)
            .ToListAsync(cancellationToken);

        foreach (var item in siblings)
        {
            item.IsPrimary = item.Id == id;
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var cv = await _db.CVs.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException($"CV '{id}' was not found.");

        await _fileStorage.DeleteAsync(cv.StorageKey, cancellationToken);
        _db.CVs.Remove(cv);
        await _db.SaveChangesAsync(cancellationToken);

        if (cv.IsPrimary)
        {
            var next = await _db.CVs
                .Where(c => c.CandidateProfileId == cv.CandidateProfileId)
                .OrderByDescending(c => c.UploadedAt)
                .FirstOrDefaultAsync(cancellationToken);

            if (next is not null)
            {
                next.IsPrimary = true;
                await _db.SaveChangesAsync(cancellationToken);
            }
        }
    }

    private void ValidateFile(string fileName, long length)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new ValidationAppException("File name is required.");
        }

        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (!_options.AllowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            throw new ValidationAppException(
                $"Unsupported file type '{extension}'. Allowed: {string.Join(", ", _options.AllowedExtensions)}");
        }

        if (length <= 0 || length > _options.MaxFileSizeBytes)
        {
            throw new ValidationAppException(
                $"File size must be between 1 byte and {_options.MaxFileSizeBytes / (1024 * 1024)} MB.");
        }
    }
}
