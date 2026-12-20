using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;
using YnixOS.Engine;

var argsList = args.ToList();
var json = new JsonSerializerOptions { WriteIndented = true };
var buildId = Guid.NewGuid().ToString("N");
var logPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YnixOS Builder", "logs");
var logger = new StructuredFileLogger(logPath);
var timer = Stopwatch.StartNew();
var command = argsList.Count == 0 ? "ajuda" : argsList[0].ToLowerInvariant();
try
{
    if (argsList.Count == 0 || argsList[0] is "help" or "ajuda" or "--help" or "-h")
    {
        Console.WriteLine("YnixOS Builder · interface de linha de comando\n  ferramentas\n  analisar-iso <origem.iso> (monta temporariamente somente para leitura)\n  imagem-info <install.wim|install.esd> (consulta índices com DISM)\n  perfil validar <perfil.json>\n  simular <perfil.json> <origem.iso> <destino.iso>\n  autonomo validar <arquivo.xml>\n  autonomo gerar <novo-arquivo.xml> <idioma> <região> <teclado-hex> <fuso-horário> <nome-computador|-> <x64|arm64>\n  logs exportar <novo-arquivo.zip>\n\nOs nomes em inglês (tools, inspect, image-info, profile, dry-run e unattend) continuam aceitos como aliases.");
        return;
    }
    switch (argsList[0].ToLowerInvariant())
    {
        case "ferramentas":
        case "tools": Console.WriteLine(JsonSerializer.Serialize(ToolDetector.Detect(), json)); break;
        case "analisar-iso" when argsList.Count == 2:
        case "inspect" when argsList.Count == 2: Console.WriteLine(JsonSerializer.Serialize(await new IsoInspectionService().InspectAsync(argsList[1]), json)); break;
        case "imagem-info" when argsList.Count == 2:
        case "image-info" when argsList.Count == 2:
            var image = await new DismImageInspector().InspectAsync(argsList[1]);
            Console.WriteLine(JsonSerializer.Serialize(new { Caminho = image.Path, Formato = image.Format, Edicoes = image.Editions.Select(ed => new { Indice = ed.Index, Nome = ed.Name, Descricao = ed.Description, TamanhoBytes = ed.SizeBytes, Arquitetura = ed.Architecture, Edicao = ed.Edition, Versao = ed.Version }) }, json));
            break;
        case "perfil" when argsList.Count == 3 && (argsList[1] is "validar" or "validate"):
        case "profile" when argsList.Count == 3 && (argsList[1] is "validar" or "validate"):
            var loaded = await new ProfileService().LoadAsync(argsList[2]);
            Console.WriteLine(JsonSerializer.Serialize(new { Perfil = loaded.Profile, Problemas = loaded.Issues }, json));
            if (loaded.Profile is null || loaded.Issues.Count > 0) Environment.ExitCode = 2;
            break;
        case "simular" when argsList.Count == 4:
        case "dry-run" when argsList.Count == 4:
            var p = await new ProfileService().LoadAsync(argsList[1]);
            if (p.Profile is null || p.Issues.Count > 0) { Console.WriteLine(JsonSerializer.Serialize(new { Problemas = p.Issues }, json)); Environment.ExitCode = 2; break; }
            var report = await new DryRunService().PlanAsync(p.Profile, argsList[2], argsList[3]);
            Console.WriteLine(JsonSerializer.Serialize(new { Perfil = report.ProfileId, CriadoEmUtc = report.CreatedAt, PodeProsseguir = report.CanProceed, Operacoes = report.Operations.Select(op => new { op.Id, Descricao = op.Description, Risco = op.Risk, Destrutiva = op.Destructive }), Bloqueios = report.Issues }, json));
            if (!report.CanProceed) Environment.ExitCode = 2;
            break;
        case "autonomo" when argsList.Count == 3 && (argsList[1] is "validar" or "validate"):
        case "unattend" when argsList.Count == 3 && (argsList[1] is "validar" or "validate"):
            var xml = await File.ReadAllTextAsync(argsList[2]); var validation = new UnattendService().Validate(xml); Console.WriteLine(JsonSerializer.Serialize(new { Valido = validation.IsValid, Problemas = validation.Errors, EscopoVerificado = validation.Scope }, json)); if (!validation.IsValid) Environment.ExitCode = 2; break;
        case "autonomo" when argsList.Count == 9 && (argsList[1] is "gerar" or "generate"):
        case "unattend" when argsList.Count == 9 && (argsList[1] is "gerar" or "generate"):
            var options = new UnattendOptions(argsList[3], argsList[4], argsList[5], argsList[6], argsList[7] == "-" ? null : argsList[7], argsList[8]);
            var generated = new UnattendService().Generate(options); var output = Path.GetFullPath(argsList[2]); await using (var file = new FileStream(output, FileMode.CreateNew, FileAccess.Write, FileShare.None)) await file.WriteAsync(System.Text.Encoding.UTF8.GetBytes(generated)); Console.WriteLine($"Arquivo de instalação autônoma criado: {output}"); break;
        case "logs" when argsList.Count == 3 && (argsList[1] is "exportar" or "export"):
            var archivePath = Path.GetFullPath(argsList[2]); if (File.Exists(archivePath)) throw new IOException("O arquivo de destino do pacote de logs já existe.");
            using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create)) foreach (var log in Directory.EnumerateFiles(logPath, "operations*.jsonl")) archive.CreateEntryFromFile(log, Path.GetFileName(log), CompressionLevel.Optimal);
            Console.WriteLine($"Logs estruturados exportados para: {archivePath}"); break;
        default: Console.Error.WriteLine("Comando inválido. Execute 'ajuda'."); Environment.ExitCode = 2; break;
    }
    timer.Stop();
    await logger.WriteAsync(new(DateTimeOffset.UtcNow, buildId, "cli", command, Environment.ExitCode, timer.ElapsedMilliseconds, Environment.ExitCode == 0 ? "success" : "failed", Environment.ExitCode == 0 ? null : "cli.nonzero", []));
}
catch (Exception ex)
{
    timer.Stop(); Console.Error.WriteLine($"A operação falhou: {ex.Message}"); Environment.ExitCode = 1;
    try { await logger.WriteAsync(new(DateTimeOffset.UtcNow, buildId, "cli", command, 1, timer.ElapsedMilliseconds, "failed", ex.GetType().Name, [])); } catch { Console.Error.WriteLine("Não foi possível gravar o log da operação."); }
}
