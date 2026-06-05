using Azure.Storage.Blobs;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;

namespace NEPlumbingIncImageResizeFunction;

public class ResizeServiceImage
{
    [Function(nameof(ResizeServiceImage))]
    public async Task Run(
        [BlobTrigger("service-images/{name}", Connection = "AzureWebJobsStorage")] Stream myBlob,
        string name,
        FunctionContext context)
    {
        var log = context.GetLogger(nameof(ResizeServiceImage));

        // Skip if already resized
        if (name.Contains("-thumbnail") || name.Contains("-medium"))
        {
            log.LogInformation($"Skipping already resized image: {name}");
            return;
        }

        try
        {
            log.LogInformation($"Processing image: {name}, Size: {myBlob.Length} bytes");

            using var image = Image.Load(myBlob);

            var connectionString = Environment.GetEnvironmentVariable("AzureWebJobsStorage");

            if (string.IsNullOrEmpty(connectionString))
            {
                throw new InvalidOperationException("AzureWebJobsStorage connection string is missing from the environment configuration.");
            }

            var blobContainerClient = new BlobContainerClient(connectionString, "service-images");

            // Create thumbnail (300x300)
            var thumbnail = image.Clone(x => x.Resize(300, 300));
            var thumbnailName = GetResizedName(name, "thumbnail");
            
            using var thumbnailStream = new MemoryStream();
            await thumbnail.SaveAsJpegAsync(thumbnailStream);
            thumbnailStream.Seek(0, SeekOrigin.Begin);
            
            var blobClient = blobContainerClient.GetBlobClient(thumbnailName);
            await blobClient.UploadAsync(thumbnailStream, overwrite: true);
            log.LogInformation($"Created thumbnail: {thumbnailName}");

            // Create medium (800x800)
            var medium = image.Clone(x => x.Resize(800, 800));
            var mediumName = GetResizedName(name, "medium");
            
            using var mediumStream = new MemoryStream();
            await medium.SaveAsJpegAsync(mediumStream);
            mediumStream.Seek(0, SeekOrigin.Begin);
            
            var blobClients = blobContainerClient.GetBlobClient(mediumName);
            await blobClients.UploadAsync(mediumStream, overwrite: true);
            log.LogInformation($"Created medium: {mediumName}");

            log.LogInformation($"Completed resizing: {name}");
        }
        catch (Exception ex)
        {
            log.LogError($"Error processing image {name}: {ex.Message}");
            throw;
        }
    }

    private static string GetResizedName(string originalName, string size)
    {
        var nameWithoutExtension = Path.GetFileNameWithoutExtension(originalName);
        var extension = Path.GetExtension(originalName);
        return $"{nameWithoutExtension}-{size}{extension}";
    }
}