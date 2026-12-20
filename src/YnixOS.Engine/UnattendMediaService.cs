using System.Security.Cryptography;
using System.Text;

namespace YnixOS.Engine;

public sealed record UnattendMediaResult(string FilePath, long SizeBytes, string Sha256);

public sealed class UnattendMediaService
{
    private readonly UnattendService _validator;
    private readonly string? _workspaceRoot;

    public UnattendMediaService(UnattendService? validator = null, string? workspaceRoot = null)
    { _validator = validator ?? new UnattendService(); _workspaceRoot = workspaceRoot is null ? null : Path.GetFullPath(workspaceRoot); }

    /// <summary>Places a reviewed safe answer file at the installation-media root without overwriting an existing file.</summary>
    public async Task<UnattendMediaResult> ApplyAsync(string mediaRoot, string answerFilePath, CancellationToken cancellationToken = default)
    {
        var root = Path.GetFullPath(mediaRoot);
        var answer = Path.GetFullPath(answerFilePath);
        if (!Directory.Exists(root)) throw new DirectoryNotFoundException("A pasta da mídia preparada não existe.");
        await IsoWorkspaceService.ValidateWorkspaceAsync(root, _workspaceRoot, cancellationToken);
        if (!File.Exists(answer)) throw new FileNotFoundException("O XML de instalação autônoma não foi encontrado.", answer);
        var source = await File.ReadAllTextAsync(answer, Encoding.UTF8, cancellationToken);
        var validation = _validator.Validate(source);
        if (!validation.IsValid) throw new InvalidDataException("O XML não passou na validação restrita: " + string.Join("; ", validation.Errors));

        var target = Path.Combine(root, "autounattend.xml");
        if (File.Exists(target) || Directory.Exists(target)) throw new IOException("A mídia já contém autounattend.xml; nada foi sobrescrito.");
        var temporary = Path.Combine(root, ".autounattend-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            var bytes = new UTF8Encoding(false).GetBytes(source);
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await stream.WriteAsync(bytes, cancellationToken);
                await stream.FlushAsync(cancellationToken);
                stream.Flush(true);
            }
            File.Move(temporary, target, false);
            var digest = Convert.ToHexString(SHA256.HashData(bytes));
            return new(target, bytes.LongLength, digest);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
