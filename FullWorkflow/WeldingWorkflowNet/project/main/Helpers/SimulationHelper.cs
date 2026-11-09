using CAMAPI.Application;
using CAMAPI.ApplicationMainForm;
using CAMAPI.DotnetHelper;
using CAMAPI.Project;

namespace WeldingWorkflowNet.Helpers;

/// <summary>
/// Operations in the simulation work mode.
/// </summary>
public static class SimulationHelper
{
    /// <summary>
    /// Switches to the simulation work mode and fast-simulates all operations with collision checks.
    /// </summary>
    public static void RunSimulation(
        ComWrapper<ICamApiApplication> applicationCom,
        ComWrapper<ICamApiProject> projectCom)
    {
        applicationCom.SetMainWorkMode(TMainWorkMode.mwmSimulating);

        using var simulatorCom = projectCom.Simulator();
        simulatorCom.SetBreakOnStopCommand(false);
        simulatorCom.SetBreakOnEndOfOperation(false);
        simulatorCom.SetBreakOnErrors(false);
        simulatorCom.SetCheckMachineCollisions(true);
        simulatorCom.SetCheckHolderCollisions(true);
        simulatorCom.SetToolPathVisible(true);
        simulatorCom.SetToolVisible(true);
        simulatorCom.ResetSimulationResults();
        simulatorCom.FastSimulateAllOperations();
    }
}
