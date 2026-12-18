using CAMAPI.DotnetHelper;
using CAMAPI.Project;

namespace WeldingWorkflowNet.Helpers;

/// <summary>
/// Operations over project settings: the robot welding cell and the part setup.
/// </summary>
public static class WeldingCellHelper
{
    private static readonly Guid RobotCellGuid = new("{6CB20F5D-740B-4B4F-8079-55DCC23B97EE}");
    private const string RobotCellTypeName = "MotomanMA1440";

    // Workpiece connector of the "Rotatable workpiece" holder on the rotary table of the cell.
    // The CAM API demo scenarios for this cell mount the part on the same index.
    private const int RotaryTableConnectorIndex = 1;

    /// <summary>
    /// Sets the Motoman MA1440 robot welding cell as the machine of the project.
    /// </summary>
    public static void PrepareProject(ComWrapper<ICamApiProject> projectCom)
    {
        projectCom.SetMachine(RobotCellGuid, "", RobotCellTypeName);
    }

    /// <summary>
    /// Mounts the part of the first setup stage on the rotary table: the model origin lands on
    /// the table connector.
    /// </summary>
    public static void MountPartOnRotaryTable(ComWrapper<ICamApiProject> projectCom)
    {
        using var technologistCom = projectCom.Technologist();
        using var partAndStageListCom = technologistCom.PartAndStageList();
        using var partStageCom = partAndStageListCom.GetPartStage(0, 0);
        using var setupCom = partStageCom.WorkpieceSetup();
        setupCom.SetMachineSideConnectorIndex(RotaryTableConnectorIndex);
    }
}
