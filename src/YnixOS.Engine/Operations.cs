using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using YnixOS.Core;

namespace YnixOS.Engine;

public sealed record OperationLogEntry(DateTimeOffset TimestampUtc, string BuildId, string Stage, string Operation, int? ExitCode, long DurationMilliseconds, string Result, string? ErrorCode, IReadOnlyList<string> Files);

/// <summary>Bounded JSON Lines logger. File paths are caller-supplied and should omit secrets or personal data.</summary>
public sealed class StructuredFileLogger
{
    private readonly string _directory;
    private readonly long _maximumBytes;
    private readonly int _retainedFiles;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };

    public StructuredFileLogger(string directory, long maximumBytes = 5 * 1024 * 1024, int retainedFiles = 5)
    {
        if (maximumBytes < 1024 || retainedFiles < 1) throw new ArgumentOutOfRangeException(nameof(maximumBytes));
        _directory = Path.GetFullPath(directory); _maximumBytes = maximumBytes; _retainedFiles = retainedFiles;
    }

    public async Task WriteAsync(OperationLogEntry entry, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            Directory.CreateDirectory(_directory);
            var current = Path.Combine(_directory, "operations.jsonl");
            var line = JsonSerializer.Serialize(entry, JsonOptions) + Environment.NewLine;
            var bytes = System.Text.Encoding.UTF8.GetByteCount(line);
            if (File.Exists(current) && new FileInfo(current).Length + bytes > _maximumBytes) Rotate(current);
            await File.AppendAllTextAsync(current, line, System.Text.Encoding.UTF8, cancellationToken);
        }
        finally { _gate.Release(); }
    }

    private void Rotate(string current)
    {
        var oldest = Path.Combine(_directory, $"operations.{_retainedFiles}.jsonl");
        if (File.Exists(oldest)) File.Delete(oldest);
        for (var i = _retainedFiles - 1; i >= 1; i--)
        {
            var from = Path.Combine(_directory, $"operations.{i}.jsonl");
            if (File.Exists(from)) File.Move(from, Path.Combine(_directory, $"operations.{i + 1}.jsonl"), true);
        }
        File.Move(current, Path.Combine(_directory, "operations.1.jsonl"), true);
    }
}

public sealed record ImageEdition(int Index, string Name, string? Description, long? SizeBytes, string? Architecture, string? Edition, string? Version);
public sealed record DismImageInfo(string Path, string Format, IReadOnlyList<ImageEdition> Editions);
public interface IDismImageInspector { Task<DismImageInfo> InspectAsync(string imagePath, TimeSpan? timeout = null, CancellationToken cancellationToken = default); }

/// <summary>Read-only DISM inspection of a WIM/ESD. Runs with fixed arguments and a bounded timeout.</summary>
public sealed class DismImageInspector : IDismImageInspector
{
    private readonly ILogger<DismImageInspector>? _logger;
    public DismImageInspector(ILogger<DismImageInspector>? logger = null) => _logger = logger;

