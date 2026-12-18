using CAMAPI.Application;
using CAMAPI.ApplicationMainForm;
using CAMAPI.DotnetHelper;
using CAMAPI.Extensions;
using CAMAPI.ResultStatus;
using WeldingWorkflowNet.Helpers;

namespace WeldingWorkflowNet;

/// <summary>
/// Spot welding utility: a chain of weld spots along the lap joint of the bundled LapJoint.stl.
/// </summary>
public sealed class ExtensionSpotWelding : IExtension, IExtensionUtility
{
    /// <summary>
    /// Utility id, the same as in WeldingWorkflowNet.settings.json.
    /// </summary>
    public const string Id = "Extension.Utility.WeldingWorkflow.Spot";

    private const string ModelFileName = "LapJoint.stl";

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
            TechnologyHelper.CreateSpotWelding(applicationCom, projectCom);

            // simulation
            SimulationHelper.RunSimulation(applicationCom, projectCom);
        }
        finally
        {
            mainFormCom.EndFreeze();
        }
    }
}
