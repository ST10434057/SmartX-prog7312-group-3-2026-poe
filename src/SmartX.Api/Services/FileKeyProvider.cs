using System.Security.Cryptography;

namespace SmartX.Api.Services;

public sealed class FileKeyProvider
{
    public byte[] MasterKey { get; }

    public FileKeyProvider(IWebHostEnvironment environment, ILogger<FileKeyProvider> logger)
    {
        var fromEnvironment = Environment.GetEnvironmentVariable("SMARTX_FILE_KEY_BASE64");
        if (!string.IsNullOrWhiteSpace(fromEnvironment))
        {
            var decoded = Convert.FromBase64String(fromEnvironment);
            if (decoded.Length != 64) throw new InvalidOperationException("SMARTX_FILE_KEY_BASE64 must decode to exactly 64 bytes.");
            MasterKey = decoded;
            return;
        }

        var dataDirectory = Path.Combine(environment.ContentRootPath, "App_Data");
        Directory.CreateDirectory(dataDirectory);
        var keyPath = Path.Combine(dataDirectory, ".smartx-file-key");
        if (File.Exists(keyPath))
        {
            MasterKey = Convert.FromBase64String(File.ReadAllText(keyPath));
            return;
        }

        MasterKey = RandomNumberGenerator.GetBytes(64);
        File.WriteAllText(keyPath, Convert.ToBase64String(MasterKey));
        logger.LogWarning("SMARTX_FILE_KEY_BASE64 is not configured. A local development encryption key was generated at {KeyPath}. Configure an environment key before production deployment.", keyPath);
    }
}
