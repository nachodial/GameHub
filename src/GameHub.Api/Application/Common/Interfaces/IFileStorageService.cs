namespace GameHub.Application.Common.Interfaces;

public interface IFileStorageService
{
    Task<string> SaveFileAsync(Stream content, string extension, string containerName, CancellationToken ct = default);
    Task DeleteFileAsync(string fileUrl, string containerName);
}