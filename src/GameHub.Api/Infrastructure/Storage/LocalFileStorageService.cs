namespace GameHub.Infrastructure.Services;

using GameHub.Application.Common.Interfaces;
using Microsoft.AspNetCore.Hosting;

public class LocalFileStorageService(IWebHostEnvironment env) : IFileStorageService
{
    private readonly IWebHostEnvironment _env = env;

    public async Task<string> SaveFileAsync(Stream content, string extension, string containerName, CancellationToken ct = default)
    {
        var fileName = $"{Guid.NewGuid():N}{extension}";
        var folderPath = Path.Combine(_env.WebRootPath, containerName);
        Directory.CreateDirectory(folderPath); //si existe no hace nada

        using (var stream = new FileStream(Path.Combine(folderPath, fileName), FileMode.CreateNew, FileAccess.Write))
        {
            await content.CopyToAsync(stream, ct);
        }

        return $"/{containerName}/{fileName}";
    }

    public Task DeleteFileAsync(string fileUrl, string containerName)
    {
        if (string.IsNullOrEmpty(fileUrl)) return Task.CompletedTask;

        // GetFileName evita path traversal
        var path = Path.Combine(_env.WebRootPath, containerName, Path.GetFileName(fileUrl));
        if (File.Exists(path))
            File.Delete(path);

        return Task.CompletedTask;
    }
}