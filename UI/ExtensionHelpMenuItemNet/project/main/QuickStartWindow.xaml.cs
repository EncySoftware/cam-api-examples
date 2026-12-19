using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;

namespace ExtensionHelpMenuItemNet;

/// <summary>
/// Non-modal window with links to the documentation, the lessons and the examples of the CAM API
/// </summary>
public partial class QuickStartWindow : Window, IDisposable
{
    /// <summary>
    /// Non-modal window with links to the documentation, the lessons and the examples of the CAM API
    /// </summary>
    public QuickStartWindow()
    {
        InitializeComponent();
    }

    private void Link_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        e.Handled = true;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    /// <summary>
    /// Nothing to release: the window holds no COM objects
    /// </summary>
    public void Dispose()
    {
    }
}
