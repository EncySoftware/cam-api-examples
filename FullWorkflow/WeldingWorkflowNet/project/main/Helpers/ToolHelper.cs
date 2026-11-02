using CAMAPI.Application;
using CAMAPI.DotnetHelper;
using CAMAPI.TechOperation;
using STXMLPropTypes;

namespace WeldingWorkflowNet.Helpers;

/// <summary>
/// Gives an operation a tool of the requested size.
/// </summary>
public static class ToolHelper
{
    // The operation tool. The node has the layout of a tool exchange file, so a copy of it is
    // saved as one. The paths below are relative to this node.
    private const string OperationToolPath = "ToolSection.Tools(0)";
    private const string ToolFileExtension = ".sc12tool";
    private const string PropertiesPath = "Properties";
    // A classic tool keeps its diameter here as a number; for a shape tool it is a formula.
    private const string ClassicDiameterPath = PropertiesPath + ".Diameter";
    private const string ShapePath = PropertiesPath + ".ShapeTool(0)";
    // Shapes in Supplement/Tools/Tools.xml name their diameter parameter one of these ways.
    private static readonly string[] ShapeDiameterParameterIds = { "Diameter", "D" };
    private const string LengthPath = PropertiesPath + ".Length";
    // Tool length plus holder overhang. A separate number in the XML, and the machine axes of
    // the job assignment points are calculated with it.
    private const string OverhangPath = "AxialOverhang";

    /// <summary>
    /// Sets the diameter and the overall length of the operation tool; the overhang from
    /// spindle follows the length. Call it before the job assignment is filled: points get
    /// their machine axes from the tool when they are placed.
    /// </summary>
    public static void SetToolSize(
        ComWrapper<ICamApiApplication> applicationCom,
        ComWrapper<ICamApiTechOperation> operationCom,
        double diameterMm,
        double lengthMm)
    {
        // LoadFromXmlProp of a new operation keeps its old tool object, so editing the XML is not
        // enough. A tool imported for the operation reloads it, as the tool window does.
        var toolFile = Path.Combine(Path.GetTempPath(), $"WeldingWorkflow_{Guid.NewGuid():N}{ToolFileExtension}");
        try
        {
            SaveResizedToolCopy(operationCom, diameterMm, lengthMm, toolFile);
            applicationCom.ImportToolsFromFile(new[] { toolFile }, operationCom.Id());
        }
        finally
        {
            // The import copies the tool into the project tools.
            File.Delete(toolFile);
        }
    }

    // The new size goes to a detached copy of the tool, so the operation itself is not touched.
    private static void SaveResizedToolCopy(
        ComWrapper<ICamApiTechOperation> operationCom,
        double diameterMm,
        double lengthMm,
        string fileName)
    {
        using var xmlPropCom = operationCom.XMLProp();
        using var toolCom = xmlPropCom.InvokeAndWrap(xmlProp => xmlProp.FindProperty(OperationToolPath));
        if (toolCom.IsNull || !toolCom.PropExists(PropertiesPath))
            throw new InvalidOperationException($"Operation '{operationCom.Name()}' has no tool");

        var diameterPath = DiameterPath(toolCom)
            ?? throw new InvalidOperationException($"The tool of operation '{operationCom.Name()}' has no diameter parameter");
        if (!toolCom.PropExists(LengthPath))
            throw new InvalidOperationException($"The tool of operation '{operationCom.Name()}' has no length parameter");
        if (!toolCom.PropExists(OverhangPath))
            throw new InvalidOperationException($"The tool of operation '{operationCom.Name()}' has no overhang parameter");

        // Read in the operation, not in the copy: the overhang may be a formula of the holder
        // overhang, and a detached copy may lack what the formula refers to.
        var holderOverhangMm = toolCom.Flt(OverhangPath) - toolCom.Flt(LengthPath);

        using var copyCom = toolCom.InvokeAndWrap(tool => tool.GetCopy());
        copyCom.SetFlt(diameterPath, diameterMm);
        copyCom.SetFlt(LengthPath, lengthMm);
        copyCom.SetFlt(OverhangPath, lengthMm + holderOverhangMm);
        copyCom.Invoke(copy => copy.SaveToXMLFile(fileName));
    }

    // Path to the number that holds the tool diameter, or null if the shape has no diameter.
    private static string? DiameterPath(ComWrapper<IST_XMLPropPointer> toolCom)
    {
        if (!toolCom.PropExists(ShapePath))
            return ClassicDiameterPath;

        return ShapeDiameterParameterIds
            .Select(id => $"{ShapePath}.Parameters({id})")
            .FirstOrDefault(toolCom.PropExists);
    }
}
