using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using YnixOS.Engine;

var services = new ServiceCollection();
services.AddYnixBuilderServices();
using var serviceProvider = services.BuildServiceProvider();
var argsList = args.ToList();
var json = new JsonSerializerOptions { WriteIndented = true };
var buildId = Guid.NewGuid().ToString("N");
var logPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YnixOS Builder", "logs");
var logger = serviceProvider.GetRequiredService<StructuredFileLogger>();
var timer = Stopwatch.StartNew();
var command = argsList.Count == 0 ? "ajuda" : argsList[0].ToLowerInvariant();
try
{
    if (argsList.Count == 0 || argsList[0] is "help" or "ajuda" or "--help" or "-h")
    {
        Console.WriteLine("YnixOS Builder · interface de linha de comando\n  ferramentas\n  analisar-iso <origem.iso> (monta temporariamente somente para leitura)\n  validar-iso <arquivo.iso> (confere estrutura, edições e inicialização)\n  imagem-info <install.wim|install.esd> (consulta índices com DISM)\n  perfil validar <perfil.json>\n  perfil importar <arquivo-externo.json> <pasta-de-perfis>\n  perfil exportar <perfil.json> <novo-arquivo.json>\n  perfil duplicar <perfil.json> <novo-id> <novo-nome> <pasta-de-perfis>\n  perfil comparar <primeiro.json> <segundo.json>\n  perfil aplicar <perfil.json> <pasta-da-mídia-preparada> (gera e valida autounattend.xml com configurações catalogadas)\n  simular <perfil.json> <origem.iso> <destino.iso>\n  midia preparar <origem.iso> (copia mídia ISO isoladamente)\n  midia preparar-pasta <pasta-da-mídia> (copia arquivos de instalação, por exemplo do pendrive)\n  midia gerar-iso <pasta-da-mídia-preparada> <novo-destino.iso>\n  imagem preparar <install.wim|install.esd> <índice> <pasta-de-trabalho> (exige terminal elevado)\n  imagem finalizar <pasta-da-sessão> confirmar|descartar (exige terminal elevado)\n  autonomo validar <arquivo.xml>\n  autonomo gerar <novo-arquivo.xml> <idioma> <região> <teclado-hex> <fuso-horário> <nome-computador|-> <x64|arm64>\n  autonomo aplicar <arquivo.xml> <pasta-da-mídia-preparada>\n  logs exportar <novo-arquivo.zip>\n\nOs nomes em inglês continuam aceitos como aliases por compatibilidade.");
        return;
    }
    switch (argsList[0].ToLowerInvariant())
    {
        case "ferramentas":
        case "tools": Console.WriteLine(JsonSerializer.Serialize(ToolDetector.Detect().Select(t => new { Nome = t.Name, Disponivel = t.Available, Caminho = t.Path, Requisito = t.Requirement }), json)); break;
        case "analisar-iso" when argsList.Count == 2:
        case "inspect" when argsList.Count == 2:
            var inspected = await serviceProvider.GetRequiredService<IsoInspectionService>().InspectAsync(argsList[1]);
            Console.WriteLine(JsonSerializer.Serialize(new { Origem = inspected.SourcePath, TamanhoBytes = inspected.SizeBytes, Sha256 = inspected.Sha256, CaminhoRelativoDaImagem = inspected.InstallImageRelativePath, InicializacaoBios = inspected.HasBiosBoot, InicializacaoUefi = inspected.HasUefiBoot, Imagem = new { Formato = inspected.Image.Format, Edicoes = inspected.Image.Editions.Select(ed => new { Indice = ed.Index, Nome = ed.Name, Descricao = ed.Description, TamanhoBytes = ed.SizeBytes, Arquitetura = ed.Architecture, Edicao = ed.Edition, Versao = ed.Version }) } }, json));
            break;
        case "imagem-info" when argsList.Count == 2:
        case "image-info" when argsList.Count == 2:
            var image = await serviceProvider.GetRequiredService<IDismImageInspector>().InspectAsync(argsList[1]);
            Console.WriteLine(JsonSerializer.Serialize(new { Caminho = image.Path, Formato = image.Format, Edicoes = image.Editions.Select(ed => new { Indice = ed.Index, Nome = ed.Name, Descricao = ed.Description, TamanhoBytes = ed.SizeBytes, Arquitetura = ed.Architecture, Edicao = ed.Edition, Versao = ed.Version }) }, json));
            break;
        case "validar-iso" when argsList.Count == 2:
            var finalIso = await serviceProvider.GetRequiredService<IFinalIsoInspector>().ValidateAsync(argsList[1]);
            Console.WriteLine(JsonSerializer.Serialize(new { Valida = finalIso.Valid, TamanhoBytes = finalIso.SizeBytes, Sha256 = finalIso.Sha256, InicializacaoBios = finalIso.HasBiosBoot, InicializacaoUefi = finalIso.HasUefiBoot, Edicoes = finalIso.Editions }, json));
            if (!finalIso.Valid) Environment.ExitCode = 2;
            break;
        case "midia" when argsList.Count == 3 && (argsList[1] is "preparar" or "prepare"):
        case "media" when argsList.Count == 3 && (argsList[1] is "preparar" or "prepare"):
            var workspace = await serviceProvider.GetRequiredService<IsoWorkspaceService>().CreateFromIsoAsync(argsList[2]);
            Console.WriteLine(JsonSerializer.Serialize(new { PastaDaMidia = workspace.MediaRoot, Origem = workspace.Manifest.SourceIso, Sha256DaOrigem = workspace.Manifest.SourceSha256 }, json));
            break;
        case "midia" when argsList.Count == 3 && argsList[1] == "preparar-pasta":
        case "media" when argsList.Count == 3 && argsList[1] == "prepare-folder":
            var folderWorkspace = await serviceProvider.GetRequiredService<IsoWorkspaceService>().CreateFromDirectoryAsync(argsList[2]);
            Console.WriteLine(JsonSerializer.Serialize(new { PastaDaMidia = folderWorkspace.MediaRoot, Origem = folderWorkspace.Manifest.SourceIso, Sha256DaImagemDeInstalacao = folderWorkspace.Manifest.SourceSha256 }, json));
            break;
        case "midia" when argsList.Count == 4 && (argsList[1] is "gerar-iso" or "build-iso"):
        case "media" when argsList.Count == 4 && (argsList[1] is "gerar-iso" or "build-iso"):
            var built = await serviceProvider.GetRequiredService<IsoBuildService>().BuildAsync(argsList[2], argsList[3]);
            Console.WriteLine(JsonSerializer.Serialize(new { Destino = built.OutputPath, TamanhoBytes = built.SizeBytes, Sha256 = built.Sha256, InicializacaoBios = built.HasBiosBoot, InicializacaoUefi = built.HasUefiBoot, Edicoes = built.Editions }, json));
            break;
        case "imagem" when argsList.Count == 5 && (argsList[1] is "preparar" or "prepare"):
        case "image" when argsList.Count == 5 && (argsList[1] is "preparar" or "prepare"):
            if (!int.TryParse(argsList[3], out var imageIndex) || imageIndex < 1) throw new ArgumentException("O índice da imagem deve ser um inteiro maior que zero.");
            var session = await serviceProvider.GetRequiredService<ImageMountService>().PrepareAndMountAsync(argsList[2], imageIndex, argsList[4]);
            Console.WriteLine(JsonSerializer.Serialize(new { PastaDaSessao = session.JobDirectory, ImagemDeTrabalho = session.WorkingImagePath, PastaMontada = session.MountDirectory, Indice = session.Index, Estado = session.State.ToString() }, json));
            break;
        case "imagem" when argsList.Count == 4 && (argsList[1] is "finalizar" or "finish"):
        case "image" when argsList.Count == 4 && (argsList[1] is "finalizar" or "finish"):
            var mountService = serviceProvider.GetRequiredService<ImageMountService>();
            var recovered = await mountService.RecoverAsync(argsList[2]);
            if (argsList[3] is "confirmar" or "commit") await recovered.ConfirmarAsync();
            else if (argsList[3] is "descartar" or "discard") await recovered.DescartarAsync();
            else throw new ArgumentException("Use confirmar ou descartar.");
            Console.WriteLine($"A imagem foi {(recovered.State == MountedImageState.Confirmada ? "confirmada" : "descartada")} com segurança.");
            break;
        case "perfil" when argsList.Count == 3 && (argsList[1] is "validar" or "validate"):
        case "profile" when argsList.Count == 3 && (argsList[1] is "validar" or "validate"):
            var loaded = await serviceProvider.GetRequiredService<ProfileService>().LoadAsync(argsList[2]);
            Console.WriteLine(JsonSerializer.Serialize(new { Perfil = loaded.Profile is null ? null : new { Identificador = loaded.Profile.Id, Nome = loaded.Profile.Name, Versao = loaded.Profile.Version, Descricao = loaded.Profile.Description, Risco = RiscoPt(loaded.Profile.RiskLevel), Aplicativos = loaded.Profile.Applications, Configuracoes = loaded.Profile.Settings, ComponentesProtegidos = loaded.Profile.ProtectedComponents.Select(ComponentePt) }, Problemas = loaded.Issues.Select(i => new { Codigo = i.Code, Mensagem = i.Message }) }, json));
            if (loaded.Profile is null || loaded.Issues.Count > 0) Environment.ExitCode = 2;
            break;
        case "perfil" when argsList.Count == 4 && argsList[1] is "aplicar":
        case "profile" when argsList.Count == 4 && argsList[1] is "apply":
            var profileToApply = await serviceProvider.GetRequiredService<ProfileService>().LoadAsync(argsList[2]);
            if (profileToApply.Profile is null || profileToApply.Issues.Count > 0) { Console.WriteLine(JsonSerializer.Serialize(new { Problemas = profileToApply.Issues.Select(i => new { Codigo = i.Code, Mensagem = i.Message }) }, json)); Environment.ExitCode = 2; break; }
            var appliedProfile = await serviceProvider.GetRequiredService<ProfileCustomizationService>().ApplyAsync(profileToApply.Profile, argsList[3]);
            Console.WriteLine(JsonSerializer.Serialize(new { Arquivo = appliedProfile.FilePath, TamanhoBytes = appliedProfile.SizeBytes, Sha256 = appliedProfile.Sha256, ConfiguracoesSolicitadas = profileToApply.Profile.Settings, ConfiguracoesAplicadas = ProfileCustomizationService.GetEffectiveSettings(profileToApply.Profile) }, json));
            break;
        case "perfil" when argsList.Count == 4 && argsList[1] == "importar":
            Console.WriteLine(JsonSerializer.Serialize(new { Arquivo = await serviceProvider.GetRequiredService<ProfileService>().ImportAsync(argsList[2], argsList[3]) }, json));
            break;
        case "perfil" when argsList.Count == 4 && argsList[1] == "exportar":
            Console.WriteLine(JsonSerializer.Serialize(new { Arquivo = await serviceProvider.GetRequiredService<ProfileService>().ExportAsync(argsList[2], argsList[3]) }, json));
            break;
        case "perfil" when argsList.Count == 6 && argsList[1] == "duplicar":
            Console.WriteLine(JsonSerializer.Serialize(new { Arquivo = await serviceProvider.GetRequiredService<ProfileService>().DuplicateAsync(argsList[2], argsList[3], argsList[4], argsList[5]) }, json));
            break;
        case "perfil" when argsList.Count == 4 && argsList[1] == "comparar":
            var profileDiff = await serviceProvider.GetRequiredService<ProfileService>().CompareAsync(argsList[2], argsList[3]);
            Console.WriteLine(JsonSerializer.Serialize(new { Alteracoes = profileDiff }, json));
            break;
        case "simular" when argsList.Count == 4:
        case "dry-run" when argsList.Count == 4:
            var p = await serviceProvider.GetRequiredService<ProfileService>().LoadAsync(argsList[1]);
            if (p.Profile is null || p.Issues.Count > 0) { Console.WriteLine(JsonSerializer.Serialize(new { Problemas = p.Issues.Select(i => new { Codigo = i.Code, Mensagem = i.Message }) }, json)); Environment.ExitCode = 2; break; }
            var report = await serviceProvider.GetRequiredService<DryRunService>().PlanAsync(p.Profile, argsList[2], argsList[3]);
            Console.WriteLine(JsonSerializer.Serialize(new { Perfil = report.ProfileId, CriadoEmUtc = report.CreatedAt, PodeProsseguir = report.CanProceed, AplicativosSolicitados = report.RequestedApplications, ConfiguracoesSolicitadas = report.RequestedSettings, ComponentesProtegidos = report.ProtectedComponents.Select(ComponentePt), Operacoes = report.Operations.Select(op => new { Operacao = OperacaoPt(op.Id), Descricao = op.Description, Risco = RiscoPt(op.Risk), Destrutiva = op.Destructive }), Bloqueios = report.Issues.Select(i => new { Codigo = i.Code, Mensagem = i.Message }) }, json));
            if (!report.CanProceed) Environment.ExitCode = 2;
            break;
        case "autonomo" when argsList.Count == 3 && (argsList[1] is "validar" or "validate"):
        case "unattend" when argsList.Count == 3 && (argsList[1] is "validar" or "validate"):
            var xml = await File.ReadAllTextAsync(argsList[2]); var validation = serviceProvider.GetRequiredService<UnattendService>().Validate(xml); Console.WriteLine(JsonSerializer.Serialize(new { Valido = validation.IsValid, Problemas = validation.Errors, EscopoVerificado = validation.Scope }, json)); if (!validation.IsValid) Environment.ExitCode = 2; break;
        case "autonomo" when argsList.Count == 4 && (argsList[1] is "aplicar" or "apply"):
        case "unattend" when argsList.Count == 4 && (argsList[1] is "aplicar" or "apply"):
            var placed = await serviceProvider.GetRequiredService<UnattendMediaService>().ApplyAsync(argsList[3], argsList[2]);
            Console.WriteLine(JsonSerializer.Serialize(new { Caminho = placed.FilePath, TamanhoBytes = placed.SizeBytes, Sha256 = placed.Sha256 }, json));
            break;
        case "autonomo" when argsList.Count == 9 && (argsList[1] is "gerar" or "generate"):
        case "unattend" when argsList.Count == 9 && (argsList[1] is "gerar" or "generate"):
            var options = new UnattendOptions(argsList[3], argsList[4], argsList[5], argsList[6], argsList[7] == "-" ? null : argsList[7], argsList[8]);
            var generated = serviceProvider.GetRequiredService<UnattendService>().Generate(options); var output = Path.GetFullPath(argsList[2]); await using (var file = new FileStream(output, FileMode.CreateNew, FileAccess.Write, FileShare.None)) await file.WriteAsync(System.Text.Encoding.UTF8.GetBytes(generated)); Console.WriteLine($"Arquivo de instalação autônoma criado: {output}"); break;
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
    timer.Stop(); Console.Error.WriteLine($"A operação falhou: {MensagemPt(ex.Message)}"); Environment.ExitCode = 1;
    try { await logger.WriteAsync(new(DateTimeOffset.UtcNow, buildId, "cli", command, 1, timer.ElapsedMilliseconds, "failed", ex.GetType().Name, [])); } catch { Console.Error.WriteLine("Não foi possível gravar o log da operação."); }
}

static string MensagemPt(string mensagem) =>
    (mensagem.Contains("código 740", StringComparison.OrdinalIgnoreCase) || mensagem.Contains("error: 740", StringComparison.OrdinalIgnoreCase) || mensagem.Contains("error 740", StringComparison.OrdinalIgnoreCase))
        ? "O DISM precisa de permissões de administrador para esta operação. Execute a CLI como administrador; a imagem de origem não foi alterada."
        : mensagem;

static string RiscoPt(string risco) => risco.ToUpperInvariant() switch
{
    "SAFE" => "SEGURO",
    "ADVANCED" => "AVANÇADO",
    "EXPERIMENTAL" => "EXPERIMENTAL",
    _ => risco
};

static string ComponentePt(string componente) => componente switch
{
    "Windows Defender" => "Microsoft Defender",
    "Windows Firewall" => "Firewall do Windows",
    "Secure Boot" => "Inicialização segura (Secure Boot)",
    "Windows Installer" => "Instalador do Windows",
    "Network Components" => "Componentes de rede",
    "Boot Components" => "Componentes de inicialização",
    "Servicing Stack" => "Pilha de manutenção do Windows",
    "Essential Drivers" => "Drivers essenciais",
    "Update Infrastructure" => "Infraestrutura de atualização",
    "Windows Shell" => "Interface do Windows",
    "Modern App Dependencies" => "Dependências de aplicativos modernos",
    _ => componente
};

static string OperacaoPt(string operacao) => operacao switch
{
    "inspect" => "analisar",
    "extract" => "preparar-copia",
    "mount" => "montar-imagem",
    "customize" => "personalizar",
    "rebuild" => "reconstruir-iso",
    _ => operacao
};
