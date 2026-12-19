using System.Reflection.Emit;
using System.Runtime.InteropServices;
using System.Windows;
using CAMAPI.Application;
using CAMAPI.DotnetHelper;
using CAMAPI.Extensions;
using CAMAPI.Logger;
using CAMAPI.ResultStatus;
using CAMAPI.UIDialogs.DotnetHelper;

namespace ExtensionUtilityNotifyNet;

/// <summary>
/// Utility to show dialog window
/// </summary>
public class ExtensionUtilityNotify: IExtension, IExtensionUtility
{
    /// <inheritdoc />
    public IExtensionInfo? Info { get; set; }
    
    /// <summary>
    /// Text and the state of the checkbox "New notifications pop up" the user confirmed with OK; null on Cancel
    /// </summary>
    private static (string Text, bool PopupsEnabled)? AskUserForText(bool popupsEnabled)
    {
        (string Text, bool PopupsEnabled)? result = null;

        var thread = new Thread(() =>
        {
            var window = new TextInputWindow(popupsEnabled);

            if (window.ShowDialog() == true && window.UserInput != null)
                result = (window.UserInput, window.PopupsEnabled);
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        return result;
    }

    /// <inheritdoc />
    public void Run(IExtensionUtilityContext context, out TResultStatus resultStatus)
    {
        resultStatus = default;
        try
        {
            using var applicationCom = ComWrapper.Create(context.CamApplication);
            using var notificationsCom = applicationCom.GetNotificationManager();

            var input = AskUserForText(notificationsCom.PopupsEnabled());
            if (input == null)
                return;

            // one flag for the whole ENCY: it stays as set until the next change or the restart of ENCY
            notificationsCom.SetPopupsEnabled(input.Value.PopupsEnabled);
            UIDialogs.Notify(TLogEventType.leInfo, "User input", input.Value.Text);
        }
        catch (Exception e)
        {
            resultStatus.Code = TResultStatusCode.rsError;
            resultStatus.Description = e.Message;
        }
    }
}
