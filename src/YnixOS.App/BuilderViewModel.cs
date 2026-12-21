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

public sealed class SelectableAppPackage(ProvisionedAppPackage package) : ObservableObject
{
    private bool _isSelected;
    public string Name => package.Name;
    public string PackageName => package.PackageName;
    public string State => package.State;
    public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value); }
}

public sealed record ComponentEditionOption(int Index, string Name, string? Architecture)
{
    public string Label => $"{Index} · {Name}{(string.IsNullOrWhiteSpace(Architecture) ? "" : $" ({Architecture})")}";
}

public sealed class BuilderViewModel : ObservableObject
{
    public event EventHandler? MediaPrepared;
    public System.Collections.ObjectModel.ObservableCollection<string> RecentLogs { get; } = [];
    public System.Collections.ObjectModel.ObservableCollection<SelectableAppPackage> ProvisionedPackages { get; } = [];
    public System.Collections.ObjectModel.ObservableCollection<ComponentEditionOption> ComponentEditions { get; } = [];
    private string _isoPath = ""; private string _usbSourceDirectory = ""; private string _outputPath = ""; private string _answerFilePath = ""; private string _mediaDirectory = ""; private string _uiLanguage = "pt-BR"; private string _userLocale = "pt-BR"; private string _inputLocale = "0416:00000416"; private string _timeZone = "E. South America Standard Time"; private string _computerName = ""; private string _architecture = "x64"; private string _status = "Pronto. Escolha uma ISO ou um pendrive."; private string _report = "Nenhuma imagem foi analisada ainda."; private CustomizationProfile? _selectedProfile;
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
    private readonly ImageMountService _imageMount;
    private readonly ProvisionedAppService _provisionedApps;
    private readonly IDismImageInspector _dismImageInspector;
    private MountedImageSession? _mountedImage;
    private string _componentImagePath = ""; private string _componentImageIndex = "1"; private string _componentPackagePath = ""; private string _componentDependencies = ""; private string _componentLicensePath = ""; private string _componentSessionStatus = "Escolha uma ISO ou um pendrive na guia Mídia."; private ComponentEditionOption? _selectedComponentEdition; private bool _showAddPackageOptions;
    public BuilderViewModel(StructuredFileLogger logger, ProfileService profiles, IsoInspectionService isoInspection, DryRunService dryRun, UnattendService unattend, UnattendFileService unattendFiles, UnattendMediaService unattendMedia, ProfileCustomizationService profileCustomization, IsoWorkspaceService isoWorkspace, IsoBuildService isoBuild, ImageMountService imageMount, ProvisionedAppService provisionedApps, IDismImageInspector dismImageInspector)
    {
        _logger = logger; _profiles = profiles; _isoInspection = isoInspection; _dryRun = dryRun; _unattend = unattend; _unattendFiles = unattendFiles; _unattendMedia = unattendMedia; _profileCustomization = profileCustomization; _isoWorkspace = isoWorkspace; _isoBuild = isoBuild; _imageMount = imageMount; _provisionedApps = provisionedApps; _dismImageInspector = dismImageInspector;
        RecentLogs.Add($"{DateTime.Now:HH:mm:ss}  Aplicativo iniciado  ·  pronto");
        InspectIsoCommand = new AsyncCommand(InspectIsoAsync); ValidateProfileCommand = new AsyncCommand(ValidateProfileAsync); ApplyProfileCommand = new AsyncCommand(ApplyProfileAsync); DryRunCommand = new AsyncCommand(RunDryRunAsync); GenerateUnattendCommand = new AsyncCommand(GenerateUnattendAsync); ValidateUnattendCommand = new AsyncCommand(ValidateUnattendAsync); ApplyUnattendCommand = new AsyncCommand(ApplyUnattendAsync); PrepareMediaCommand = new AsyncCommand(PrepareMediaAsync); PrepareUsbMediaCommand = new AsyncCommand(PrepareUsbMediaAsync); BuildIsoCommand = new AsyncCommand(BuildIsoAsync);
        MountComponentsCommand = new AsyncCommand(MountComponentsAsync); RefreshComponentsCommand = new AsyncCommand(RefreshComponentsAsync); RemoveComponentsCommand = new AsyncCommand(RemoveComponentsAsync); AddComponentCommand = new AsyncCommand(AddComponentAsync); ConfirmComponentsCommand = new AsyncCommand(() => FinishComponentsAsync(true)); DiscardComponentsCommand = new AsyncCommand(() => FinishComponentsAsync(false));
    }
    public System.Collections.ObjectModel.ObservableCollection<CustomizationProfile> Profiles { get; } = [];
    public string IsoPath { get => _isoPath; set => Set(ref _isoPath, value); }
    public string UsbSourceDirectory { get => _usbSourceDirectory; set => Set(ref _usbSourceDirectory, value); }
    public string OutputPath { get => _outputPath; set => Set(ref _outputPath, value); }
    public string AnswerFilePath { get => _answerFilePath; set => Set(ref _answerFilePath, value); }
    public string MediaDirectory { get => _mediaDirectory; set { if (Set(ref _mediaDirectory, value)) Raise(nameof(HasPreparedMedia)); } }
    public string UiLanguage { get => _uiLanguage; set => Set(ref _uiLanguage, value); }
    public string UserLocale { get => _userLocale; set => Set(ref _userLocale, value); }
    public string InputLocale { get => _inputLocale; set => Set(ref _inputLocale, value); }
    public string TimeZone { get => _timeZone; set => Set(ref _timeZone, value); }
    public string ComputerName { get => _computerName; set => Set(ref _computerName, value); }
    public string Architecture { get => _architecture; set => Set(ref _architecture, value); }
    public string Status { get => _status; set => Set(ref _status, value); }
    public string Report { get => _report; set => Set(ref _report, value); }
    public string ComponentImagePath { get => _componentImagePath; set => Set(ref _componentImagePath, value); }
    public string ComponentImageIndex { get => _componentImageIndex; set => Set(ref _componentImageIndex, value); }
    public string ComponentPackagePath { get => _componentPackagePath; set => Set(ref _componentPackagePath, value); }
    public string ComponentDependencies { get => _componentDependencies; set => Set(ref _componentDependencies, value); }
    public string ComponentLicensePath { get => _componentLicensePath; set => Set(ref _componentLicensePath, value); }
    public string ComponentSessionStatus { get => _componentSessionStatus; private set => Set(ref _componentSessionStatus, value); }
    public ComponentEditionOption? SelectedComponentEdition { get => _selectedComponentEdition; set { if (Set(ref _selectedComponentEdition, value) && value is not null) ComponentImageIndex = value.Index.ToString(); } }
    public bool HasComponentEditions => ComponentEditions.Count > 0;
    public bool HasPreparedMedia => !string.IsNullOrWhiteSpace(MediaDirectory) && Directory.Exists(MediaDirectory);
    public bool ShowAddPackageOptions { get => _showAddPackageOptions; set => Set(ref _showAddPackageOptions, value); }
    public bool HasMountedComponentsImage => _mountedImage is { State: MountedImageState.Montada };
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
    public ICommand MountComponentsCommand { get; }
    public ICommand RefreshComponentsCommand { get; }
    public ICommand RemoveComponentsCommand { get; }
    public ICommand AddComponentCommand { get; }
    public ICommand ConfirmComponentsCommand { get; }
    public ICommand DiscardComponentsCommand { get; }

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

