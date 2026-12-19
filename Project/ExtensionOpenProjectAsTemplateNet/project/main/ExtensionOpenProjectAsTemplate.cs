using System.Text;
using CAMAPI.Application;
using CAMAPI.DotnetHelper;
using CAMAPI.Extensions;
using CAMAPI.ResultStatus;
using CAMAPI.UIDialogs;
using CAMAPI.UIDialogs.DotnetHelper;

namespace ExtensionOpenProjectAsTemplateNet;

/// <summary>
/// Utility that opens a project file as a template: the project gets the content of the file, and Save asks for a
/// new path instead of writing over the file
/// </summary>
public class ExtensionOpenProjectAsTemplate : IExtension, IExtensionUtility
{
    private const string Title = "Open a project as a template";

    /// <inheritdoc />
    public IExtensionInfo? Info { get; set; }

    /// <summary>
    /// Asks for a project file, opens it in place of the current project and detaches the project from the file.
    /// Errors return in resultStatus, an exception never leaves the method
    /// </summary>
    /// <param name="context">Information about current running instance</param>
    /// <param name="resultStatus">Structure to return error</param>
    public void Run(IExtensionUtilityContext context, out TResultStatus resultStatus)
    {
        resultStatus = default;
        try
        {
            using var applicationCom = ComWrapper.Create(context.CamApplication);
            using var dialogsCom = UIDialogs.CreateHelper();

            var fileName = AskProjectFile(applicationCom, dialogsCom);
            if (string.IsNullOrEmpty(fileName))
                return;

            if (!TryOpenProject(applicationCom, fileName, out var reason))
            {
                ShowMessage(dialogsCom, reason, TMessageDialogType.mdtWarning);
                return;
            }

            using var projectCom = applicationCom.GetActiveProject();
            var filePathBefore = projectCom.FilePath();
            projectCom.DetachFromFile();
            var filePathAfter = projectCom.FilePath();

            ShowMessage(dialogsCom, Report(fileName, filePathBefore, filePathAfter), TMessageDialogType.mdtInformation);
        }
        catch (Exception e)
        {
            resultStatus.Code = TResultStatusCode.rsError;
            resultStatus.Description = e.Message;
        }
    }

    /// <summary>
    /// Project file the user selects, starting in the folder of the example projects; empty when the user cancels
    /// </summary>
    private static string AskProjectFile(ComWrapper<ICamApiApplication> applicationCom,
        ComWrapper<ICAMAPI_UIDialogsHelper> dialogsCom)
    {
        using var pathsCom = applicationCom.Paths();
        var examplesFolder = pathsCom.ExamplesFolder();
        return dialogsCom.Invoke(dialogs => dialogs.SelectFileDialog("Select a project to open as a template",
            "ENCY projects (*.stcp)|*.stcp|All files (*.*)|*.*", examplesFolder));
    }

    /// <summary>
    /// Opens the file in place of the current project, as the user does. False with the reason when the project is
    /// not opened, such as when the user cancels the question about the unsaved changes of the current project
    /// </summary>
    private static bool TryOpenProject(ComWrapper<ICamApiApplication> applicationCom, string fileName,
        out string reason)
    {
        try
        {
            applicationCom.OpenProject(fileName, addToReOpen: false);
            reason = "";
            return true;
        }
        catch (Exception e)
        {
            reason = e.Message;
            return false;
        }
    }

    /// <summary>
    /// What became of the project and of its file
    /// </summary>
    private static string Report(string fileName, string filePathBefore, string filePathAfter)
    {
        var text = new StringBuilder();
        text.AppendLine("The project is opened as a template:");
        text.AppendLine(fileName);
        text.AppendLine();
        text.AppendLine($"FilePath before DetachFromFile: {filePathBefore}");
        text.AppendLine($"FilePath after DetachFromFile: {(string.IsNullOrEmpty(filePathAfter) ? "empty" : filePathAfter)}");
        text.AppendLine();
        text.Append("Save asks for a path in the projects folder and does not write over the file.");
        return text.ToString();
    }

    /// <summary>
    /// Shows the text in an ENCY message box
    /// </summary>
    private static void ShowMessage(ComWrapper<ICAMAPI_UIDialogsHelper> dialogsCom, string text,
        TMessageDialogType dialogType)
    {
        var buttons = MessageBoxHelper.BuildButtons(TUIButtonType.btOk);
        dialogsCom.Invoke(dialogs =>
        {
            dialogs.MessageBox(text, dialogType, buttons, TUIButtonType.btOk, Title);
        });
    }
}
