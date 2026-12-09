using CAMAPI.DotnetHelper;
using CAMAPI.EventHandler;
using CAMAPI.ModelFormerTypes;
using CAMAPI.TechOperation;

namespace ExtensionOperationWeldSeamNet;

/// <summary>
/// Handler of the job assignment of the operation: ENCY calls it every time it initializes the job assignment, and
/// the handler adds the Weld seam button to it, the same button as in the job assignment of Welding 5D/6D
/// </summary>
public class WeldSeamJobAssignment : ICamApiEventHandler, ICamApiHandlerTechOperationInitModelFormers
{
    /// <summary>
    /// Id of the button in the job assignment and of every seam it adds
    /// </summary>
    private const string WeldSeamItemId = "WeldSeam";

    /// <summary>
    /// Type of the items the button adds: the weld seam of the Welding operations
    /// </summary>
    private static readonly Guid WeldSeamItemType = new("{2885DB62-016F-4027-9758-47E875A5B970}");

    private const string WeldSeamItemTypeName = "TWeldSeamModelItem";
    private const string WeldSeamCaption = "Weld seam";

    /// <summary>
    /// Only synchronous mode: the job assignment must have the button when the call returns
    /// </summary>
    public bool GetAsyncMode(string interfaceUid)
    {
        return false;
    }

    /// <summary>
    /// Declares the weld seam among the supported items of the job assignment. Errors go to the ENCY log, an
    /// exception never leaves the method
    /// </summary>
    /// <param name="modelFormer">Job assignment of the operation</param>
    public void InitModelFormers(ICamApiModelFormer modelFormer)
    {
        try
        {
            using var jobAssignmentCom = ComWrapper.Adopt(modelFormer);
            var supportedItems = new WeldSeamSupportedItems();
            using var supportedItemsCom = ComWrapper.Create<ICamApiModelFormerMakeSupportedItems>(supportedItems);
            jobAssignmentCom.MakeSupportedItems(supportedItemsCom);
            if (supportedItems.Error != null)
                throw new Exception(supportedItems.Error);
        }
        catch (Exception e)
        {
            ErrorLog.Write($"Weld seam .NET: the Weld seam button is not added to the job assignment: {e.Message}");
        }
    }

    /// <summary>
    /// Fills the supported items of the job assignment when ENCY asks for them
    /// </summary>
    private sealed class WeldSeamSupportedItems : ICamApiModelFormerMakeSupportedItems
    {
        /// <summary>
        /// Error of the last call; null when the button was added
        /// </summary>
        public string? Error { get; private set; }

        /// <summary>
        /// Adds the Weld seam button. AllowDoubleItems is true: the same edge can carry several seams, as in Welding
        /// </summary>
        public void MakeSupportedItems(ICamApiModelFormerSupportedItems items)
        {
            try
            {
                Error = null;
                using var itemsCom = ComWrapper.Adopt(items);
                itemsCom.Invoke(i => i.AddItem(WeldSeamItemId, WeldSeamItemType, WeldSeamItemTypeName,
                    WeldSeamCaption, "", "", true, null));
            }
            catch (Exception e)
            {
                Error = $"AddItem({WeldSeamItemId}): {e.Message}";
            }
        }
    }
}
