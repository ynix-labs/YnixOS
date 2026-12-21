using Microsoft.Win32;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Runtime.InteropServices;

namespace YnixOS.App;
public partial class MainWindow : Window
{
    private readonly BuilderViewModel _viewModel;
    public MainWindow(BuilderViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = _viewModel;
        _viewModel.MediaPrepared += (_, _) => MainTabs.SelectedIndex = 2;
        SourceInitialized += (_, _) =>
        {
            if (PresentationSource.FromVisual(this) is HwndSource source) source.AddHook(MaximizeToWorkArea);
        };
        Loaded += async (_, _) => { AjustarJanelaÀÁreaDeTrabalho(); AtualizarColunas(); await _viewModel.LoadProfilesAsync(); };
    }
    private void AjustarJanelaÀÁreaDeTrabalho()
    {
        var area = SystemParameters.WorkArea;
        var limiteLarguraInicial = Math.Max(320, area.Width - 24);
        var limiteAlturaInicial = Math.Max(360, area.Height - 20);
        MinWidth = Math.Min(760, area.Width);
        MinHeight = Math.Min(520, area.Height);
        Width = Math.Min(Width, limiteLarguraInicial);
        Height = Math.Min(Height, limiteAlturaInicial);
        Left = area.Left + Math.Max(0, (area.Width - Width) / 2);
        Top = area.Top + Math.Max(0, (area.Height - Height) / 2);
    }

