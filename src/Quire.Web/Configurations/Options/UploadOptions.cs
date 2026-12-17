using System.ComponentModel.DataAnnotations;

namespace Quire.Web.Configurations.Options;

public class UploadOptions
{
    public const string SectionName = "Uploads";

    /// <summary>Folder for uploaded product images. Relative paths start at the project folder.</summary>
    [Required]
    public string Path { get; set; } = "App_Data/uploads";

    [Range(1, 20)]
    public int MaxFileSizeMb { get; set; } = 2;

    [Range(1, 20)]
    public int MaxImagesPerProduct { get; set; } = 5;

    public long MaxFileSizeBytes => MaxFileSizeMb * 1024L * 1024L;
}
