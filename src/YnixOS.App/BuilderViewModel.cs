using System.IO;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using YnixOS.Core;
using YnixOS.Engine;

namespace YnixOS.App;

public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null) { if (EqualityComparer<T>.Default.Equals(field, value)) return false; field = value; PropertyChanged?.Invoke(this, new(name)); return true; }
    protected void Raise([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));
}

public sealed class AsyncCommand(Func<Task> execute) : ICommand
{
    private bool _running;
    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? parameter) => !_running;
    public async void Execute(object? parameter) { if (_running) return; _running = true; CanExecuteChanged?.Invoke(this, EventArgs.Empty); try { await execute(); } finally { _running = false; CanExecuteChanged?.Invoke(this, EventArgs.Empty); } }
}

public sealed class BuilderViewModel : ObservableObject
{
    public System.Collections.ObjectModel.ObservableCollection<string> RecentLogs { get; } = [];
    private string _isoPath = ""; private string _usbSourceDirectory = ""; private string _outputPath = ""; private string _answerFilePath = ""; private string _mediaDirectory = ""; private string _uiLanguage = "pt-BR"; private string _userLocale = "pt-BR"; private string _inputLocale = "0416:00000416"; private string _timeZone = "E. South America Standard Time"; private string _computerName = ""; private string _architecture = "x64"; private string _status = "Pronto. Selecione uma ISO para analisar."; private string _report = "Nenhuma imagem foi analisada ainda."; private CustomizationProfile? _selectedProfile;
    private readonly string _profileDirectory = Path.Combine(AppContext.BaseDirectory, "profiles");
    private readonly StructuredFileLogger _logger;
    private readonly ProfileService _profiles;
    private readonly IsoInspectionService _isoInspection;
    private readonly DryRunService _dryRun;
    private readonly UnattendService _unattend;
    private readonly UnattendFileService _unattendFiles;
    private readonly UnattendMediaService _unattendMedia;
    private readonly ProfileCustomizationService _profileCustomization;
    private readonly IsoWorkspaceService _isoWorkspace;
    private readonly IsoBuildService _isoBuild;
    public BuilderViewModel(StructuredFileLogger logger, ProfileService profiles, IsoInspectionService isoInspection, DryRunService dryRun, UnattendService unattend, UnattendFileService unattendFiles, UnattendMediaService unattendMedia, ProfileCustomizationService profileCustomization, IsoWorkspaceService isoWorkspace, IsoBuildService isoBuild)
    {
        _logger = logger; _profiles = profiles; _isoInspection = isoInspection; _dryRun = dryRun; _unattend = unattend; _unattendFiles = unattendFiles; _unattendMedia = unattendMedia; _profileCustomization = profileCustomization; _isoWorkspace = isoWorkspace; _isoBuild = isoBuild;
        RecentLogs.Add($"{DateTime.Now:HH:mm:ss}  Aplicativo iniciado  ·  pronto");
        InspectIsoCommand = new AsyncCommand(InspectIsoAsync); ValidateProfileCommand = new AsyncCommand(ValidateProfileAsync); ApplyProfileCommand = new AsyncCommand(ApplyProfileAsync); DryRunCommand = new AsyncCommand(RunDryRunAsync); GenerateUnattendCommand = new AsyncCommand(GenerateUnattendAsync); ValidateUnattendCommand = new AsyncCommand(ValidateUnattendAsync); ApplyUnattendCommand = new AsyncCommand(ApplyUnattendAsync); PrepareMediaCommand = new AsyncCommand(PrepareMediaAsync); PrepareUsbMediaCommand = new AsyncCommand(PrepareUsbMediaAsync); BuildIsoCommand = new AsyncCommand(BuildIsoAsync);
    }
    public System.Collections.ObjectModel.ObservableCollection<CustomizationProfile> Profiles { get; } = [];
    public string IsoPath { get => _isoPath; set => Set(ref _isoPath, value); }
    public string UsbSourceDirectory { get => _usbSourceDirectory; set => Set(ref _usbSourceDirectory, value); }
    public string OutputPath { get => _outputPath; set => Set(ref _outputPath, value); }
    public string AnswerFilePath { get => _answerFilePath; set => Set(ref _answerFilePath, value); }
    public string MediaDirectory { get => _mediaDirectory; set => Set(ref _mediaDirectory, value); }
    public string UiLanguage { get => _uiLanguage; set => Set(ref _uiLanguage, value); }
    public string UserLocale { get => _userLocale; set => Set(ref _userLocale, value); }
    public string InputLocale { get => _inputLocale; set => Set(ref _inputLocale, value); }
    public string TimeZone { get => _timeZone; set => Set(ref _timeZone, value); }
    public string ComputerName { get => _computerName; set => Set(ref _computerName, value); }
    public string Architecture { get => _architecture; set => Set(ref _architecture, value); }
    public string Status { get => _status; set => Set(ref _status, value); }
    public string Report { get => _report; set => Set(ref _report, value); }
    public CustomizationProfile? SelectedProfile { get => _selectedProfile; set { if (Set(ref _selectedProfile, value)) Raise(nameof(ProfileSummary)); } }
    public string ProfileSummary => SelectedProfile is null ? "Nenhum perfil carregado." : $"{SelectedProfile.Description}\nRisco: {RiskPt(SelectedProfile.RiskLevel)} · Versão {SelectedProfile.Version}";
    public string ToolSummary => string.Join("    ·    ", ToolDetector.Detect().Select(t => $"{t.Name}: {(t.Available ? "disponível" : "não encontrado")}"));
    public ICommand InspectIsoCommand { get; }
    public ICommand ValidateProfileCommand { get; }
    public ICommand ApplyProfileCommand { get; }
    public ICommand DryRunCommand { get; }
    public ICommand GenerateUnattendCommand { get; }
    public ICommand ValidateUnattendCommand { get; }
    public ICommand ApplyUnattendCommand { get; }
    public ICommand PrepareMediaCommand { get; }
    public ICommand PrepareUsbMediaCommand { get; }
    public ICommand BuildIsoCommand { get; }