    public async Task<DismImageInfo> InspectAsync(string imagePath, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
    {
        var full = Path.GetFullPath(imagePath);
        if (!File.Exists(full)) throw new FileNotFoundException("A imagem do Windows não foi encontrada.", full);
        var ext = Path.GetExtension(full);
        if (!ext.Equals(".wim", StringComparison.OrdinalIgnoreCase) && !ext.Equals(".esd", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Somente arquivos .wim e .esd podem ser analisados.", nameof(imagePath));
        _logger?.LogInformation("Consultando os índices de uma imagem {Format}.", ext.TrimStart('.').ToUpperInvariant());
        var dism = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "dism.exe");
        if (!File.Exists(dism)) throw new FileNotFoundException("O DISM não foi encontrado na pasta do sistema do Windows.", dism);
        var stdout = await RunDismAsync(dism, ["/English", "/Get-WimInfo", $"/WimFile:{full}"], timeout ?? TimeSpan.FromMinutes(2), cancellationToken);
        var editions = ParseEnglishOutput(stdout);
        if (editions.Count == 0) throw new InvalidDataException("O DISM terminou, mas nenhum índice de imagem pôde ser lido da saída.");
        var detailedEditions = new List<ImageEdition>(editions.Count);
        foreach (var item in editions)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var detail = await RunDismAsync(dism, ["/English", "/Get-WimInfo", $"/WimFile:{full}", $"/Index:{item.Index}"], timeout ?? TimeSpan.FromMinutes(2), cancellationToken);
                var data = ParseEnglishOutput(detail).SingleOrDefault();
                detailedEditions.Add(data is null ? item : item with { Architecture = data.Architecture, Edition = data.Edition, Version = data.Version });
            }
            catch (InvalidOperationException) { _logger?.LogWarning("O DISM não retornou os metadados detalhados do índice {Index}.", item.Index); detailedEditions.Add(item); }
        }
        _logger?.LogInformation("O DISM encontrou {Count} índice(s) de imagem.", detailedEditions.Count);
        return new(full, ext.TrimStart('.').ToUpperInvariant(), detailedEditions);
    }

    private static async Task<string> RunDismAsync(string executable, IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var process = new System.Diagnostics.Process { StartInfo = new System.Diagnostics.ProcessStartInfo(executable) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true } };
        foreach (var argument in arguments) process.StartInfo.ArgumentList.Add(argument);
        if (!process.Start()) throw new InvalidOperationException("Não foi possível iniciar o DISM.");
        var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken); var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken); timeoutSource.CancelAfter(timeout);
        try { await process.WaitForExitAsync(timeoutSource.Token); }
        catch (OperationCanceledException) { try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { } throw; }
        var stdout = await stdoutTask; var stderr = await stderrTask;
        if (process.ExitCode != 0) throw new InvalidOperationException($"A consulta ao DISM falhou (código {process.ExitCode}): {stderr.Trim()} {stdout.Trim()}");
        return stdout;
    }

    public static IReadOnlyList<ImageEdition> ParseEnglishOutput(string output)
    {
        var result = new List<ImageEdition>(); int? index = null; string? name = null; string? description = null; long? size = null; string? architecture = null; string? edition = null; string? version = null;
        void Flush() { if (index.HasValue) result.Add(new(index.Value, name ?? "Desconhecido", description, size, architecture, edition, version)); index = null; name = null; description = null; size = null; architecture = null; edition = null; version = null; }
        foreach (var raw in output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = raw.Trim(); var colon = line.IndexOf(':'); if (colon <= 0) continue;
            var key = line[..colon].Trim(); var value = line[(colon + 1)..].Trim();
            if (key.Equals("Index", StringComparison.OrdinalIgnoreCase) && int.TryParse(value, out var parsed)) { Flush(); index = parsed; }
            else if (index.HasValue && key.Equals("Name", StringComparison.OrdinalIgnoreCase)) name = value;
            else if (index.HasValue && key.Equals("Description", StringComparison.OrdinalIgnoreCase)) description = value;
            else if (index.HasValue && key.Equals("Architecture", StringComparison.OrdinalIgnoreCase)) architecture = value;
            else if (index.HasValue && key.Equals("Edition", StringComparison.OrdinalIgnoreCase)) edition = value;
            else if (index.HasValue && key.Equals("Version", StringComparison.OrdinalIgnoreCase)) version = value;
            else if (index.HasValue && key.Equals("Size", StringComparison.OrdinalIgnoreCase))
            {
                // DISM formats byte counts with the current Windows locale; /English
                // still returns dotted thousands separators on some installations.
                var digits = new string(value.TakeWhile(c => char.IsDigit(c) || c == ',' || c == '.').ToArray())
                    .Replace(",", "", StringComparison.Ordinal)
                    .Replace(".", "", StringComparison.Ordinal);
                if (long.TryParse(digits, out var parsedSize)) size = parsedSize;
            }
        }
        Flush(); return result;
    }
}

