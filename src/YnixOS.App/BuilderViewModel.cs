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
    private string _isoPath = ""; private string _outputPath = ""; private string _status = "Pronto. Selecione uma ISO para analisar."; private string _report = "Nenhuma imagem foi analisada ainda."; private CustomizationProfile? _selectedProfile;
    private readonly string _profileDirectory = Path.Combine(AppContext.BaseDirectory, "profiles");
    private readonly StructuredFileLogger _logger = new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YnixOS Builder", "logs"));
    public BuilderViewModel() { InspectIsoCommand = new AsyncCommand(InspectIsoAsync); ValidateProfileCommand = new AsyncCommand(ValidateProfileAsync); DryRunCommand = new AsyncCommand(RunDryRunAsync); }
    public System.Collections.ObjectModel.ObservableCollection<CustomizationProfile> Profiles { get; } = [];
    public string IsoPath { get => _isoPath; set => Set(ref _isoPath, value); }
    public string OutputPath { get => _outputPath; set => Set(ref _outputPath, value); }
    public string Status { get => _status; set => Set(ref _status, value); }
    public string Report { get => _report; set => Set(ref _report, value); }
    public CustomizationProfile? SelectedProfile { get => _selectedProfile; set { if (Set(ref _selectedProfile, value)) Raise(nameof(ProfileSummary)); } }
    public string ProfileSummary => SelectedProfile is null ? "Nenhum perfil carregado." : $"{SelectedProfile.Description}\nRisco: {RiskPt(SelectedProfile.RiskLevel)} · Versão {SelectedProfile.Version}";
    public string ToolSummary => string.Join("    ·    ", ToolDetector.Detect().Select(t => $"{t.Name}: {(t.Available ? "disponível" : "não encontrado")}"));
    public ICommand InspectIsoCommand { get; }
    public ICommand ValidateProfileCommand { get; }
    public ICommand DryRunCommand { get; }

    public async Task LoadProfilesAsync()
    {
        Profiles.Clear();
        if (!Directory.Exists(_profileDirectory)) { Status = "A pasta de perfis não foi encontrada junto ao aplicativo."; return; }
        foreach (var file in Directory.EnumerateFiles(_profileDirectory, "*.json").OrderBy(x => x))
        {
            var loaded = await new ProfileService().LoadAsync(file);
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
            var result = await new IsoInspectionService().InspectAsync(IsoPath);
            Report = $"SHA-256  {result.Sha256}\nTamanho  {result.SizeBytes:N0} bytes\nImagem de instalação  {Path.GetFileName(result.InstallImagePath)}\nEdições  {string.Join(", ", result.Image.Editions.Select(e => $"{e.Index}: {e.Name}"))}\nInicialização BIOS  {(result.HasBiosBoot ? "arquivo encontrado" : "arquivo não encontrado")}\nInicialização UEFI  {(result.HasUefiBoot ? "arquivo encontrado" : "arquivo não encontrado")}\nArquitetura  {string.Join(", ", result.Image.Editions.Select(e => e.Architecture).Where(a => a is not null).Distinct())}\nVersão do Windows  {string.Join(", ", result.Image.Editions.Select(e => e.Version).Where(v => v is not null).Distinct())}";
            Status = "Análise da ISO concluída. Isso não comprova que a mídia inicializa.";
            await LogAsync("iso-inspect", watch, "success", null);
        }
        catch (Exception ex) { Status = "Falha ao analisar a ISO: " + MensagemPt(ex.Message); await LogAsync("iso-inspect", watch, "failed", ex.GetType().Name); }
    }

    private async Task ValidateProfileAsync()
    {
        if (SelectedProfile is null) { Status = "Selecione um perfil primeiro."; return; }
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var issues = ProfileValidator.Validate(SelectedProfile);
        Status = issues.Count == 0 ? $"O perfil '{SelectedProfile.Name}' é válido." : string.Join(Environment.NewLine, issues.Select(i => $"{i.Code}: {MensagemPt(i.Message)}"));
        await LogAsync("profile-validate", watch, issues.Count == 0 ? "success" : "failed", issues.Count == 0 ? null : "profile.invalid");
    }

    private async Task RunDryRunAsync()
    {
        if (SelectedProfile is null) { Status = "Selecione um perfil primeiro."; return; }
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var result = await new DryRunService().PlanAsync(SelectedProfile, IsoPath, OutputPath);
            var lines = new List<string> { $"Perfil: {SelectedProfile.Name}", $"Resultado: {(result.CanProceed ? "apto para prosseguir" : "bloqueado")}", "", "Etapas planejadas:" };
            lines.AddRange(result.Operations.Select((op, i) => $"{i + 1}. {op.Description} — {RiskPt(op.Risk)}"));
            lines.Add(""); lines.Add("Pendências e bloqueios:");
            lines.AddRange(result.Issues.Count == 0 ? ["Nenhum bloqueio encontrado."] : result.Issues.Select(issue => $"• {MensagemPt(issue.Message)}"));
            lines.Add(""); lines.Add("Nenhuma alteração foi executada nesta simulação.");
            Report = string.Join(Environment.NewLine, lines);
            Status = result.CanProceed ? "A simulação passou. Nenhuma alteração foi aplicada." : $"A simulação encontrou {result.Issues.Count} bloqueio(s). Nenhuma alteração foi aplicada.";
            await LogAsync("dry-run", watch, result.CanProceed ? "success" : "blocked", result.CanProceed ? null : "dryrun.blocked");
        }
        catch (Exception ex) { Status = "Falha na simulação: " + MensagemPt(ex.Message); await LogAsync("dry-run", watch, "failed", ex.GetType().Name); }
    }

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
        _ => message
    };

    private Task LogAsync(string operation, System.Diagnostics.Stopwatch watch, string result, string? errorCode)
    {
        watch.Stop(); return _logger.WriteAsync(new(DateTimeOffset.UtcNow, Guid.NewGuid().ToString("N"), "desktop", operation, result == "success" ? 0 : 1, watch.ElapsedMilliseconds, result, errorCode, []));
    }
}
