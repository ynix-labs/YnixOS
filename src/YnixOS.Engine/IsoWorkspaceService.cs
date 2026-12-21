using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using YnixOS.Core;

namespace YnixOS.Engine;

public sealed record IsoWorkspaceManifest(int Version, string SourceIso, string SourceSha256, DateTimeOffset CreatedAtUtc, string State);
public sealed record IsoWorkspaceResult(string MediaRoot, IsoWorkspaceManifest Manifest);

public interface IIsoMediaProvider
{
    Task<string> MountReadOnlyAsync(string isoPath, CancellationToken cancellationToken = default);
    Task DismountAsync(string isoPath, CancellationToken cancellationToken = default);
}

public sealed class PowerShellIsoMediaProvider : IIsoMediaProvider
{
    private const string MountScript = "$ErrorActionPreference='Stop'; $null=Mount-DiskImage -ImagePath $env:YNIX_ISO_PATH -Access ReadOnly -PassThru -ErrorAction Stop; Start-Sleep -Milliseconds 400; $v=Get-DiskImage -ImagePath $env:YNIX_ISO_PATH | Get-Volume | Where-Object DriveLetter | Select-Object -First 1 -ExpandProperty DriveLetter; if (-not $v) { throw 'A ISO montada não recebeu uma letra de unidade.' }; [Console]::WriteLine($v)";
    private const string DismountScript = "$ErrorActionPreference='Stop'; $d=Get-DiskImage -ImagePath $env:YNIX_ISO_PATH -ErrorAction SilentlyContinue; if ($d -and $d.Attached) { Dismount-DiskImage -ImagePath $env:YNIX_ISO_PATH -ErrorAction Stop }";

    public async Task<string> MountReadOnlyAsync(string isoPath, CancellationToken cancellationToken = default)
    {
        var letter = await RunAsync(MountScript, isoPath, cancellationToken);
        letter = letter.Trim();
        if (letter.Length != 1 || !char.IsAsciiLetter(letter[0])) throw new InvalidDataException("O Windows PowerShell não retornou uma unidade válida para a ISO.");
        return $"{letter}:\\";
    }

    public async Task DismountAsync(string isoPath, CancellationToken cancellationToken = default) => _ = await RunAsync(DismountScript, isoPath, cancellationToken);

    private static async Task<string> RunAsync(string script, string isoPath, CancellationToken cancellationToken)
    {
        var executable = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
        if (!File.Exists(executable)) throw new FileNotFoundException("O Windows PowerShell não foi encontrado.", executable);
        using var process = new Process { StartInfo = new ProcessStartInfo(executable) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true } };
        foreach (var argument in new[] { "-NoLogo", "-NoProfile", "-NonInteractive", "-Command", script }) process.StartInfo.ArgumentList.Add(argument);
        process.StartInfo.Environment["YNIX_ISO_PATH"] = isoPath;
        if (!process.Start()) throw new InvalidOperationException("Não foi possível iniciar o Windows PowerShell.");
        var stdout = process.StandardOutput.ReadToEndAsync(); var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken); timeout.CancelAfter(TimeSpan.FromMinutes(2));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { } throw; }
        var output = await stdout; var error = await stderr;
        if (process.ExitCode != 0) throw new InvalidOperationException($"A operação de mídia do PowerShell falhou (código {process.ExitCode}): {error.Trim()}");
        return output.Trim();
    }
}

public sealed class IsoWorkspaceService
{
    private const string ManifestName = ".ynixos-workspace.json";
    private readonly IIsoMediaProvider _provider;
    private readonly string _workspaceRoot;
    private readonly ILogger<IsoWorkspaceService>? _logger;

