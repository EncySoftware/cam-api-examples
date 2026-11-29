using CAMAPI.DotnetHelper;
using CAMAPI.Extensions;
using CAMAPI.MCDFormerTypes;
using CAMAPI.ResultStatus;
using CAMAPI.TechOperation;
using STCustomPropTypes;
using STTypes;

namespace ExtensionOperationWeldSeamNet;

/// <summary>
/// Operation with weld seams in its job assignment: the Weld seam button adds a seam on every chain of the selected
/// edges, and the toolpath passes every seam along its curve
/// </summary>
public class ExtensionOperationWeldSeamNet :
    IExtension,
    ICamApiTechOperationSolver
{
    /// <summary>
    /// Name of the job assignment handler among the handlers of the operation
    /// </summary>
    private const string HandlerIdent = "ExtensionOperationWeldSeamNet.JobAssignment";

    /// <summary>
    /// Operation of the solver from InitSolver to FinalizeSolver, to unregister the handler
    /// </summary>
    private ComWrapper<ICamApiTechOperation>? _operationCom;

    /// <summary>
    /// Additional information about extension, provided in json file. It initializes in main CAM application
    /// </summary>
    public IExtensionInfo? Info { get; set; }

    /// <summary>
    /// Registers the job assignment handler on the operation
    /// </summary>
    public void InitSolver(ICamApiTechOperationSolverInitializeContext context, out TResultStatus resultStatus)
    {
        resultStatus = default;
        try
        {
            using var contextCom = ComWrapper.Adopt(context);
            _operationCom = contextCom.InvokeAndWrap(c => c.TechOperation);
            _operationCom.Invoke(operation =>
            {
                operation.RegisterHandler(HandlerIdent, new WeldSeamJobAssignment(), new ListString(), out var status);
                if (status.Code == TResultStatusCode.rsError)
                    throw new Exception($"RegisterHandler({HandlerIdent}): {status.Description}");
            });
        }
        catch (Exception e)
        {
            resultStatus.Code = TResultStatusCode.rsError;
            resultStatus.Description = e.Message;
        }
    }

    /// <summary>
    /// Unregisters the job assignment handler and releases the operation
    /// </summary>
    public void FinalizeSolver()
    {
        if (_operationCom == null)
            return;
        try
        {
            _operationCom.Invoke(operation =>
            {
                operation.UnregisterHandler(HandlerIdent, out var status);
                if (status.Code == TResultStatusCode.rsError)
                    throw new Exception($"UnregisterHandler({HandlerIdent}): {status.Description}");
            });
        }
        catch (Exception e)
        {
            ErrorLog.Write($"Weld seam .NET: {e.Message}");
        }
        finally
        {
            _operationCom.Dispose();
            _operationCom = null;
        }
    }

    /// <inheritdoc />
    public bool GetPropIterator(string pageId, out IST_CustomPropIterator? iterator, out TResultStatus resultStatus)
    {
        resultStatus = default;
        iterator = null;
        return false;
    }

    /// <inheritdoc />
    public void OnPropFilterChanged(string parameterName, string value)
    {
        //
    }

    /// <summary>
    /// Passes every weld seam of the job assignment along its curve: approach above the first point, engage, weld
    /// through the points of the curve, retract above the last point
    /// </summary>
    public void MakeWorkPath(ICamApiCLDReceiver cldFormer,
        ICamApiTechOperation techOperation,
        out TResultStatus resultStatus)
    {
        resultStatus = default;
        try
        {
            using var operationCom = ComWrapper.Adopt(techOperation);
            using var receiverCom = ComWrapper.Adopt(cldFormer);
            var seams = WeldSeam.ReadAll(operationCom);
            if (seams.Count == 0)
                throw new Exception("The job assignment has no weld seams: select edges and press Weld seam");

            using var xmlPropCom = operationCom.XMLProp();
            var approachDistance = xmlPropCom.Flt("WeldParams.ApproachDistance");
            for (var i = 0; i < seams.Count; i++)
                AddSeamPass(receiverCom, seams[i], i + 1, approachDistance);
        }
        catch (Exception e)
        {
            resultStatus.Code = TResultStatusCode.rsError;
            resultStatus.Description = e.Message;
        }
    }

    /// <summary>
    /// Pass of one seam through the points of its curve; the tool axis is the start normal of the seam all the way
    /// </summary>
    private static void AddSeamPass(ComWrapper<ICamApiCLDReceiver> receiverCom, WeldSeam seam, int number,
        double approachDistance)
    {
        var first = seam.Points[0];
        var last = seam.Points[^1];
        var axis = seam.Normal;
        receiverCom.Invoke(receiver =>
        {
            receiver.AddComment($"Weld seam {number}: {seam.Caption}");
            receiver.OutStandardFeed((int)TFeedTypeFlag.affRapid);
            receiver.CutTo5d(Offset(first, axis, approachDistance), axis);
            receiver.OutStandardFeed((int)TFeedTypeFlag.affEngage);
            receiver.CutTo5d(first, axis);
            receiver.OutStandardFeed((int)TFeedTypeFlag.affWorking);
            for (var i = 1; i < seam.Points.Count; i++)
                receiver.CutTo5d(seam.Points[i], axis);
            receiver.OutStandardFeed((int)TFeedTypeFlag.affRetract);
            receiver.CutTo5d(Offset(last, axis, approachDistance), axis);
        });
    }

    private static TST3DPoint Offset(TST3DPoint point, TST3DPoint direction, double distance)
    {
        return new TST3DPoint
        {
            X = point.X + direction.X * distance,
            Y = point.Y + direction.Y * distance,
            Z = point.Z + direction.Z * distance
        };
    }
}
