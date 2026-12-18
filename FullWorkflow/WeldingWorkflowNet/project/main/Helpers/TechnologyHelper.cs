using CAMAPI.Application;
using CAMAPI.DotnetHelper;
using CAMAPI.ModelFormerTypes;
using CAMAPI.Project;
using CAMAPI.Technologist;
using CAMAPI.TechOperation;

namespace WeldingWorkflowNet.Helpers;

/// <summary>
/// Creates the welding operations and calculates their toolpath.
/// </summary>
public static class TechnologyHelper
{
    private const string SeamWeldingOperationTypeId = "TWeldingOp5D";
    // Supported item of TWeldingOp5D the seam is created as (TWeldSeamModelItem).
    private static readonly Guid WeldSeamItemType = new("{2885DB62-016F-4027-9758-47E875A5B970}");
    private const string WeldSeamItemId = "WeldSeam";

    private const string SpotWeldingOperationTypeId = "TPointWeldingOp";
    // The tool body is drawn at every spot, and the default tool is far too big for 3 mm sheets.
    private const double SpotToolDiameterMm = 5;
    private const double SpotToolLengthMm = 5;
    // Gun retreat before and after each spot, along the gun axis.
    private const double SpotClearanceMm = 30;
    // Height of the move points between the spots above the top of the joint.
    private const double MoveHeightMm = 40;
    // LapJoint.stl: the lower sheet takes x 0..120, the upper one x 80..200, both y 0..60;
    // the overlap x 80..120 is topped by the upper sheet at z = 6.
    private const double JointTopZ = 6;
    private const double JointMiddleY = 30;
    private static readonly double[] SpotXs = { 88, 100, 112 };

    /// <summary>
    /// Creates the seam welding operation with a single-pass weld along the edge and calculates
    /// its toolpath. The operation keeps its default tool: another tool would have to be set
    /// before the seam is added, the seam builds its torch vectors from the tool.
    /// </summary>
    public static void CreateSeamWelding(ComWrapper<ICamApiProject> projectCom, string seamEdgeNode)
    {
        using var technologistCom = projectCom.Technologist();
        using var operationCom = CreateOperation(technologistCom, SeamWeldingOperationTypeId);

        // Without a selected edge the operation shows a modal message instead of an error.
        ModelHelper.SelectNode(projectCom, seamEdgeNode);
        using var jobCom = operationCom.ModelFormerJobAssignment();
        using var itemsCom = jobCom.AddSupportedItemsSelected(WeldSeamItemType, WeldSeamItemId);
        if (itemsCom.Count() == 0)
            throw new InvalidOperationException($"Cannot add a weld seam on '{seamEdgeNode}'");
        using var itemCom = itemsCom.GetItem(0);

        // A single root pass on the seam instead of the passes of the operation.
        using var seamCom = itemCom.AsWeldSeamItem();
        seamCom.SetMultipassOverrideEnabled(true);
        seamCom.ClearPasses();
        seamCom.AddPass(0, 0, 0);

        // The default "Relative to curve" normal interpolation welds only half of a closed edge,
        // and the robot runs out of its axis limits; linear goes all the way round.
        using var curveCom = itemCom.InvokeAndWrap(item => item as ICamApiCurve5DModelItem);
        curveCom.SetInterpolationMode(TModelFormerInterpolationMode.aimLinear);

        CalculateToolpath(technologistCom);
    }

    /// <summary>
    /// Creates the spot welding operation with the chain weld, move, weld, move, weld along the
    /// lap joint and calculates its toolpath.
    /// </summary>
    public static void CreateSpotWelding(
        ComWrapper<ICamApiApplication> applicationCom,
        ComWrapper<ICamApiProject> projectCom)
    {
        using var technologistCom = projectCom.Technologist();
        using var operationCom = CreateOperation(technologistCom, SpotWeldingOperationTypeId);

        // Points get their robot axes from the tool when they are placed, so the tool goes first.
        ToolHelper.SetToolSize(applicationCom, operationCom, SpotToolDiameterMm, SpotToolLengthMm);

        using var jobCom = operationCom.ModelFormerJobAssignment();
        using var formerCom = jobCom.InvokeAndWrap(former => former as ICamApiModelFormerWithPointWeldingItems);
        SetSpotTemplate(formerCom);
        AddSpotChain(formerCom);

        CalculateToolpath(technologistCom);
    }

