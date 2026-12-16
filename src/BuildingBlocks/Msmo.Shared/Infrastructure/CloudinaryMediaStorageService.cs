using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Msmo.Shared.Abstractions;

namespace Msmo.Shared.Infrastructure;

public sealed class CloudinaryOptions
{
    public const string SectionName = "Cloudinary";
    public string CloudName { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public string ApiSecret { get; set; } = string.Empty;
}

public sealed class CloudinaryMediaStorageService(
    IOptions<CloudinaryOptions> options,
    ILogger<CloudinaryMediaStorageService> logger) : IMediaStorageService
{
    public async Task<MediaUploadResult> UploadImageAsync(Stream stream, string fileName, string folder, CancellationToken ct = default)
    {
        var opts = options.Value;
        if (string.IsNullOrWhiteSpace(opts.CloudName) ||
            string.IsNullOrWhiteSpace(opts.ApiKey) ||
            string.IsNullOrWhiteSpace(opts.ApiSecret))
        {
            var fakeId = $"{folder}/{Guid.NewGuid():N}";
            var fakeUrl = $"https://res.cloudinary.com/msmo-dev/image/upload/{fakeId}.png";
            logger.LogInformation("[DEV MEDIA FALLBACK - Cloudinary] Upload skipped; returning {Url}", fakeUrl);
            return new MediaUploadResult(fakeUrl, fakeId, stream.CanSeek ? stream.Length : 0);
        }

        var account = new Account(opts.CloudName, opts.ApiKey, opts.ApiSecret);
        var cloudinary = new Cloudinary(account) { Api = { Secure = true } };

        var uploadParams = new ImageUploadParams
        {
            File = new FileDescription(fileName, stream),
            Folder = folder,
            UseFilename = false,
            UniqueFilename = true,
            Overwrite = false
        };

        var result = await cloudinary.UploadAsync(uploadParams, ct);
        if (result.Error is not null)
        {
            throw new InvalidOperationException($"Cloudinary upload failed: {result.Error.Message}");
        }

        return new MediaUploadResult(result.SecureUrl.ToString(), result.PublicId, result.Bytes);
    }

    public async Task DeleteAsync(string publicId, CancellationToken ct = default)
    {
        var opts = options.Value;
        if (string.IsNullOrWhiteSpace(opts.CloudName) ||
            string.IsNullOrWhiteSpace(opts.ApiKey) ||
            string.IsNullOrWhiteSpace(opts.ApiSecret))
        {
            logger.LogInformation("[DEV MEDIA FALLBACK - Cloudinary] Delete skipped for {PublicId}", publicId);
            return;
        }

        var account = new Account(opts.CloudName, opts.ApiKey, opts.ApiSecret);
        var cloudinary = new Cloudinary(account);
        await cloudinary.DestroyAsync(new DeletionParams(publicId));
    }
}
