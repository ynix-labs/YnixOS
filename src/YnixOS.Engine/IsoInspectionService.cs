using System.Diagnostics;
using System.Text.Json;
using YnixOS.Core;

namespace YnixOS.Engine;

public sealed record IsoInspectionResult(string SourcePath, long SizeBytes, string Sha256, string InstallImageRelativePath, bool HasBiosBoot, bool HasUefiBoot, DismImageInfo Image);

/// <summary>Temporarily mounts source ISO for read-only file discovery and always requests dismount.</summary>
public sealed class IsoInspectionService
{
    private const string MountScript = "$ErrorActionPreference='Stop'; $p=$env:YNIX_ISO_PATH; $d=Mount-DiskImage -ImagePath $p -Access ReadOnly -PassThru -ErrorAction Stop; Start-Sleep -Milliseconds 400; $v=Get-DiskImage -ImagePath $p | Get-Volume | Where-Object DriveLetter | Select-Object -First 1 -ExpandProperty DriveLetter; if (-not $v) { throw 'A ISO montada não recebeu uma letra de unidade.' }; [Console]::WriteLine($v)";
    private const string DismountScript = "$ErrorActionPreference='Stop'; $d=Get-DiskImage -ImagePath $env:YNIX_ISO_PATH -ErrorAction SilentlyContinue; if ($d -and $d.Attached) { Dismount-DiskImage -ImagePath $env:YNIX_ISO_PATH -ErrorAction Stop }";

    public async Task<IsoInspectionResult> InspectAsync(string isoPath, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
    {
        var full = Path.GetFullPath(isoPath);
        var baseInfo = await new ImageInspector().InspectAsync(full, cancellationToken);
        if (baseInfo.Issues.Count != 0) throw new InvalidDataException("A origem não é uma imagem ISO 9660 ou UDF válida: " + string.Join("; ", baseInfo.Issues.Select(i => i.Message)));
        var mounted = false;
        try
        {
            mounted = true;
            var drive = await RunPowerShellAsync(MountScript, full, timeout ?? TimeSpan.FromMinutes(2), cancellationToken);
            var root = drive.Trim();
            if (root.Length != 1 || !char.IsAsciiLetter(root[0])) throw new InvalidDataException("O PowerShell não retornou uma letra válida para a imagem montada.");
            var mediaRoot = $"{root}:\\";
            var candidates = new[] { "sources", "x64\\sources", "x86\\sources", "arm64\\sources" }
                .Select(folder => new[] { Path.Combine(mediaRoot, folder, "install.wim"), Path.Combine(mediaRoot, folder, "install.esd") })
                .SelectMany(paths => paths).FirstOrDefault(File.Exists);
            var image = candidates;
            if (image is null) throw new InvalidDataException("A ISO montada não contém install.wim nem install.esd nas pastas de instalação conhecidas.");
            var dismInfo = await new DismImageInspector().InspectAsync(image, timeout, cancellationToken);
            var architectureRoot = Path.GetDirectoryName(Path.GetDirectoryName(image)!)!;
            var bios = File.Exists(Path.Combine(mediaRoot, "boot", "etfsboot.com")) || File.Exists(Path.Combine(architectureRoot, "boot", "etfsboot.com"));
            var efi = File.Exists(Path.Combine(mediaRoot, "efi", "microsoft", "boot", "efisys.bin")) || File.Exists(Path.Combine(architectureRoot, "efi", "microsoft", "boot", "efisys.bin"));
            var relativeImage = Path.GetRelativePath(mediaRoot, image);
            return new(full, baseInfo.SizeBytes, baseInfo.Sha256, relativeImage, bios, efi, dismInfo);
        }
        finally
        {
            if (mounted)
            {
                try { await RunPowerShellAsync(DismountScript, full, TimeSpan.FromMinutes(1), CancellationToken.None); }
                catch (Exception ex) { throw new IOException("A análise terminou, mas o Windows não conseguiu desmontar a ISO de origem. Desmonte-a no Explorador de Arquivos ou execute Dismount-DiskImage com o caminho da origem.", ex); }
            }
        }
    }

    private static async Task<string> RunPowerShellAsync(string script, string isoPath, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var executable = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
        if (!File.Exists(executable)) throw new FileNotFoundException("O Windows PowerShell não foi encontrado.", executable);
        using var process = new Process { StartInfo = new ProcessStartInfo(executable) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true } };
        process.StartInfo.ArgumentList.Add("-NoLogo"); process.StartInfo.ArgumentList.Add("-NoProfile"); process.StartInfo.ArgumentList.Add("-NonInteractive"); process.StartInfo.ArgumentList.Add("-Command"); process.StartInfo.ArgumentList.Add(script); process.StartInfo.Environment["YNIX_ISO_PATH"] = isoPath;
        if (!process.Start()) throw new InvalidOperationException("Não foi possível iniciar o Windows PowerShell.");
        var stdout = process.StandardOutput.ReadToEndAsync(); var stderr = process.StandardError.ReadToEndAsync();
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken); timeoutSource.CancelAfter(timeout);
        try { await process.WaitForExitAsync(timeoutSource.Token); }
        catch (OperationCanceledException) { try { process.Kill(true); } catch (InvalidOperationException) { } throw; }
        var output = await stdout; var error = await stderr;
        if (process.ExitCode != 0) throw new InvalidOperationException($"A operação na ISO do Windows falhou (código {process.ExitCode}): {error.Trim()}");
        return output.Trim();
    }
}


