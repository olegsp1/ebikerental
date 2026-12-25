using EBikeRental.Application.Abstractions;
using EBikeRental.Application.Payments;

namespace EBikeRental.Infrastructure.Storage;

public sealed class LocalReceiptStorage(string rootPath) : IReceiptStorage
{
    public async Task<string> SaveAsync(
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        if (!ReceiptFileTypes.TryGetExtension(contentType, out var extension))
        {
            throw new ArgumentException(
                $"Unsupported receipt content type '{contentType}'.",
                nameof(contentType));
        }

        Directory.CreateDirectory(rootPath);

        var fileKey = $"{Guid.NewGuid():N}{extension}";
        var fullPath = Path.Combine(rootPath, fileKey);

        await using var target = new FileStream(
            fullPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            useAsync: true);

        await content.CopyToAsync(target, cancellationToken);

        return fileKey;
    }

    public Task<Stream?> OpenReadAsync(
        string fileKey,
        CancellationToken cancellationToken = default)
    {
        var path = ResolvePath(fileKey);
        if (!File.Exists(path))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 81920,
            useAsync: true);

        return Task.FromResult<Stream?>(stream);
    }

    public Task DeleteAsync(string fileKey, CancellationToken cancellationToken = default)
    {
        var path = ResolvePath(fileKey);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    private string ResolvePath(string fileKey)
    {
        var safeName = Path.GetFileName(fileKey);
        if (!string.Equals(safeName, fileKey, StringComparison.Ordinal))
        {
            throw new ArgumentException("Invalid receipt file key.", nameof(fileKey));
        }

        return Path.Combine(rootPath, safeName);
    }
}
