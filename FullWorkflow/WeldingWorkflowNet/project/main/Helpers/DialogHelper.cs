using CAMAPI.DotnetHelper;
using CAMAPI.UIDialogs;
using CAMAPI.UIDialogs.DotnetHelper;

namespace WeldingWorkflowNet.Helpers;

/// <summary>
/// Messages to the user.
/// </summary>
public static class DialogHelper
{
    private const string ErrorWindowTitle = "Welding workflow";

    /// <summary>
    /// Shows the error in a message box: CAMCore does not show the result status of a utility.
    /// </summary>
    public static void ShowError(string message)
    {
        using var dialogsCom = UIDialogs.CreateHelper();
        dialogsCom.Invoke(dialogs => dialogs.MessageBox(
            message,
            TMessageDialogType.mdtError,
            MessageBoxHelper.BuildButtons(TUIButtonType.btOk),
            TUIButtonType.btOk,
            ErrorWindowTitle));
    }
}