    private async Task MountComponentsAsync()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            if (_mountedImage is { State: MountedImageState.Montada }) throw new InvalidOperationException("Finalize ou descarte a sessão de manutenção atual primeiro.");
            if (!int.TryParse(ComponentImageIndex, out var index) || index < 1) throw new ArgumentException("Informe um índice de imagem válido, maior que zero.");
            ValidateImageIsInManagedMedia(ComponentImagePath);
            ComponentSessionStatus = "Montando uma cópia isolada. O Windows pode solicitar elevação…";
            var work = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YnixOS Builder", "work");
            Directory.CreateDirectory(work);
            _mountedImage = await _imageMount.PrepareAndMountAsync(ComponentImagePath, index, work);
            ComponentSessionStatus = $"Imagem montada para edição: índice {index}. A mídia selecionada permanece preservada.";
            await RefreshComponentsCoreAsync();
            Raise(nameof(HasMountedComponentsImage));
            Status = "Lista de aplicativos provisionados carregada da cópia de trabalho.";
            await LogAsync("componentes-montar", watch, "success", null);
        }
        catch (Exception ex) { ComponentSessionStatus = MensagemPt(ex.Message); Status = "Falha ao montar a imagem: " + MensagemPt(ex.Message); await LogAsync("componentes-montar", watch, "failed", ex.GetType().Name); }
    }

    private async Task RefreshComponentsAsync()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try { await RefreshComponentsCoreAsync(); Status = $"{ProvisionedPackages.Count} pacote(s) AppX provisionado(s) encontrados."; await LogAsync("componentes-listar", watch, "success", null); }
        catch (Exception ex) { Status = "Falha ao listar aplicativos: " + MensagemPt(ex.Message); await LogAsync("componentes-listar", watch, "failed", ex.GetType().Name); }
    }

    private async Task RefreshComponentsCoreAsync()
    {
        if (_mountedImage is not { State: MountedImageState.Montada }) throw new InvalidOperationException("Monte uma cópia de imagem primeiro.");
        var packages = await _provisionedApps.ListAsync(_mountedImage.MountDirectory);
        ProvisionedPackages.Clear();
        foreach (var package in packages) ProvisionedPackages.Add(new(package));
    }

    private async Task RemoveComponentsAsync()
    {
        var selected = ProvisionedPackages.Where(x => x.IsSelected).ToArray();
        if (selected.Length == 0) { Status = "Marque ao menos um aplicativo para remover da cópia."; return; }
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            if (_mountedImage is not { State: MountedImageState.Montada }) throw new InvalidOperationException("Monte uma cópia de imagem primeiro.");
            foreach (var package in selected) await _provisionedApps.RemoveAsync(_mountedImage.MountDirectory, package.PackageName);
            await RefreshComponentsCoreAsync();
            Status = $"{selected.Length} pacote(s) removido(s) da cópia montada. Confirme a sessão para gravar no WIM de trabalho.";
            await LogAsync("componentes-remover", watch, "success", null);
        }
        catch (Exception ex) { Status = "Falha ao remover aplicativos: " + MensagemPt(ex.Message); await LogAsync("componentes-remover", watch, "failed", ex.GetType().Name); }
    }

    private async Task AddComponentAsync()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            if (_mountedImage is not { State: MountedImageState.Montada }) throw new InvalidOperationException("Monte uma cópia de imagem primeiro.");
            var dependencies = ComponentDependencies.Split([';', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            await _provisionedApps.AddAsync(_mountedImage.MountDirectory, ComponentPackagePath, dependencies, string.IsNullOrWhiteSpace(ComponentLicensePath) ? null : ComponentLicensePath);
            await RefreshComponentsCoreAsync();
            Status = "Pacote provisionado na cópia montada. Confirme a sessão para gravar no WIM de trabalho.";
            await LogAsync("componentes-adicionar", watch, "success", null);
        }
        catch (Exception ex) { Status = "Falha ao adicionar o pacote: " + MensagemPt(ex.Message); await LogAsync("componentes-adicionar", watch, "failed", ex.GetType().Name); }
    }

    private async Task FinishComponentsAsync(bool commit)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            if (_mountedImage is not { State: MountedImageState.Montada } session) throw new InvalidOperationException("Não há sessão de manutenção montada.");
            if (commit)
            {
                await session.ConfirmarAsync();
                var appliedPath = await PublishEditedImageAsync(session.WorkingImagePath, ComponentImagePath);
                ComponentSessionStatus = $"Alterações confirmadas na cópia preparada: {appliedPath}";
                Status = "Imagem de instalação atualizada na cópia preparada. A origem original não foi alterada.";
                Report = $"Manutenção de imagem concluída.\nÍndice: {session.Index}\nImagem atualizada: {appliedPath}\n\nPróxima etapa: gere a nova ISO a partir da cópia preparada.";
            }
            else
            {
                await session.DescartarAsync();
                ComponentSessionStatus = "Alterações descartadas. A imagem de origem e a cópia preparada não foram atualizadas.";
                Status = "Sessão descartada sem publicar as alterações.";
            }
            Raise(nameof(HasMountedComponentsImage));
            await LogAsync(commit ? "componentes-confirmar" : "componentes-descartar", watch, "success", null);
        }
        catch (Exception ex)
        {
            if (_mountedImage is { State: MountedImageState.Confirmada } finalized && File.Exists(finalized.WorkingImagePath))
            {
                ComponentSessionStatus = "O DISM confirmou as alterações, mas a publicação na cópia falhou. O WIM de trabalho foi preservado.";
                Report = $"A imagem foi confirmada pelo DISM, mas não foi copiada para a mídia preparada.\nWIM de trabalho preservado em: {finalized.WorkingImagePath}\nErro: {MensagemPt(ex.Message)}";
            }
            else ComponentSessionStatus = "Sessão mantida para recuperação: " + MensagemPt(ex.Message);
            Status = "Falha ao finalizar manutenção: " + MensagemPt(ex.Message);
            await LogAsync(commit ? "componentes-confirmar" : "componentes-descartar", watch, "failed", ex.GetType().Name);
        }
    }

    private void ValidateImageIsInManagedMedia(string path)
    {
        if (string.IsNullOrWhiteSpace(MediaDirectory) || !Directory.Exists(MediaDirectory)) throw new DirectoryNotFoundException("Prepare uma cópia da mídia na aba Instalação antes de selecionar o WIM/ESD.");
        var mediaRoot = Path.GetFullPath(MediaDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(path);
        if (!full.StartsWith(mediaRoot, StringComparison.OrdinalIgnoreCase)) throw new UnauthorizedAccessException("Selecione install.wim/install.esd dentro da cópia preparada da mídia; a pasta de origem não será alterada.");
        if (!new[] { ".wim", ".esd" }.Contains(Path.GetExtension(full), StringComparer.OrdinalIgnoreCase)) throw new InvalidDataException("Selecione um arquivo install.wim ou install.esd.");
    }

    private static async Task<string> PublishEditedImageAsync(string workingWim, string originalPath)
    {
        var original = Path.GetFullPath(originalPath);
        var directory = Path.GetDirectoryName(original)!;
        var staged = Path.Combine(directory, $".install.{Guid.NewGuid():N}.temporario.wim");
        try
        {
            await using (var input = new FileStream(workingWim, FileMode.Open, FileAccess.Read, FileShare.Read, 4 * 1024 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
            await using (var output = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4 * 1024 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
            { await input.CopyToAsync(output); await output.FlushAsync(); }
            if (Path.GetExtension(original).Equals(".wim", StringComparison.OrdinalIgnoreCase))
            {
                File.Move(staged, original, true);
                return original;
            }
            var wimDestination = Path.Combine(directory, "install.wim");
            if (File.Exists(wimDestination)) throw new IOException("A cópia já contém install.wim. Escolha o WIM como imagem de manutenção para evitar substituir uma instalação existente.");
            var backupRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YnixOS Builder", "origens-preservadas", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(backupRoot);
            var backup = Path.Combine(backupRoot, Path.GetFileName(original));
            File.Move(staged, wimDestination);
            try { File.Copy(original, backup, false); File.Delete(original); }
            catch { if (File.Exists(wimDestination)) File.Delete(wimDestination); throw; }
            return wimDestination;
        }
        finally { if (File.Exists(staged)) File.Delete(staged); }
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
            await ConfigurePreparedMediaAsync();
            MediaPrepared?.Invoke(this, EventArgs.Empty);
            Report = $"Cópia de trabalho criada em: {prepared.MediaRoot}\nISO original: {prepared.Manifest.SourceIso}\nSHA-256 da origem: {prepared.Manifest.SourceSha256}\n\nA ISO original não foi modificada. A pasta copiada pode receber personalizações e uma ISO de saída futura.";
            Status = "ISO copiada. Imagem e destino detectados automaticamente; escolha a aba Componentes para continuar.";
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
            await ConfigurePreparedMediaAsync();
            MediaPrepared?.Invoke(this, EventArgs.Empty);
            Report = $"Cópia de instalação preparada: {prepared.MediaRoot}\nOrigem somente leitura: {prepared.Manifest.SourceIso}\nSHA-256 de install.wim/install.esd: {prepared.Manifest.SourceSha256}\n\nA mídia original do pendrive não foi alterada.";
            Status = "Pendrive copiado. Imagem e destino detectados automaticamente; escolha a aba Componentes para continuar.";
            await LogAsync("usb-media-prepare", watch, "success", null);
        }
        catch (Exception ex) { Status = "Falha ao copiar a mídia do pendrive: " + MensagemPt(ex.Message); await LogAsync("usb-media-prepare", watch, "failed", ex.GetType().Name); }
    }

    private async Task ConfigurePreparedMediaAsync()
    {
        var source = FindInstallImage(MediaDirectory);
        if (source is null) throw new InvalidDataException("A mídia copiada não contém sources\\install.wim nem sources\\install.esd.");
        ComponentImagePath = source;
        ComponentEditions.Clear();
        Raise(nameof(HasComponentEditions));
        ComponentImageIndex = "1";
        ComponentSessionStatus = "Imagem de instalação detectada. Lendo as edições…";
        OutputPath = Path.Combine(Path.GetDirectoryName(MediaDirectory)!, Path.GetFileName(MediaDirectory) + "-YnixOS.iso");
        try
        {
            var image = await _dismImageInspector.InspectAsync(source);
            foreach (var edition in image.Editions) ComponentEditions.Add(new(edition.Index, edition.Name, edition.Architecture));
            Raise(nameof(HasComponentEditions));
            SelectedComponentEdition = ComponentEditions.FirstOrDefault();
            ComponentSessionStatus = $"{Path.GetFileName(source)} · {ComponentEditions.Count} edição(ões) encontrada(s).";
        }
        catch (Exception ex)
        {
            ComponentSessionStatus = "Imagem detectada; não foi possível listar edições: " + MensagemPt(ex.Message);
            Raise(nameof(HasComponentEditions));
        }
    }

    private static string? FindInstallImage(string mediaRoot)
    {
        if (string.IsNullOrWhiteSpace(mediaRoot) || !Directory.Exists(mediaRoot)) return null;
        foreach (var folder in new[] { "sources", "x64\\sources", "x86\\sources", "arm64\\sources" })
            foreach (var file in new[] { "install.wim", "install.esd" })
            {
                var path = Path.Combine(mediaRoot, folder, file);
                if (File.Exists(path)) return path;
            }
        return null;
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
