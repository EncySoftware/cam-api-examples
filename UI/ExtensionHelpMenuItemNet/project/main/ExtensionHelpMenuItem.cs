using CAMAPI.Application;
using CAMAPI.DotnetHelper;
using CAMAPI.Extensions;
using CAMAPI.ResultStatus;

namespace ExtensionHelpMenuItemNet;

/// <summary>
/// Item of its own in the help menu of the main window: opens the quick start window
/// </summary>
public class ExtensionHelpMenuItem : IExtension, IExtensionHelpMenuItem, IExtensionLazyUnloadable
{
    private readonly ExtensionWindowLazyUnloadable _windowManager = new();

    /// <inheritdoc />
    public IExtensionInfo? Info { get; set; }

    /// <summary>
    /// Allow unloading only when the window is closed
    /// </summary>
    public bool CanUnload
    {
        get => _windowManager.CanUnload;
        set { }
    }

    /// <summary>
    /// The user has clicked the item. ENCY calls it on its main thread; the window stays open after the call.
    /// Errors return in resultStatus, an exception never leaves the method
    /// </summary>
    /// <param name="context">Item the call is made for; lives only during the call</param>
    /// <param name="resultStatus">Structure to return error</param>
    public void Run(IExtensionHelpMenuItemContext context, out TResultStatus resultStatus)
    {
        resultStatus = default;
        try
        {
            using var applicationCom = ComWrapper.Create(context.CamApplication);
            _windowManager.SetOwnerHandle(applicationCom);
            _windowManager.ShowWindow(() => new QuickStartWindow());
        }
        catch (Exception e)
        {
            resultStatus.Code = TResultStatusCode.rsError;
            resultStatus.Description = e.Message;
        }
    }
}