    // Janelas WPF sem moldura podem maximizar sobre a barra de tarefas. Informa ao Windows
    // o retângulo de trabalho do monitor para que o estado maximizado respeite a área útil.
    private static IntPtr MaximizeToWorkArea(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WmGetMinMaxInfo = 0x0024;
        if (message != WmGetMinMaxInfo) return IntPtr.Zero;
        var monitor = MonitorFromWindow(hwnd, 2);
        if (monitor == IntPtr.Zero) return IntPtr.Zero;
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info)) return IntPtr.Zero;
        var limits = Marshal.PtrToStructure<MinMaxInfo>(lParam);
        limits.MaxPosition.X = info.Work.Left - info.Monitor.Left;
        limits.MaxPosition.Y = info.Work.Top - info.Monitor.Top;
        limits.MaxSize.X = info.Work.Right - info.Work.Left;
        limits.MaxSize.Y = info.Work.Bottom - info.Work.Top;
        Marshal.StructureToPtr(limits, lParam, true);
        handled = true;
        return IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X; public int Y; }
    [StructLayout(LayoutKind.Sequential)] private struct MinMaxInfo { public Point Reserved; public Point MaxSize; public Point MaxPosition; public Point MinTrackSize; public Point MaxTrackSize; }
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left; public int Top; public int Right; public int Bottom; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)] private struct MonitorInfo { public int Size; public Rect Monitor; public Rect Work; public uint Flags; }
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Auto)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
    private void ChooseIso_Click(object sender, RoutedEventArgs e) { var dialog = new OpenFileDialog { Title = "Escolha a ISO do Windows", Filter = "Imagem ISO (*.iso)|*.iso", CheckFileExists = true, Multiselect = false }; if (dialog.ShowDialog(this) == true) { _viewModel.IsoPath = dialog.FileName; _viewModel.PrepareMediaCommand.Execute(null); } }
    private void ChooseOutput_Click(object sender, RoutedEventArgs e) { var dialog = new SaveFileDialog { Title = "Escolha um novo destino para a ISO", Filter = "Imagem ISO (*.iso)|*.iso", AddExtension = true, DefaultExt = ".iso", OverwritePrompt = false, CheckPathExists = true }; if (dialog.ShowDialog(this) == true) _viewModel.OutputPath = dialog.FileName; }
    private void ChooseAnswerFile_Click(object sender, RoutedEventArgs e) { var dialog = new OpenFileDialog { Title = "Selecione um XML de instalação autônoma", Filter = "Arquivos XML (*.xml)|*.xml|Todos os arquivos (*.*)|*.*", CheckFileExists = true, Multiselect = false }; if (dialog.ShowDialog(this) == true) _viewModel.AnswerFilePath = dialog.FileName; }
    private void ChooseMediaDirectory_Click(object sender, RoutedEventArgs e) { var dialog = new OpenFolderDialog { Title = "Selecione a raiz da cópia preparada da mídia", Multiselect = false }; if (dialog.ShowDialog(this) == true) _viewModel.MediaDirectory = dialog.FolderName; }
    private void ChooseUsbSourceDirectory_Click(object sender, RoutedEventArgs e) { var dialog = new OpenFolderDialog { Title = "Escolha a raiz do pendrive ou da mídia Windows", Multiselect = false }; if (dialog.ShowDialog(this) == true) { _viewModel.UsbSourceDirectory = dialog.FolderName; _viewModel.PrepareUsbMediaCommand.Execute(null); } }
    private void ChooseComponentImage_Click(object sender, RoutedEventArgs e) { var dialog = new OpenFileDialog { Title = "Selecione install.wim ou install.esd dentro da cópia preparada", Filter = "Imagens de instalação (*.wim;*.esd)|*.wim;*.esd", CheckFileExists = true, Multiselect = false }; if (dialog.ShowDialog(this) == true) _viewModel.ComponentImagePath = dialog.FileName; }
    private void ChooseComponentPackage_Click(object sender, RoutedEventArgs e) { var dialog = new OpenFileDialog { Title = "Selecione o aplicativo para adicionar", Filter = "Pacotes AppX/MSIX (*.appx;*.msix;*.appxbundle;*.msixbundle)|*.appx;*.msix;*.appxbundle;*.msixbundle", CheckFileExists = true, Multiselect = false }; if (dialog.ShowDialog(this) == true) { _viewModel.ComponentPackagePath = dialog.FileName; _viewModel.ShowAddPackageOptions = true; } }
    private void HidePackageOptions_Click(object sender, RoutedEventArgs e) => _viewModel.ShowAddPackageOptions = false;
    private void ChooseComponentDependencies_Click(object sender, RoutedEventArgs e) { var dialog = new OpenFileDialog { Title = "Selecione dependências do pacote, se necessárias", Filter = "Pacotes de dependência (*.appx;*.msix)|*.appx;*.msix", CheckFileExists = true, Multiselect = true }; if (dialog.ShowDialog(this) == true) _viewModel.ComponentDependencies = string.Join(";", dialog.FileNames); }
    private void ChooseComponentLicense_Click(object sender, RoutedEventArgs e) { var dialog = new OpenFileDialog { Title = "Selecione a licença XML do pacote, se necessária", Filter = "Licença XML (*.xml)|*.xml", CheckFileExists = true, Multiselect = false }; if (dialog.ShowDialog(this) == true) _viewModel.ComponentLicensePath = dialog.FileName; }
    private void ConfirmComponents_Click(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(this, "Aplicar as alterações à cópia preparada da mídia? A imagem selecionada será substituída nessa cópia após a validação do DISM. A origem original permanece intacta.", "Confirmar manutenção da imagem", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (answer == MessageBoxResult.Yes) _viewModel.ConfirmComponentsCommand.Execute(null);
    }
    private void DiscardComponents_Click(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(this, "Descartar todas as alterações da sessão montada?", "Descartar manutenção", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (answer == MessageBoxResult.Yes) _viewModel.DiscardComponentsCommand.Execute(null);
    }
    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Maximize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) { if (e.ClickCount == 2) Maximize_Click(sender, e); else if (e.ButtonState == MouseButtonState.Pressed && WindowState == WindowState.Normal) DragMove(); }
    private void Window_SizeChanged(object sender, SizeChangedEventArgs e) => AtualizarColunas();
    private void AtualizarColunas()
    {
        if (MediaSourceCards is null || SettingFields is null) return;
        MediaSourceCards.Columns = ActualWidth < 980 ? 1 : 2;
        SettingFields.Columns = ActualWidth < 700 ? 1 : ActualWidth < 1120 ? 2 : 3;
    }
}