    public async Task LoadProfilesAsync()
    {
        Profiles.Clear();
        if (!Directory.Exists(_profileDirectory)) { Status = "A pasta de perfis não foi encontrada junto ao aplicativo."; return; }
        foreach (var file in Directory.EnumerateFiles(_profileDirectory, "*.json").OrderBy(x => x))
        {
            var loaded = await _profiles.LoadAsync(file);
            if (loaded.Profile is not null && loaded.Issues.Count == 0) Profiles.Add(loaded.Profile);
        }
        SelectedProfile = Profiles.FirstOrDefault();
        if (Profiles.Count == 0) Status = "Nenhum perfil válido foi encontrado.";
    }

    private async Task InspectIsoAsync()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            if (string.IsNullOrWhiteSpace(IsoPath)) { Status = "Selecione uma ISO de origem primeiro."; return; }
            Status = "Analisando a ISO. O Windows poderá solicitar permissão para montar a origem somente para leitura…";
            var result = await _isoInspection.InspectAsync(IsoPath);
            Report = $"SHA-256  {result.Sha256}\nTamanho  {result.SizeBytes:N0} bytes\nImagem de instalação  {result.InstallImageRelativePath}\nEdições  {string.Join(", ", result.Image.Editions.Select(e => $"{e.Index}: {e.Name}"))}\nInicialização BIOS  {(result.HasBiosBoot ? "arquivo encontrado" : "arquivo não encontrado")}\nInicialização UEFI  {(result.HasUefiBoot ? "arquivo encontrado" : "arquivo não encontrado")}\nArquitetura  {string.Join(", ", result.Image.Editions.Select(e => e.Architecture).Where(a => a is not null).Distinct())}\nVersão do Windows  {string.Join(", ", result.Image.Editions.Select(e => e.Version).Where(v => v is not null).Distinct())}";
            Status = "Análise da ISO concluída. Isso não comprova que a mídia inicializa.";
            await LogAsync("iso-inspect", watch, "success", null);
        }
        catch (Exception ex) { Status = "Falha ao analisar a ISO: " + MensagemPt(ex.Message); await LogAsync("iso-inspect", watch, "failed", ex.GetType().Name); }
    }

    private async Task ValidateProfileAsync()
    {
        if (SelectedProfile is null) { Status = "Selecione um perfil primeiro."; return; }
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var issues = ProfileCustomizationService.ValidateProfile(SelectedProfile);
        Status = issues.Count == 0 ? $"O perfil '{SelectedProfile.Name}' é válido." : string.Join(Environment.NewLine, issues.Select(i => $"{i.Code}: {MensagemPt(i.Message)}"));
        await LogAsync("profile-validate", watch, issues.Count == 0 ? "success" : "failed", issues.Count == 0 ? null : "profile.invalid");
    }

    private async Task ApplyProfileAsync()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            if (SelectedProfile is null) throw new InvalidOperationException("Selecione um perfil primeiro.");
            if (string.IsNullOrWhiteSpace(MediaDirectory)) throw new DirectoryNotFoundException("Prepare ou selecione uma cópia isolada da mídia primeiro.");
            var result = await _profileCustomization.ApplyAsync(SelectedProfile, MediaDirectory);
            AnswerFilePath = result.FilePath;
            Report = $"Configurações do perfil aplicadas à cópia da mídia.\nArquivo: {result.FilePath}\nConfigurações: {(SelectedProfile.Settings.Length == 0 ? "padrões PT-BR seguros" : string.Join(", ", SelectedProfile.Settings))}\nSHA-256: {result.Sha256}\n\nNenhum aplicativo foi removido e a mídia original não foi alterada.";
            Status = "Configurações catalogadas aplicadas como XML de instalação autônoma validado.";
            await LogAsync("profile-apply", watch, "success", null);
        }
        catch (Exception ex) { Status = "Falha ao aplicar perfil: " + MensagemPt(ex.Message); await LogAsync("profile-apply", watch, "failed", ex.GetType().Name); }
    }

    private async Task RunDryRunAsync()
    {
        if (SelectedProfile is null) { Status = "Selecione um perfil primeiro."; return; }
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var result = await _dryRun.PlanAsync(SelectedProfile, IsoPath, OutputPath);
            var lines = new List<string> { $"Perfil: {SelectedProfile.Name}", $"Resultado: {(result.CanProceed ? "apto para prosseguir" : "bloqueado")}", "", "Etapas planejadas:" };
            lines.AddRange(result.Operations.Select((op, i) => $"{i + 1}. {op.Description} — {RiskPt(op.Risk)}"));
            lines.Add(""); lines.Add("Aplicativos solicitados:");
            lines.AddRange(result.RequestedApplications.Count == 0 ? ["Nenhum."] : result.RequestedApplications);
            lines.Add(""); lines.Add("Configurações solicitadas:");
            lines.AddRange(result.RequestedSettings.Count == 0 ? ["Nenhuma."] : result.RequestedSettings);
            lines.Add(""); lines.Add("Componentes protegidos:");
            lines.AddRange(result.ProtectedComponents.Select(ComponentePt));
            lines.Add(""); lines.Add("Pendências e bloqueios:");
            lines.AddRange(result.Issues.Count == 0 ? ["Nenhum bloqueio encontrado."] : result.Issues.Select(issue => $"• {MensagemPt(issue.Message)}"));
            lines.Add(""); lines.Add("Nenhuma alteração foi executada nesta simulação.");
            Report = string.Join(Environment.NewLine, lines);
            Status = result.CanProceed ? "A simulação passou. Nenhuma alteração foi aplicada." : $"A simulação encontrou {result.Issues.Count} bloqueio(s). Nenhuma alteração foi aplicada.";
            await LogAsync("dry-run", watch, result.CanProceed ? "success" : "blocked", result.CanProceed ? null : "dryrun.blocked");
        }
        catch (Exception ex) { Status = "Falha na simulação: " + MensagemPt(ex.Message); await LogAsync("dry-run", watch, "failed", ex.GetType().Name); }
    }

    private async Task ValidateUnattendAsync()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            if (!File.Exists(AnswerFilePath)) throw new FileNotFoundException("O XML de instalação autônoma não foi encontrado.");
            var result = _unattend.Validate(await File.ReadAllTextAsync(AnswerFilePath));
            Report = string.Join(Environment.NewLine, result.Errors.Count == 0 ? ["O XML passou pela validação estrutural e pela lista segura de configurações.", result.Scope] : result.Errors);
            Status = result.IsValid ? "XML de instalação autônoma válido dentro do escopo verificado." : "O XML contém configurações inválidas ou fora da lista permitida.";
            await LogAsync("unattend-validate", watch, result.IsValid ? "success" : "failed", result.IsValid ? null : "unattend.invalid");
        }
        catch (Exception ex) { Status = "Falha na validação do XML: " + MensagemPt(ex.Message); await LogAsync("unattend-validate", watch, "failed", ex.GetType().Name); }
    }

    private async Task GenerateUnattendAsync()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var options = new UnattendOptions(UiLanguage.Trim(), UserLocale.Trim(), InputLocale.Trim(), TimeZone.Trim(), string.IsNullOrWhiteSpace(ComputerName) ? null : ComputerName.Trim(), Architecture.Trim());
            var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YnixOS Builder", "respostas");
            var generated = await _unattendFiles.GenerateAsync(options, directory);
            AnswerFilePath = generated.FilePath;
            Report = $"XML gerado e validado em: {generated.FilePath}\nTamanho: {generated.SizeBytes:N0} bytes\nSHA-256: {generated.Sha256}\nIdioma: {options.UiLanguage}\nRegião: {options.UserLocale}\nTeclado: {options.InputLocale}\nFuso horário: {options.TimeZone}\nNome do computador: {options.ComputerName ?? "mantido pelo instalador"}\nArquitetura: {options.Architecture}\n\nNenhuma credencial foi incluída. Revise o XML antes de aplicá-lo à cópia da mídia.";
            Status = "XML seguro gerado e selecionado para validação ou aplicação.";
            await LogAsync("unattend-generate", watch, "success", null);
        }
        catch (Exception ex) { Status = "Falha ao gerar o XML: " + MensagemPt(ex.Message); await LogAsync("unattend-generate", watch, "failed", ex.GetType().Name); }
    }

    private async Task ApplyUnattendAsync()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            if (string.IsNullOrWhiteSpace(MediaDirectory)) throw new DirectoryNotFoundException("Selecione a pasta de mídia preparada.");
            var result = await _unattendMedia.ApplyAsync(MediaDirectory, AnswerFilePath);
            Report = $"Arquivo de resposta copiado para a raiz da mídia preparada.\nCaminho: {result.FilePath}\nTamanho: {result.SizeBytes:N0} bytes\nSHA-256: {result.Sha256}\n\nA origem não foi alterada e nenhum arquivo foi sobrescrito.";
            Status = "Personalização segura aplicada à cópia da mídia: idioma/região, teclado, fuso horário, nome do computador e opções OOBE.";
            await LogAsync("unattend-apply", watch, "success", null);
        }
        catch (Exception ex) { Status = "Falha ao aplicar a instalação autônoma: " + MensagemPt(ex.Message); await LogAsync("unattend-apply", watch, "failed", ex.GetType().Name); }
    }

    private async Task PrepareMediaAsync()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            if (string.IsNullOrWhiteSpace(IsoPath)) throw new FileNotFoundException("Selecione uma ISO original primeiro.");
            Status = "Montando a ISO original somente para leitura e copiando os arquivos para uma área isolada…";
            var prepared = await _isoWorkspace.CreateFromIsoAsync(IsoPath);
            MediaDirectory = prepared.MediaRoot;
            Report = $"Cópia de trabalho criada em: {prepared.MediaRoot}\nISO original: {prepared.Manifest.SourceIso}\nSHA-256 da origem: {prepared.Manifest.SourceSha256}\n\nA ISO original não foi modificada. A pasta copiada pode receber personalizações e uma ISO de saída futura.";
            Status = "Cópia isolada da mídia preparada. A ISO original foi desmontada.";
            await LogAsync("media-prepare", watch, "success", null);
        }
        catch (Exception ex) { Status = "Falha ao preparar a cópia da mídia: " + MensagemPt(ex.Message); await LogAsync("media-prepare", watch, "failed", ex.GetType().Name); }
    }

    private async Task PrepareUsbMediaAsync()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            if (string.IsNullOrWhiteSpace(UsbSourceDirectory)) throw new DirectoryNotFoundException("Selecione uma pasta de instalação do pendrive, como x64.");
            Status = "Copiando os arquivos do pendrive para uma pasta local isolada. A origem será somente lida…";
            var prepared = await _isoWorkspace.CreateFromDirectoryAsync(UsbSourceDirectory);
            MediaDirectory = prepared.MediaRoot;
            Report = $"Cópia de instalação preparada: {prepared.MediaRoot}\nOrigem somente leitura: {prepared.Manifest.SourceIso}\nSHA-256 de install.wim/install.esd: {prepared.Manifest.SourceSha256}\n\nA mídia original do pendrive não foi alterada.";
            Status = "Cópia do pendrive preparada e validada para personalização ou geração de ISO.";
            await LogAsync("usb-media-prepare", watch, "success", null);
        }
        catch (Exception ex) { Status = "Falha ao copiar a mídia do pendrive: " + MensagemPt(ex.Message); await LogAsync("usb-media-prepare", watch, "failed", ex.GetType().Name); }
    }

    private async Task BuildIsoAsync()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            if (string.IsNullOrWhiteSpace(MediaDirectory)) throw new DirectoryNotFoundException("Prepare uma cópia isolada da mídia primeiro.");
            if (string.IsNullOrWhiteSpace(OutputPath)) throw new FileNotFoundException("Escolha um novo destino para a ISO.");
            Status = "Gerando a ISO temporária com os arquivos de boot detectados e validando antes de publicar…";
            var result = await _isoBuild.BuildAsync(MediaDirectory, OutputPath);
            Report = $"ISO validada e criada em: {result.OutputPath}\nTamanho: {result.SizeBytes:N0} bytes\nSHA-256: {result.Sha256}\nEdições: {string.Join(", ", result.Editions)}\nBoot BIOS: {(result.HasBiosBoot ? "validado estruturalmente" : "ausente")}\nBoot UEFI: {(result.HasUefiBoot ? "validado estruturalmente" : "ausente")}\n\nA validação estrutural não substitui teste de inicialização em VM.";
            Status = "A ISO passou pela inspeção final de estrutura e edições; ainda não foi testada em máquina virtual.";
            await LogAsync("iso-build", watch, "success", null);
        }
        catch (Exception ex) { Status = "Falha ao gerar ou validar a ISO: " + MensagemPt(ex.Message); await LogAsync("iso-build", watch, "failed", ex.GetType().Name); }
    }

    private static string ComponentePt(string component) => component switch
    {
        "Windows Defender" => "Microsoft Defender",
        "Windows Firewall" => "Firewall do Windows",
        "Secure Boot" => "Inicialização segura (Secure Boot)",
        "Windows Installer" => "Instalador do Windows",
        "Network Components" => "Componentes de rede",
        "Boot Components" => "Componentes de inicialização",
        "Essential Drivers" => "Drivers essenciais",
        "Servicing Stack" => "Pilha de manutenção do Windows",
        "Update Infrastructure" => "Infraestrutura de atualização",
        "Windows Shell" => "Interface do Windows",
        "Modern App Dependencies" => "Dependências de aplicativos modernos",
        _ => component
    };

    private static string RiskPt(string risk) => risk.ToUpperInvariant() switch { "SAFE" => "SEGURO", "ADVANCED" => "AVANÇADO", "EXPERIMENTAL" => "EXPERIMENTAL", _ => risk };
    private static string MensagemPt(string message) => message switch
    {
        "Profile file was not found." => "O arquivo do perfil não foi encontrado.",
        "Select an existing source ISO." => "Selecione uma ISO de origem existente.",
        "Choose a new output ISO path." => "Escolha um novo caminho para a ISO de saída.",
        "Output must not overwrite the source ISO." => "A saída não pode sobrescrever a ISO de origem.",
        "Output file already exists; choose a new destination." => "O arquivo de saída já existe; escolha outro destino.",
        "Output directory does not exist." => "A pasta de saída não existe.",
        _ when message.Contains("Required tool oscdimg is unavailable", StringComparison.Ordinal) => "A ferramenta oscdimg do Windows ADK não está disponível. A geração da ISO está bloqueada.",
        _ when message.Contains("Required tool DISM is unavailable", StringComparison.Ordinal) => "O DISM do Windows não está disponível.",
        _ when message.Contains("código 740", StringComparison.OrdinalIgnoreCase) || message.Contains("error: 740", StringComparison.OrdinalIgnoreCase) || message.Contains("error 740", StringComparison.OrdinalIgnoreCase) => "O DISM precisa de permissões de administrador para esta operação. Feche o aplicativo e abra-o como administrador; a imagem de origem não foi alterada.",
        _ => message
    };

    private Task LogAsync(string operation, System.Diagnostics.Stopwatch watch, string result, string? errorCode)
    {
        watch.Stop();
        var timestamp = DateTime.Now.ToString("HH:mm:ss");
        RecentLogs.Insert(0, $"{timestamp}  {operation}  ·  { (result == "success" ? "concluído" : result == "failed" ? "falhou" : "bloqueado")}{(errorCode is null ? "" : $"  ({errorCode})")}");
        while (RecentLogs.Count > 4) RecentLogs.RemoveAt(RecentLogs.Count - 1);
        return _logger.WriteAsync(new(DateTimeOffset.UtcNow, Guid.NewGuid().ToString("N"), "desktop", operation, result == "success" ? 0 : 1, watch.ElapsedMilliseconds, result, errorCode, []));
    }
}
