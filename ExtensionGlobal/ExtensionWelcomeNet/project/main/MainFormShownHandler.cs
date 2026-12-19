using CAMAPI.ApplicationMainForm;
using CAMAPI.DotnetHelper;
using CAMAPI.EventHandler;
using CAMAPI.Logger;

namespace ExtensionWelcomeNet;

/// <summary>
/// Shows the greeting when the main window comes on the screen for the first time
/// </summary>
internal class MainFormShownHandler : ICamApiEventHandler, ICamApiHandlerApplicationMainFormIsVisibleChanged
{
    private volatile bool _stopped;
    private bool _shown;

    /// <summary>
    /// Ignore the events that come after the handler is unsubscribed
    /// </summary>
    public void Stop() => _stopped = true;

    /// <summary>
    /// Synchronous: the greeting comes while the main window appears
    /// </summary>
    public bool GetAsyncMode(string interfaceUid) => false;

    /// <summary>
    /// The main window is shown or closed, or the tab of ENCY in prime becomes current or goes to the background.
    /// The first true means the main window is on the screen
    /// </summary>
    public void ApplicationMainFormIsVisibleChanged(string handlerIdent, bool visible)
    {
        if (_stopped || !visible || _shown)
            return;
        _shown = true;
        try
        {
            using var applicationCom = SystemExtensionFactory.GetApplication();
            var greeting = Greeting.For(applicationCom.IsFirstRun(), applicationCom.PreviousVersion(), applicationCom.Version());
            if (greeting == null)
                return;

            using var notificationsCom = applicationCom.GetNotificationManager();
            notificationsCom.Add(TLogEventType.leInfo, greeting.Header, greeting.Body);
        }
        catch (Exception e)
        {
            // an exception must never leave a handler ENCY calls
            LogError(e.Message);
        }
    }

    private static void LogError(string message)
    {
        try
        {
            using var loggerCom = LoggerHelper.GetInstance();
            loggerCom.Error("ExtensionWelcomeNet: " + message);
        }
        catch
        {
            // the log is the last place to report to
        }
    }
}
