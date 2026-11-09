using CAMAPI.Application;
using CAMAPI.ApplicationMainForm;
using CAMAPI.DotnetHelper;
using CAMAPI.Extensions;
using CAMAPI.ResultStatus;
using WeldingWorkflowNet.Helpers;

namespace WeldingWorkflowNet;

/// <summary>
/// Seam welding utility: a single-pass weld along an edge of the bundled Part1.igs.
/// </summary>
public sealed class ExtensionSeamWelding : IExtension, IExtensionUtility
{
    /// <summary>
    /// Utility id, the same as in WeldingWorkflowNet.settings.json.
    /// </summary>
    public const string Id = "Extension.Utility.WeldingWorkflow.Seam";

    private const string ModelFileName = "Part1.igs";
    // The importer names an edge after the two faces it joins.
    private const string SeamEdgeNode = ModelHelper.PartGroupName + @"\" + ModelFileName + @"\Edge{Face11,Face7}";

    /// <inheritdoc />
    public IExtensionInfo? Info { get; set; }

    /// <summary>
    /// Entry point of the utility.
    /// </summary>
    /// <param name="context">Information about current running instance</param>
    /// <param name="resultStatus">Structure to return error</param>
    public void Run(IExtensionUtilityContext context, out TResultStatus resultStatus)
    {
        resultStatus = default;
        try
        {
            RunInternal(context);
        }
        catch (Exception e)
        {
            resultStatus.Code = TResultStatusCode.rsError;
            resultStatus.Description = e.Message;
            DialogHelper.ShowError(e.Message);
        }
    }

    private static void RunInternal(IExtensionUtilityContext context)
    {
        // arrange COM wrappers
        using var applicationCom = ComWrapper.Create(context.CamApplication);
        using var mainFormCom = applicationCom.MainForm();

        mainFormCom.BeginFreeze(TFreezeInterfaceType.afiiGeneral);
        try
        {
            // new project on the robot welding cell
            var modelPath = ModelHelper.DataFile(applicationCom, Id, ModelFileName);
            applicationCom.CreateNewProject();
            using var projectCom = applicationCom.GetActiveProject();
            WeldingCellHelper.PrepareProject(projectCom);

            // the part on the rotary table
            ModelHelper.PrepareModel(projectCom, modelPath);
            WeldingCellHelper.MountPartOnRotaryTable(projectCom);

            // welding operation and its toolpath
            applicationCom.SetMainWorkMode(TMainWorkMode.mwmMachining);
            TechnologyHelper.CreateSeamWelding(projectCom, SeamEdgeNode);

            // simulation
            SimulationHelper.RunSimulation(applicationCom, projectCom);
        }
        finally
        {
            mainFormCom.EndFreeze();
        }
    }
}
