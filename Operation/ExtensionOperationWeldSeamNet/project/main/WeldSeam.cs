using CAMAPI.DotnetHelper;
using CAMAPI.ModelFormerTypes;
using CAMAPI.TechOperation;
using STTypes;

namespace ExtensionOperationWeldSeamNet;

/// <summary>
/// Weld seam of the job assignment: its caption, the knot points of its curve and its start normal. A closed seam
/// starts at the start of its curve, which is not always StartPoint of the seam
/// </summary>
public record WeldSeam(string Caption, IReadOnlyList<TST3DPoint> Points, TST3DPoint Normal)
{
    /// <summary>
    /// Weld seams of the job assignment of the operation in their order; other items are skipped
    /// </summary>
    public static List<WeldSeam> ReadAll(ComWrapper<ICamApiTechOperation> operationCom)
    {
        var seams = new List<WeldSeam>();
        using var jobAssignmentCom = operationCom.ModelFormerJobAssignment();
        foreach (var itemCom in jobAssignmentCom.EnumerateItems())
        {
            using var weldSeamCom = itemCom.AsWeldSeamItem();
            if (weldSeamCom.IsNull)
                continue;

            // the weld seam is a 5D curve item too: the curve, its normals and tangents
            var caption = itemCom.Caption();
            using var curveItemCom = itemCom.AsInstanceOfOrThrow<ICamApiCurve5DModelItem>();
            seams.Add(new WeldSeam(caption, ReadKnotPoints(curveItemCom, caption), curveItemCom.StartNormal()));
        }
        return seams;
    }

    /// <summary>
    /// Knot points of the curve of the seam, KnotPoint[0..QntP]
    /// </summary>
    private static List<TST3DPoint> ReadKnotPoints(ComWrapper<ICamApiCurve5DModelItem> curveItemCom, string caption)
    {
        using var curveCom = curveItemCom.Curve();
        if (curveCom.IsNull)
            throw new Exception($"Weld seam {caption} has no curve");
        var count = curveCom.QntP();
        if (count < 1)
            throw new Exception($"Weld seam {caption}: the curve has no segments");
        var points = new List<TST3DPoint>(count + 1);
        for (var i = 0; i <= count; i++)
            points.Add(curveCom.KnotPoint(i));
        return points;
    }
}
