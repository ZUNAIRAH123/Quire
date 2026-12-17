using Microsoft.Extensions.Options;
using Quire.Web.Configurations.Options;

namespace Quire.Web.Services;

public interface IProductImageStorage
{
    /// <summary>Returns a message when the file is not an acceptable image, or null when it is.</summary>
    Task<string?> ValidateAsync(IFormFile file);

    /// <summary>Saves the file and returns the URL to store in the database.</summary>
    Task<string> SaveAsync(IFormFile file);

    void Delete(string url);
}

/// <summary>
/// Keeps uploads outside wwwroot under random names. The uploaded file name is never used, so it
/// cannot point at another folder, overwrite a file or carry a dangerous extension.
/// </summary>
public class ProductImageStorage : IProductImageStorage
{
    public const string RequestPath = "/media";

    private readonly UploadOptions _options;
    private readonly string _root;

    public ProductImageStorage(IOptions<UploadOptions> options, IWebHostEnvironment environment)
    {
        _options = options.Value;
        _root = ResolveRoot(_options, environment);
    }

    public static string ResolveRoot(UploadOptions options, IWebHostEnvironment environment)
    {
        var root = Path.GetFullPath(options.Path, environment.ContentRootPath);
        Directory.CreateDirectory(root);
        return root;
    }

    public async Task<string?> ValidateAsync(IFormFile file)
    {
        if (file.Length == 0)
        {
            return "The image file is empty.";
        }

        if (file.Length > _options.MaxFileSizeBytes)
        {
            return $"Each image must be {_options.MaxFileSizeMb} MB or smaller.";
        }

        return await DetectExtensionAsync(file) is null ? "Upload a JPG, PNG or WebP image." : null;
    }

    public async Task<string> SaveAsync(IFormFile file)
    {
        var extension = await DetectExtensionAsync(file)
            ?? throw new InvalidOperationException("Validate the file before saving it.");

        var fileName = $"{Guid.NewGuid():N}{extension}";
        await using var target = File.Create(Path.Combine(_root, fileName));
        await file.CopyToAsync(target);
        return $"{RequestPath}/{fileName}";
    }

    public void Delete(string url)
    {
        // The sample catalogue's own images live in wwwroot and are left alone.
        if (!url.StartsWith(RequestPath + "/", StringComparison.Ordinal))
        {
            return;
        }

        File.Delete(Path.Combine(_root, Path.GetFileName(url)));
    }

    /// <summary>Looks at the first bytes of the file, because a file name or content type can lie.</summary>
    private static async Task<string?> DetectExtensionAsync(IFormFile file)
    {
        var header = new byte[12];
        await using var stream = file.OpenReadStream();
        var read = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false);
        if (read < header.Length)
        {
            return null;
        }

        return header switch
        {
            [0xFF, 0xD8, 0xFF, ..] => ".jpg",
            [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, ..] => ".png",
            [0x52, 0x49, 0x46, 0x46, _, _, _, _, 0x57, 0x45, 0x42, 0x50] => ".webp",
            _ => null
        };
    }
}
