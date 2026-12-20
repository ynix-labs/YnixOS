using System.Security.Cryptography;
using System.Text;

namespace YnixOS.Engine;

public sealed record GeneratedUnattendFile(string FilePath, long SizeBytes, string Sha256);

public sealed class UnattendFileService(UnattendService? validator = null)
{
    private readonly UnattendService _validator = validator ?? new UnattendService();

    public async Task<GeneratedUnattendFile> GenerateAsync(UnattendOptions options, string outputDirectory, CancellationToken cancellationToken = default)
    {
        var xml = _validator.Generate(options);
        var validation = _validator.Validate(xml);
        if (!validation.IsValid) throw new InvalidDataException("O XML gerado não passou na validação segura: " + string.Join("; ", validation.Errors));

        var directory = Path.GetFullPath(outputDirectory);
        Directory.CreateDirectory(directory);
        var fileName = $"autounattend-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.xml";
        var target = Path.Combine(directory, fileName);
        var temporary = Path.Combine(directory, ".autounattend-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            var bytes = new UTF8Encoding(false).GetBytes(xml);
            await using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await file.WriteAsync(bytes, cancellationToken);
                await file.FlushAsync(cancellationToken);
                file.Flush(true);
            }
            File.Move(temporary, target, false);
            return new(target, bytes.LongLength, Convert.ToHexString(SHA256.HashData(bytes)));
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
