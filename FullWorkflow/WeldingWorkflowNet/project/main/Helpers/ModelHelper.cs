using CAMAPI.Application;
using CAMAPI.DotnetHelper;
using CAMAPI.GeomModel;
using CAMAPI.Project;
using CAMAPI.ResultStatus;
using CAMAPI.Singletons;

namespace WeldingWorkflowNet.Helpers;

/// <summary>
/// Operations over the model: the bundled model file, its import and the selection.
/// </summary>
public static class ModelHelper
{
    /// <summary>
    /// Group the part is imported into: tree names of the model start with "Part\&lt;file name&gt;".
    /// </summary>
    public const string PartGroupName = "Part";

    private const string DataFolderName = "Data";
    private const string PathsSingletonId = "Extension.Global.Singletons.Paths";

    /// <summary>
    /// Full path to a file of the Data folder next to the extension dll.
    /// </summary>
    /// <param name="applicationCom">Running CAM application</param>
    /// <param name="extensionId">Id of any extension of this library, used to find the library</param>
    /// <param name="fileName">File name inside the Data folder</param>
    public static string DataFile(ComWrapper<ICamApiApplication> applicationCom, string extensionId, string fileName)
    {
        var path = Path.Combine(ModuleFolder(applicationCom, extensionId), DataFolderName, fileName);
        if (!File.Exists(path))
            throw new FileNotFoundException($"Bundled file not found: {path}", path);
        return path;
    }

    /// <summary>
    /// Imports the model file into the part group and stands the part on the table plane.
    /// </summary>
    public static void PrepareModel(ComWrapper<ICamApiProject> projectCom, string modelPath)
    {
        using (var importerCom = projectCom.GeomImporter())
            importerCom.ImportFile(modelPath, PartGroupName, false);

        PlaceOnTablePlane(projectCom, PartGroupName + @"\" + Path.GetFileName(modelPath));
    }

    /// <summary>
    /// Makes the node the only selected one: a job assignment adds its items from the selection.
    /// </summary>
    public static void SelectNode(ComWrapper<ICamApiProject> projectCom, string nodeFullName)
    {
        using var geomModelCom = projectCom.CAMAPIGeomModel();
        geomModelCom.DeselectAll();
        using var nodeCom = FindNode(geomModelCom, nodeFullName);
        nodeCom.SetSelected(true);
    }

    // Assembly.Location is empty here: with unload_mode umJustAfterExecution the host loads the
    // dll from memory. The extension manager still knows the library path, maybe with host macros.
    private static string ModuleFolder(ComWrapper<ICamApiApplication> applicationCom, string extensionId)
    {
        using var managerCom = applicationCom.GetExtensionManager();
        using var libraryCom = managerCom.GetLibraryInfo(extensionId);
        using var pathsCom = SystemExtensionFactory.GetSingletonExtension<ICamApiPaths>(PathsSingletonId);
        var modulePath = pathsCom.TryUnfoldPath(libraryCom.ModulePath());
        return Path.GetDirectoryName(modulePath)
               ?? throw new InvalidOperationException($"Cannot get the folder of '{modulePath}'");
    }

    // The model origin is mounted on the table top, and a CAD model does not have to start at
    // Z = 0: Part1.igs takes z -65..0. Only Z changes, the welding geometry is in model coordinates.
    private static void PlaceOnTablePlane(ComWrapper<ICamApiProject> projectCom, string partNodeName)
    {
        using var geomModelCom = projectCom.CAMAPIGeomModel();
        using var partNodeCom = FindNode(geomModelCom, partNodeName);
        using var entityCom = partNodeCom.GeometryEntity();
        var box = entityCom.Invoke(entity =>
        {
            var result = entity.GetBoundBox(Matrices.AxesAt(0, 0, 0), out var status);
            if (status.Code == TResultStatusCode.rsError)
                throw new InvalidOperationException(status.Description);
            return result;
        });
        geomModelCom.Transform(partNodeCom, Matrices.AxesAt(0, 0, -box.Min.Z));
    }

    private static ComWrapper<ICAMAPIGeometryTreeNode> FindNode(ComWrapper<ICAMAPIGeometryModel> geomModelCom, string fullName)
    {
        var nodeCom = geomModelCom.FindByFullName(fullName);
        if (nodeCom.IsNull)
            throw new InvalidOperationException($"Geometry node '{fullName}' not found");
        return nodeCom;
    }
}