    private static ComWrapper<ICamApiTechOperation> CreateOperation(
        ComWrapper<ICamApiTechnologist> technologistCom,
        string operationTypeId)
    {
        using var rootCom = technologistCom.RootOperation();
        return technologistCom.CreateOperation(operationTypeId, rootCom.Id(), "");
    }

    private static void CalculateToolpath(ComWrapper<ICamApiTechnologist> technologistCom)
    {
        technologistCom.ResetAllOperationsToolpath();
        technologistCom.CalculateAllOperationsToolpath(true);
    }

    // The template is copied into a weld point when the point is created, so it goes first.
    private static void SetSpotTemplate(ComWrapper<ICamApiModelFormerWithPointWeldingItems> formerCom)
    {
        formerCom.SetClearancePosType(TModelFormerPointWeldingPositionType.pwPosAlongAxis);
        formerCom.SetClearanceLength(SpotClearanceMm);
        formerCom.SetEngagePosType(TModelFormerPointWeldingPositionType.pwPosOff);
        formerCom.SetRetractPosType(TModelFormerPointWeldingPositionType.pwPosOff);
    }

    // Every point goes after the previous one: AddXxxBefore cannot insert in front of the first point.
    private static void AddSpotChain(ComWrapper<ICamApiModelFormerWithPointWeldingItems> formerCom)
    {
        var chain = new List<ComWrapper<ICamApiModelItem>>();
        try
        {
            chain.Add(AddWeldPoint(formerCom, null, SpotXs[0]));
            for (var index = 1; index < SpotXs.Length; index++)
            {
                var moveX = (SpotXs[index - 1] + SpotXs[index]) / 2;
                chain.Add(AddMovePoint(formerCom, chain[^1], moveX));
                chain.Add(AddWeldPoint(formerCom, chain[^1], SpotXs[index]));
            }
        }
        finally
        {
            chain.ForEach(pointCom => pointCom.Dispose());
        }
    }

    private static ComWrapper<ICamApiModelItem> AddWeldPoint(
        ComWrapper<ICamApiModelFormerWithPointWeldingItems> formerCom,
        ComWrapper<ICamApiModelItem>? previousCom,
        double x)
    {
        // null appends the first point to the empty chain.
        using var weldCom = previousCom is null
            ? formerCom.InvokeAndWrap(former => former.AddWeldItemAfter(null!))
            : formerCom.AddWeldItemAfter(previousCom);

        // Wrist flip (Flip 5): without it the robot reaches the spots with axis R = 180,
        // outside the R limits of the MA1440 (-150..150).
        weldCom.SetFlipA5(true);
        // The local Z axis of the point is the gun axis: the gun comes from above.
        weldCom.SetMatrix(Matrices.AxesAt(x, JointMiddleY, JointTopZ));
        return weldCom.InvokeAndWrap(point => point as ICamApiModelItem);
    }

    private static ComWrapper<ICamApiModelItem> AddMovePoint(
        ComWrapper<ICamApiModelFormerWithPointWeldingItems> formerCom,
        ComWrapper<ICamApiModelItem> previousCom,
        double x)
    {
        using var moveCom = formerCom.AddMoveItemAfter(previousCom);

        // Same wrist flip as the weld points, so the robot keeps it between the spots.
        moveCom.SetFlipA5(true);
        moveCom.SetMatrix(Matrices.AxesAt(x, JointMiddleY, JointTopZ + MoveHeightMm));
        return moveCom.InvokeAndWrap(point => point as ICamApiModelItem);
    }
}
