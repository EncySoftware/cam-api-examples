using CAMAPI.DotnetHelper;

namespace ExtensionOperationWeldSeamNet;

/// <summary>
/// Writes an error to the ENCY log from a method that has no result status to return it
/// </summary>
internal static class ErrorLog
{
    /// <summary>
    /// Writes the message as an error; an exception never leaves the method
    /// </summary>
    public static void Write(string message)
    {
        try
        {
            using var loggerCom = ExtensionManagerHelper.Logger();
            loggerCom.Error(message);
        }
        catch
        {
            // no logger: the message is dropped
        }
    }
}
