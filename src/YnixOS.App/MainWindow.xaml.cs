using Microsoft.Win32;
using System.Windows;
using System.Windows.Input;

namespace YnixOS.App;
public partial class MainWindow : Window
{
    private readonly BuilderViewModel _viewModel;
    public MainWindow(BuilderViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = _viewModel;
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
        // Não definir MaxWidth/MaxHeight: o estado maximizado precisa ocupar toda a área útil do monitor.
    }
    private void ChooseIso_Click(object sender, RoutedEventArgs e) { var dialog = new OpenFileDialog { Title = "Selecione a ISO original do Windows", Filter = "Imagens ISO (*.iso)|*.iso|Todos os arquivos (*.*)|*.*", CheckFileExists = true, Multiselect = false }; if (dialog.ShowDialog(this) == true) _viewModel.IsoPath = dialog.FileName; }
    private void ChooseOutput_Click(object sender, RoutedEventArgs e) { var dialog = new SaveFileDialog { Title = "Escolha um novo destino para a ISO", Filter = "Imagem ISO (*.iso)|*.iso", AddExtension = true, DefaultExt = ".iso", OverwritePrompt = false, CheckPathExists = true }; if (dialog.ShowDialog(this) == true) _viewModel.OutputPath = dialog.FileName; }
    private void ChooseAnswerFile_Click(object sender, RoutedEventArgs e) { var dialog = new OpenFileDialog { Title = "Selecione um XML de instalação autônoma", Filter = "Arquivos XML (*.xml)|*.xml|Todos os arquivos (*.*)|*.*", CheckFileExists = true, Multiselect = false }; if (dialog.ShowDialog(this) == true) _viewModel.AnswerFilePath = dialog.FileName; }
    private void ChooseMediaDirectory_Click(object sender, RoutedEventArgs e) { var dialog = new OpenFolderDialog { Title = "Selecione a raiz da cópia preparada da mídia", Multiselect = false }; if (dialog.ShowDialog(this) == true) _viewModel.MediaDirectory = dialog.FolderName; }
    private void ChooseUsbSourceDirectory_Click(object sender, RoutedEventArgs e) { var dialog = new OpenFolderDialog { Title = "Selecione a pasta x64 ou x86 da mídia no pendrive", Multiselect = false }; if (dialog.ShowDialog(this) == true) _viewModel.UsbSourceDirectory = dialog.FolderName; }
    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Maximize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) { if (e.ClickCount == 2) Maximize_Click(sender, e); else if (e.ButtonState == MouseButtonState.Pressed && WindowState == WindowState.Normal) DragMove(); }
    private void Window_SizeChanged(object sender, SizeChangedEventArgs e) => AtualizarColunas();
    private void AtualizarColunas()
    {
        if (MediaSourceCards is null || BuildCards is null || SettingFields is null) return;
        MediaSourceCards.Columns = ActualWidth < 980 ? 1 : 2;
        BuildCards.Columns = ActualWidth < 980 ? 1 : 2;
        SettingFields.Columns = ActualWidth < 700 ? 1 : ActualWidth < 1120 ? 2 : 3;
    }
}
