# cam-api-examples
Examples of using API of ENCY 3

Documentation: https://docs.encycam.com/technical/CAMAPI/3/en/

Lessons: https://docs.encycam.com/technical/CAMAPI/3/en/src/Lessons/Main.html

AI generated docs: https://deepwiki.com/EncySoftware/cam-api-examples/2-overview

In-repo API guide: [**docs/**](./docs/README.md) — entry points, COM lifetime, error handling, UI patterns, macros, CAMAPI and CAMIPC reference.

> **Before you write your first plugin, read [COM lifetime management](./docs/general/com-lifetime.md).**
> Every COM object the API returns must be wrapped in a `ComWrapper<T>` and disposed with `using`.
> There is no garbage-collector safety net: a forgotten `using` is a permanent leak that surfaces as an
> error dialog or a crash **when the user closes ENCY**, far from the code that caused it.

To be possible **to build examples** from this repository you should first add our server to the nuget package sources list.
To do this just **run addNugetSources.cmd** script from the root of this repository.


## Projects information
### Custom interface between C++ and C#
- **Geometry library with IDL interfaces, a C++ object and a C# client, built and run through STBuild** - [**CustomIdlCppDotnet**](./CustomIdlCppDotnet/README.md)

### Custom interface between C++ and C#

- [**CustomIdlCppDotnet**](./CustomIdlCppDotnet/README.md): standalone geometry library with IDL interfaces, a C++ COM object, and a C# client; built and run by STBuild.

### Project data

- [**Project order card**](./Project/ExtensionProjectSaveLoadNet/README.md): save/load an extension-owned JSON document with CopyOnWrite.
- [**Project opened as a template**](./Project/ExtensionOpenProjectAsTemplateNet/project/main/README.md): open a project file and detach the project from it, so Save asks for a new path.

### Quick-start examples
- **Empty extension template** - [**ExtensionEmptyNet**](./ExtensionEmpty/ExtensionEmptyNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Extensionempty.mp4)

- **Global extension template** - [**ExtensionGlobalNet**](./ExtensionGlobal/ExtensionGlobalNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Extensionglobal.mp4)

- **Greeting on the first start of ENCY in the profile and after a change of the version** - [**ExtensionWelcomeNet**](./ExtensionGlobal/ExtensionWelcomeNet/project/main/README.md)

- **Utility extension template** - [**ExtensionUtilityNet**](./ExtensionUtility/ExtensionUtilityNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Extensionutility.mp4)

- **Greeting by the ENCY account name and the license: edition, term, company, connection, maintenance** - [**ExtensionLicenseInfoNet**](./ExtensionUtility/ExtensionLicenseInfoNet/project/main/README.md)


### UI examples
- **Custom dialog windows** - [**ExtensionUtilityDialogWindowNet**](./UI/ExtensionUtilityDialogWindowNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Extensionutilitydialogwindow.mp4)

- **ENCY inspector inside your own window** - [**ExtensionEmbeddedInspectorNet**](./UI/ExtensionEmbeddedInspectorNet/project/main/README.md)

- **Item of your own in the help menu, opening a quick start window** - [**ExtensionHelpMenuItemNet**](./UI/ExtensionHelpMenuItemNet/project/main/README.md)

- **Tab of your own in the main window** - [**ExtensionMainTabNet**](./UI/ExtensionMainTabNet/project/main/README.md)

- **Message box examples** - [**ExtensionUtilityMessageBoxNet**](./UI/ExtensionUtilityMessageBoxNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Extensionutilitymessagebox.mp4)

- **Notifying pop-up message** - [**ExtensionUtilityNotifyNet**](./UI/ExtensionUtilityNotifyNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Extensionutilitynotify.mp4)


### Fullworkflow examples
- **Full 3D workflow demo through utility** - [**FullWorkflow3DProject**](./FullWorkflow/FullWorkflow3DProject/project/main/README.md)
[**Demo movie**]()

- **Milling workflow with programmatic stock and fixtures** - [**WorkpieceMillingWorkflowNet**](./FullWorkflow/WorkpieceMillingWorkflowNet/project/main/README.md)
[**Demo movie**]()

- **Tool orientation of operations from face normals** - [**ToolOrientationFromFacesNet**](./FullWorkflow/ToolOrientationFromFacesNet/project/main/README.md)
[**Demo movie**]()

- **Robot welding cell: seam and spot welding workflows** - [**WeldingWorkflowNet**](./FullWorkflow/WeldingWorkflowNet/project/main/README.md)
[**Demo movie**]()

### CAMIPC examples
- **Create operations workflow** - [**ApplicationCreateOperations**](./ApplicationNet/CreateOperations/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Applicationcreateoperations.mp4)

- **Full 3D workflow demo through utility IPC** - [**ApplicationNetFullWorkflow3DProject**](./ApplicationNet/FullWorkflow3DProject/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Applicationfullworkflow3dproject.mp4)

- **Geometry import example** - [**ApplicationGeometryImporter**](./ApplicationNet/GeometryImporter/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Applicationgeometryimporter.mp4)


### Geometry examples
- **OBJ file importer** - [**AddinImportObjNet**](./Geometry/AddinImportObjNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Addinimportobj.mp4)

- **SVG geometry import** - [**AddinImportSvgNet**](./Geometry/AddinImportSvgNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Addinimportsvg.mp4)

- **Custom geometry import** - [**ExtensionUtilityGeomCustomImportNet**](./Geometry/ExtensionUtilityGeomCustomImportNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Extensionutilitygeomcustomimportnet.mp4)

- **Geometry importer utility** - [**ExtensionUtilityGeometryImporterNet**](./Geometry/ExtensionUtilityGeometryImporterNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Extensionutilitygeometryimporter.mp4)

- **Geometry model handling** - [**ExtensionUtilityGeometryModelNet**](./Geometry/ExtensionUtilityGeometryModelNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Extensionutilitygeometrymodel.mp4)

- **Geometry picker tool** - [**ExtensionUtilityGeometryPickerNet**](./Geometry/ExtensionUtilityGeometryPickerNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Extensionutilitygeometrypicker.mp4)

- **SVG import utility** - [**ExtensionUtilityImportSvgNet**](./Geometry/ExtensionUtilityImportSvgNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Extensionutilityimportsvg.mp4)

- **BTLx import utility** - [**ExtensionUtilityImportBtlxNet**](./Geometry/ExtensionUtilityImportBtlxNet/project/main/README.md)  

- **LCS coordinate creator** - [**ExtensionUtilityLCSCreatorNet**](./Geometry/ExtensionUtilityLCSCreatorNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Extensionutilitylcscreator.mp4)

- **CL data converter** - [**ExtensionGeomCLDataConverterNet**](./CLData/ExtensionGeomCLDataConverterNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Extensiongeomcldataconverter.mp4)

- **OSD maker example** - [**OSDMakerExampleNet**](./Geometry/OSDMakerExampleNet/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Osdmaker.mp4)

- **Picking selected objects of model** - [**UtilityGeometryEntityReader**](./Geometry/UtilityGeometryEntityReader/project/main/README.md)  
[**Demo movie**]()

- **Parametric 2D sketch drawing through the CAD API** - [**CadSketchDrawingNet**](./Geometry/CadSketchDrawingNet/project/main/README.md)  
[**Demo movie**]()


### Attributes examples
- **Basic attribute management** - [**ExtensionAttributesManageNet**](./Attributes/ExtensionAttributesManageNet/project/main/readme.md)  
[**Demo movie**](https://learn.encycam.com//examples/Attibutesmanage.mp4)


### Machine examples
- **Machine info utility** - [**ExtensionUtilityProjectMachineInfoNet**](./ProjectMachine/ExtensionUtilityProjectMachineInfoNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Extensionutilityprojectmachineinfo.mp4)
- **Flipping tool operations** - [**FlippingToolNet**](./Technologist/Operation/FlippingToolNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Extensionflippingtool.mp4)
- **Machine properties(dimensions) changing** - [**MachinePropsChangeNet**](./ProjectMachine/MachinePropsChangeNet/project/main/README.md)  
[**Demo movie**]()
- **Tool orientation from selected faces** - [**AlignToolToFaceNet**](./Technologist/Operation/AlignToolToFaceNet/project/main/README.md)  
[**Demo movie**]()


### Operation examples
- **Operation popup UI** - [**ExtensionOperationPopupNet**](./ExtensionOperationPopup/ExtensionOperationPopupNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Extensionoperationpopup.mp4)

- **Popup on change events** - [**ExtensionOperationPopupOnChangeNet**](./ExtensionOperationPopup/ExtensionOperationPopupOnChangeNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Extensionoperationpopuponchange.mp4)

- **NC code generation** - [**ExtensionUtilityNCMakerNet**](./GCodeGeneration/ExtensionUtilityNCMakerNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Extensionutilityncmaker.mp4)

- **APT program interpreted into a toolpath, arcs staying arcs** - [**AptArcsNet**](./GCodeGeneration/AptArcsNet/project/main/README.md)  
[**Demo movie**]()

- **Generated NC program opened in a web editor** - [**ExtensionNCOpenInWebEditorNet**](./GCodeGeneration/ExtensionNCOpenInWebEditorNet/project/main/README.md)  

- **Operation parameters** - [**ExtensionOperationParamsNet**](./Operation/ExtensionOperationParamsNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Extensionoperationparams.mp4)

- **Simple operation example** - [**ExtensionOperationSimpleNet**](./Operation/ExtensionOperationSimpleNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Extensionoperationsimple.mp4)

- **Weld seams in the job assignment of an extension operation** - [**ExtensionOperationWeldSeamNet**](./Operation/ExtensionOperationWeldSeamNet/project/main/README.md)  

- **Basic operations demo** - [**OperationNet**](./Technologist/Operation/OperationNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Extensionoperations.mp4)

- **Rename operations batch** - [**RenameOperationsNet**](./Technologist/Operation/RenameOperationsNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Renameoperations.mp4)


### Tool examples
- **DIN4000 tool import** - [**DIN4000ImportPluginNet**](./MachiningTools/DIN4000ImportPluginNet/ReadMe.md)  
[**Demo movie**](https://learn.encycam.com/examples/Din4000importcsv.mp4)

- **Tool creation example** - [**MachiningToolsCreateExample**](./MachiningTools/MachiningToolsCreateExampleNet/ReadMe.md)  
[**Demo movie**](https://learn.encycam.com/examples/Machiningtoolscreateexample.mp4)

- **Tools list management** - [**ExtensionUtilityProjectToolsListNet**](./ProjectToolsList/ExtensionUtilityProjectToolsListNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Extensionutilityprojecttoolslist.mp4)

- **Tool adding operations** - [**OperationToolAddNet**](./Technologist/Operation/OperationToolAddNet/project/main/README.md)  
[**Demo movie**](https://learn.encycam.com/examples/Extensionoperationtooladd.mp4)

- **Mill D10 from the component libraries installed as the tool of an operation, with its parameters and overhang** - [**LibraryToolForOperationNet**](./ToolAssemblies/LibraryToolForOperationNet/project/main/README.md)


### MachineKit examples
- **MachineKit file from an extension: connection, sleeve and mills created, saved and read back** - [**ExtensionMachineKitNet**](./MachineKit/ExtensionMachineKitNet/project/main/README.md)


### PLM examples
- **Batch NC generation and PLM export** — [**ExtensionBatchNCExportNet**](./GCodeGeneration/ExtensionBatchNCExportNet/project/main/README.md)
- **PLM integration example** - [**PLMExtensionNet**](./PLMIntegration/PLMExtensionNet/readme.md)  
[**Demo movie**](https://learn.encycam.com/examples/Plmintegration.mp4)