    public IsoWorkspaceService(string? workspaceRoot = null, IIsoMediaProvider? provider = null, ILogger<IsoWorkspaceService>? logger = null)
    {
        _workspaceRoot = Path.GetFullPath(workspaceRoot ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YnixOS Builder", "work"));
        _provider = provider ?? new PowerShellIsoMediaProvider();
        _logger = logger;
    }

    public async Task<IsoWorkspaceResult> CreateFromIsoAsync(string isoPath, CancellationToken cancellationToken = default)
    {
        _logger?.LogInformation("Preparando uma cópia isolada da mídia de instalação.");
        var source = Path.GetFullPath(isoPath);
        var info = await new ImageInspector().InspectAsync(source, cancellationToken);
        if (info.Issues.Count != 0) throw new InvalidDataException("A origem não passou na verificação ISO 9660/UDF: " + string.Join("; ", info.Issues.Select(x => x.Message)));
        Directory.CreateDirectory(_workspaceRoot);
        var drive = new DriveInfo(Path.GetPathRoot(_workspaceRoot)!);
        var required = checked(info.SizeBytes + Math.Max(2L * 1024 * 1024 * 1024, info.SizeBytes / 2));
        if (drive.AvailableFreeSpace < required) throw new IOException($"Espaço insuficiente para preparar uma cópia isolada. Necessário estimado: {required:N0} bytes; disponível: {drive.AvailableFreeSpace:N0} bytes.");

        var mediaRoot = GetStableWorkspacePath(source);
        Directory.CreateDirectory(mediaRoot);
        var marker = Path.Combine(mediaRoot, ManifestName);
        var existingManifest = await TryReadManifestAsync(marker, cancellationToken);
        if (existingManifest is { State: "preparada" } && existingManifest.SourceIso.Equals(source, StringComparison.OrdinalIgnoreCase) &&
            existingManifest.SourceSha256.Equals(info.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            _logger?.LogInformation("A cópia completa da ISO já existe; reutilizando a área de trabalho.");
            return new(mediaRoot, existingManifest);
        }
        var manifest = new IsoWorkspaceManifest(1, source, info.Sha256, DateTimeOffset.UtcNow, "copiando");
        await WriteManifestAsync(marker, manifest, cancellationToken);
        try
        {
            var sourceRoot = await _provider.MountReadOnlyAsync(source, cancellationToken);
            await CopyTreeAsync(sourceRoot, mediaRoot, cancellationToken);
            var installImage = new[] { "sources", "x64\\sources", "x86\\sources", "arm64\\sources" }.Any(folder =>
                File.Exists(Path.Combine(mediaRoot, folder, "install.wim")) || File.Exists(Path.Combine(mediaRoot, folder, "install.esd")));
            if (!installImage) throw new InvalidDataException("A cópia montada não contém install.wim nem install.esd nas pastas de instalação conhecidas.");
        }
        catch (Exception operationError)
        {
            try { await _provider.DismountAsync(source, CancellationToken.None); }
            catch (Exception cleanupError) { throw new AggregateException("A cópia falhou e a ISO não pôde ser desmontada; a pasta parcial foi mantida para inspeção.", operationError, cleanupError); }
            throw;
        }
        try { await _provider.DismountAsync(source, CancellationToken.None); }
        catch (Exception cleanupError)
        {
            throw new IOException("A cópia foi criada, mas a ISO de origem não pôde ser desmontada. A área de trabalho foi preservada e ainda não pode ser usada.", cleanupError);
        }
        manifest = manifest with { State = "preparada" };
        await WriteManifestAsync(marker, manifest, cancellationToken);
        _logger?.LogInformation("A mídia foi copiada, validada e a origem foi desmontada.");
        return new(mediaRoot, manifest);
    }

    /// <summary>Copies Windows setup files from a folder such as an x64 directory on a USB drive into managed local media.</summary>
    public async Task<IsoWorkspaceResult> CreateFromDirectoryAsync(string sourceDirectory, CancellationToken cancellationToken = default)
    {
        var source = Path.GetFullPath(sourceDirectory);
        if (!Directory.Exists(source)) throw new DirectoryNotFoundException("A pasta de mídia de origem não foi encontrada.");
        if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0) throw new UnauthorizedAccessException("A pasta de origem não pode ser um link simbólico.");
        EnsureSeparateDirectoryPaths(source, _workspaceRoot);
        if (new DriveInfo(Path.GetPathRoot(source)!).DriveType == DriveType.Removable && Path.GetPathRoot(source)!.Equals(Path.GetPathRoot(_workspaceRoot), StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("A cópia de trabalho deve ficar fora da unidade removível de origem.");
        ValidateInstallationMediaDirectory(source);
        var sourceImageHash = await ComputeSha256Async(FindInstallImage(source), cancellationToken);

        long sourceBytes = 0;
        foreach (var file in EnumerateRegularFiles(source)) sourceBytes = checked(sourceBytes + new FileInfo(file).Length);
        Directory.CreateDirectory(_workspaceRoot);
        var drive = new DriveInfo(Path.GetPathRoot(_workspaceRoot)!);
        var required = checked(sourceBytes + Math.Max(2L * 1024 * 1024 * 1024, sourceBytes / 2));
        if (drive.AvailableFreeSpace < required) throw new IOException($"Espaço insuficiente para preparar uma cópia isolada. Necessário estimado: {required:N0} bytes; disponível: {drive.AvailableFreeSpace:N0} bytes.");

        var mediaRoot = GetStableWorkspacePath(source);
        Directory.CreateDirectory(mediaRoot);
        var marker = Path.Combine(mediaRoot, ManifestName);
        var existingManifest = await TryReadManifestAsync(marker, cancellationToken);
        if (existingManifest is { State: "preparada" } && existingManifest.SourceIso.Equals(source, StringComparison.OrdinalIgnoreCase) &&
            existingManifest.SourceSha256.Equals(sourceImageHash, StringComparison.OrdinalIgnoreCase))
        {
            _logger?.LogInformation("A cópia completa do pendrive já existe; reutilizando a área de trabalho.");
            return new(mediaRoot, existingManifest);
        }
        var manifest = new IsoWorkspaceManifest(1, source, sourceImageHash, DateTimeOffset.UtcNow, "copiando");
        await WriteManifestAsync(marker, manifest, cancellationToken);
        await CopyTreeAsync(source, mediaRoot, cancellationToken);
        ValidateInstallationMediaDirectory(mediaRoot);
        var installImage = FindInstallImage(mediaRoot);
        var copiedImageHash = await ComputeSha256Async(installImage, cancellationToken);
        if (!sourceImageHash.Equals(copiedImageHash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("O hash do install.wim/install.esd copiado não corresponde à origem; a cópia incompleta foi rejeitada.");
        manifest = manifest with { State = "preparada" };
        await WriteManifestAsync(marker, manifest, cancellationToken);
        _logger?.LogInformation("A pasta de instalação foi copiada para uma área isolada e validada.");
        return new(mediaRoot, manifest);
    }

    private static string FindInstallImage(string root)
    {
        var path = new[] { "sources", "x64\\sources", "x86\\sources", "arm64\\sources" }
            .SelectMany(folder => new[] { Path.Combine(root, folder, "install.wim"), Path.Combine(root, folder, "install.esd") })
            .FirstOrDefault(File.Exists);
        return path ?? throw new InvalidDataException("A mídia preparada não contém install.wim nem install.esd.");
    }

    private string GetStableWorkspacePath(string source)
    {
        var normalized = Path.GetFullPath(source).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var key = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(normalized.ToUpperInvariant())))[..24].ToLowerInvariant();
        return Path.Combine(_workspaceRoot, "midia-" + key);
    }

    private static async Task<IsoWorkspaceManifest?> TryReadManifestAsync(string marker, CancellationToken cancellationToken)
    {
        if (!File.Exists(marker) || (File.GetAttributes(marker) & FileAttributes.ReparsePoint) != 0) return null;
        try
        {
            await using var stream = File.OpenRead(marker);
            return await JsonSerializer.DeserializeAsync<IsoWorkspaceManifest>(stream, cancellationToken: cancellationToken);
        }
        catch (JsonException) { return null; }
    }

    private static async Task WriteManifestAsync(string marker, IsoWorkspaceManifest manifest, CancellationToken cancellationToken)
    {
        var temporary = marker + ".tmp";
        await using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None, 16 * 1024, FileOptions.Asynchronous | FileOptions.WriteThrough))
        {
            await JsonSerializer.SerializeAsync(stream, manifest, cancellationToken: cancellationToken);
            await stream.FlushAsync(cancellationToken);
            stream.Flush(true);
        }
        File.Move(temporary, marker, true);
    }

    private static async Task<string> ComputeSha256Async(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken));
    }

    private static IEnumerable<string> EnumerateRegularFiles(string root)
    {
        var pending = new Stack<string>(); pending.Push(root);
        while (pending.TryPop(out var current))
        {
            foreach (var directory in Directory.EnumerateDirectories(current))
                if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) == 0) pending.Push(directory);
            foreach (var file in Directory.EnumerateFiles(current))
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0) yield return file;
        }
    }

    private static void ValidateInstallationMediaDirectory(string root)
    {
        var installImage = new[] { "sources", "x64\\sources", "x86\\sources", "arm64\\sources" }
            .Any(folder => File.Exists(Path.Combine(root, folder, "install.wim")) || File.Exists(Path.Combine(root, folder, "install.esd")));
        var setup = File.Exists(Path.Combine(root, "setup.exe")) || new[] { "x64", "x86", "arm64" }.Any(arch => File.Exists(Path.Combine(root, arch, "setup.exe")));
        var boot = File.Exists(Path.Combine(root, "boot\\etfsboot.com")) || File.Exists(Path.Combine(root, "efi\\microsoft\\boot\\efisys.bin")) ||
            new[] { "x64", "x86", "arm64" }.Any(arch => File.Exists(Path.Combine(root, arch, "boot\\etfsboot.com")) || File.Exists(Path.Combine(root, arch, "efi\\microsoft\\boot\\efisys.bin")));
        if (!installImage || !setup || !boot) throw new InvalidDataException("A pasta precisa conter install.wim ou install.esd, setup.exe e arquivos de inicialização BIOS/UEFI.");
    }

    private static void EnsureSeparateDirectoryPaths(string source, string workspace)
    {
        static bool Contains(string parent, string child)
        {
            var relative = Path.GetRelativePath(parent, child);
            return relative == "." || (!relative.StartsWith("..", StringComparison.Ordinal) && !Path.IsPathRooted(relative));
        }
        if (Contains(source, workspace) || Contains(workspace, source)) throw new UnauthorizedAccessException("A pasta de trabalho e a origem precisam ser separadas; a cópia não pode entrar na origem.");
    }

    public static async Task<IsoWorkspaceManifest> ValidateWorkspaceAsync(string mediaRoot, string? workspaceRoot = null, CancellationToken cancellationToken = default)
    {
        var root = Path.GetFullPath(mediaRoot);
        var allowedRoot = Path.GetFullPath(workspaceRoot ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YnixOS Builder", "work"));
        var relative = Path.GetRelativePath(allowedRoot, root);
        if (relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative) || relative == ".") throw new UnauthorizedAccessException("A mídia deve estar dentro da pasta de trabalho isolada do YnixOS Builder.");
        var marker = Path.Combine(root, ManifestName);
        if (!Directory.Exists(root) || !File.Exists(marker)) throw new InvalidDataException("A pasta não possui um manifesto de cópia de mídia preparado pelo YnixOS Builder.");
        if ((File.GetAttributes(marker) & FileAttributes.ReparsePoint) != 0) throw new UnauthorizedAccessException("O manifesto da cópia de mídia não pode ser um link simbólico.");
        await using var stream = File.OpenRead(marker);
        var manifest = await JsonSerializer.DeserializeAsync<IsoWorkspaceManifest>(stream, cancellationToken: cancellationToken);
        if (manifest is null || manifest.Version != 1 || manifest.State != "preparada" || string.IsNullOrWhiteSpace(manifest.SourceIso) ||
            manifest.SourceSha256 is null || manifest.SourceSha256.Length != 64 || !manifest.SourceSha256.All(Uri.IsHexDigit))
            throw new InvalidDataException("O manifesto da cópia de mídia é inválido ou não está no estado preparado.");
        return manifest;
    }

    private static async Task CopyTreeAsync(string source, string destination, CancellationToken cancellationToken)
    {
        var pending = new Stack<(string Source, string Destination)>(); pending.Push((source, destination));
        while (pending.TryPop(out var current))
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var directory in Directory.EnumerateDirectories(current.Source))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var attributes = File.GetAttributes(directory);
                if ((attributes & FileAttributes.ReparsePoint) != 0) continue;
                var target = Path.Combine(current.Destination, Path.GetFileName(directory));
                Directory.CreateDirectory(target); pending.Push((directory, target));
            }
            foreach (var file in Directory.EnumerateFiles(current.Source))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var attributes = File.GetAttributes(file);
                if ((attributes & FileAttributes.ReparsePoint) != 0) continue;
                var target = Path.Combine(current.Destination, Path.GetFileName(file));
                var sourceInfo = new FileInfo(file);
                if (File.Exists(target))
                {
                    var targetInfo = new FileInfo(target);
                    if (targetInfo.Length == sourceInfo.Length && targetInfo.LastWriteTimeUtc == sourceInfo.LastWriteTimeUtc) continue;
                    File.Delete(target);
                }
                var partial = target + ".ynix-partial";
                if (File.Exists(partial)) File.Delete(partial);
                await using (var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
                await using (var output = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1024 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
                {
                    await input.CopyToAsync(output, 1024 * 1024, cancellationToken);
                    output.Flush(true);
                }
                File.SetLastWriteTimeUtc(partial, sourceInfo.LastWriteTimeUtc);
                File.Move(partial, target, true);
            }
        }
    }
}
