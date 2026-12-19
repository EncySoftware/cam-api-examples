using System.Windows;

namespace ExtensionUtilityNotifyNet;

/// <summary>
/// Simple window to ask user for text input and whether new notifications pop up
/// </summary>
public partial class TextInputWindow
{
    /// <summary>
    /// User input from the text box
    /// </summary>
    public string? UserInput { get; private set; }

    /// <summary>
    /// State of the checkbox "New notifications pop up" when the user clicked OK
    /// </summary>
    public bool PopupsEnabled { get; private set; }

    /// <summary>
    /// Simple window to ask user for text input and whether new notifications pop up
    /// </summary>
    /// <param name="popupsEnabled">Initial state of the checkbox "New notifications pop up"</param>
    public TextInputWindow(bool popupsEnabled)
    {
        InitializeComponent();
        PopupsEnabledBox.IsChecked = popupsEnabled;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        UserInput = InputBox.Text;
        PopupsEnabled = PopupsEnabledBox.IsChecked == true;
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        UserInput = null;
        DialogResult = false;
        Close();
    }
}
