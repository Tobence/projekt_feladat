using System.Security.Cryptography;

namespace DocReviewer.Api.Services;

public interface IFileStorageService
{
    Task<(string StoragePath, string Sha256Hash)> SaveAsync(
        Stream fileStream,
        string originalFileName,
        CancellationToken cancellationToken);
}

public class LocalFileStorageService : IFileStorageService
{
    private readonly string _rootFolder;

    public LocalFileStorageService(IConfiguration configuration)
    {
        _rootFolder = configuration["FileStorage:RootFolder"] ?? "uploads";
        Directory.CreateDirectory(_rootFolder);
    }

    public async Task<(string StoragePath, string Sha256Hash)> SaveAsync(
        Stream fileStream,
        string originalFileName,
        CancellationToken cancellationToken)
    {
        var extension = Path.GetExtension(originalFileName);
        var fileName = $"{Guid.NewGuid()}{extension}";
        var relativePath = Path.Combine(_rootFolder, fileName);
        var fullPath = Path.Combine(Directory.GetCurrentDirectory(), relativePath);

        string sha256Hash;

        await using (var outputStream = File.Create(fullPath))
        {
            using (var sha256 = SHA256.Create())
            {
                using (var cryptoStream = new CryptoStream(
                    outputStream,
                    sha256,
                    CryptoStreamMode.Write))
                {
                    await fileStream.CopyToAsync(cryptoStream, cancellationToken);
                    await cryptoStream.FlushFinalBlockAsync(cancellationToken);

                    sha256Hash = Convert.ToHexString(
                        sha256.Hash ?? Array.Empty<byte>());
                }
            }
        }

        return (
            relativePath.Replace('\\', '/'),
            sha256Hash);
    }
}
