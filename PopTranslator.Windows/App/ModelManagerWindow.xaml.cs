using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Navigation;

namespace PopTranslator;

/// <summary>Download, delete and hide Ollama models (same features as the Mac app's model manager).</summary>
public partial class ModelManagerWindow : Window
{
    readonly ModelManagerViewModel model;

    public ModelManagerWindow(ModelManagerViewModel model)
    {
        this.model = model;
        InitializeComponent();
        DataContext = model;
    }

    async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not InstalledRow row) return;
        // Deleting is permanent and affects every app that uses this Ollama, so always ask.
        var answer = MessageBox.Show(this,
            $"{row.Name} ({row.SizeText})을(를) Ollama에서 지울까요?\n\n"
            + "이 모델을 쓰는 다른 앱에서도 사라지고, 다시 쓰려면 새로 받아야 해요.",
            "모델 삭제", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (answer == MessageBoxResult.Yes) await model.DeleteAsync(row.Name);
    }

    void PullRecommended_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is string name) _ = model.PullAsync(name);
    }

    void CancelPull_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is string name) model.CancelPull(name);
    }

    void PullCustom_Click(object sender, RoutedEventArgs e) => PullCustom();

    void CustomName_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        PullCustom();
        e.Handled = true;
    }

    void PullCustom()
    {
        if (string.IsNullOrWhiteSpace(CustomName.Text) || !model.Reachable) return;
        _ = model.PullAsync(CustomName.Text);
        CustomName.Text = "";
    }

    void Link_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }
}
