using CAMAPI.DotnetHelper;
using CAMAPI.Extensions;
using CAMAPI.ResultStatus;

namespace ExtensionWelcomeNet;

/// <summary>
/// Global extension that greets the user once the main window is on the screen: on the first start of ENCY in the
/// profile of the user, and when ENCY of another version than at the previous start runs in the profile
/// </summary>
public class ExtensionWelcome : IExtension, IExtensionGlobal
{
    private const string HandlerIdent = "Extension.Welcome.Net.MainFormIsVisibleChanged";

    private MainFormShownHandler? _handler;

    /// <inheritdoc />
    public IExtensionInfo? Info { get; set; }

    /// <summary>
    /// Subscribes to the visibility of the main window, which does not exist yet. Errors return in the result, an
    /// exception never leaves the method
    /// </summary>
    public TResultStatus OnSCInitializing()
    {
        TResultStatus resultStatus = default;
        try
        {
            using var applicationCom = SystemExtensionFactory.GetApplication();
            var handler = new MainFormShownHandler();
            var events = new ListString();
            applicationCom.Invoke(application =>
            {
                application.RegisterHandler(HandlerIdent, handler, events, out var status);
                if (status.Code == TResultStatusCode.rsError)
                    throw new Exception(status.Description);
            });
            _handler = handler;
        }
        catch (Exception e)
        {
            resultStatus.Code = TResultStatusCode.rsError;
            resultStatus.Description = e.Message;
        }
        return resultStatus;
    }

    /// <summary>
    /// Unsubscribes from the visibility of the main window
    /// </summary>
    public TResultStatus OnSCFinalizing()
    {
        TResultStatus resultStatus = default;
        try
        {
            if (_handler == null)
                return resultStatus;
            _handler.Stop();
            _handler = null;

            using var applicationCom = SystemExtensionFactory.GetApplication();
            applicationCom.UnregisterHandler(HandlerIdent);
        }
        catch (Exception e)
        {
            resultStatus.Code = TResultStatusCode.rsError;
            resultStatus.Description = e.Message;
        }
        return resultStatus;
    }
}
