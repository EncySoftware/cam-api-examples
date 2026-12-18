# PLM Integration — CAMAPI Reference

> Connect ENCY to a PLM (product lifecycle management) system. A PLM extension implements `IExtensionPLM`: ENCY calls it to connect, browse, find, download and upload models, workpieces, fixtures, tools, machines, postprocessors and projects. On the ENCY side any extension reaches the PLM manager (`IPLMManager`: connections of PLM extensions, factories of file lists and attributes) and `IPLMApplication` (the PLM data of objects imported from a PLM system).

**Namespace:** `CAMAPI.Extension.PLM`
**Helper:** no helper class for the interfaces of this namespace; the accessor `PLMManager` and the PLM methods of the application (`ImportToolsFromPLM`, `OpenProjectFromPLM`) are in `ApplicationHelper` (`CAMAPI.DotnetHelper`)
**Over IPC:** `CAMIPC.Extension.PLM` has only the connection lookup of the PLM manager — see [§9](#9-over-ipc)
**Example:** [`PLMIntegration/PLMExtensionNet`](../../PLMIntegration/PLMExtensionNet/project/main/src/PLMExtensionNet.cs) — a PLM extension that keeps its items in folders

---

## Table of Contents

1. [Who implements what](#1-who-implements-what)
2. [Writing a PLM extension](#2-writing-a-plm-extension)
3. [IPLMInterface](#3-iplminterface)
4. [Parameters](#4-parameters)
5. [Results, trees and items](#5-results-trees-and-items)
6. [Uploading a project](#6-uploading-a-project)
7. [ENCY side: IPLMManager and IPLMApplication](#7-ency-side-iplmmanager-and-iplmapplication)
8. [PLM in other interfaces](#8-plm-in-other-interfaces)
9. [Over IPC](#9-over-ipc)
10. [Enum reference](#10-enum-reference)
11. [Pitfalls](#11-pitfalls)

---

## 1. Who implements what

| Interface | Implemented by | Reached through |
|---|---|---|
| `IExtensionPLM` (`: IPLMInterface`, no members of its own) | The PLM extension | `IExtensionFactory.Create` for an extension declared under `"PLM"` in `settings.json` ([§2](#2-writing-a-plm-extension)) |
| `IPLMParameters` and its collections, `IPLMResult`, `IPLMTree` / `IPLMTreeItem`, `IPLMDataItems` / `IPLMDataItem`, `IPLMProjectStructItems` / `IPLMProjectStructItem` | The PLM extension | Returned by the methods of `IPLMInterface` |
| `IPLMParameterValues`, `IPLMItems`, `IPLMCAMProject` and its lists | ENCY | Passed into the methods of `IPLMInterface` |
| `IPLMFiles`, `IPLMItemAttributes` | Both sides | Passed in by ENCY (`UploadItem`, `IPLMCAMProject`), returned by the extension inside `IPLMDataItem`. `IPLMManager.CreatePLMFiles` / `CreatePLMItemAttributes` create new instances |
| `IPLMManager`, `IPLMConnectionsList` | ENCY | `ICamApiApplication.PLMManager` ([§7](#7-ency-side-iplmmanager-and-iplmapplication)) |
| `IPLMApplication`, `IPLMObjectInCAM` | ENCY | `QueryInterface` on `ICamApiApplication`, as the export example does ([§7](#7-ency-side-iplmmanager-and-iplmapplication)) |

- `IExtensionTypeInfoPLM` is the type info of an extension interacting with PLM systems; it has no members.
- `IPLMToolConverter` (`Init()`, `Convert(ItemId, Replace)`, `Free()`, each returning `IPLMResult`) converts a PLM tool to CAM; no member of this API returns or takes it.
- Collections have `Count` and a default indexed property `Items[Index]` — in C# the indexer `collection[i]`, zero-based.

---

## 2. Writing a PLM extension

Declare the extension under `"PLM"` in the `settings.json` of the library (the example's file):

```json
{
    "name": "PLM Extension on C#",
    "description": "PLM Extension on C#",
    "module_path": "${extensionJsonFolder}/PLMExtensionNet.dll",
    "extensions": [
        {
            "PLM": {
                "id": "PLM.Extension.Net",
                "name": "PLM Extension on C#",
                "caption": "PLM Extension on C#"
            }
        }
    ]
}
```

`IExtensionFactory.Create` returns the extension object for that `id` ([ExtensionFactory boilerplate](../general/extension-entry-points.md#extensionfactory-boilerplate), [JSON registration](../general/extension-entry-points.md#extension-json-registration)). The class implements `IExtensionPLM` and `IExtension`. Its members, with the signatures the example uses (a list of signatures, not a compilable unit):

```csharp
using CAMAPI.Extension.PLM;
using CAMAPI.Extensions;

// IExtension
IExtensionInfo? Info { get; set; }

// IPLMInterface: what the extension supports
bool SupportProjectLoad { get; }
bool SupportModelLoad { get; }
bool SupportMachineLoad { get; }
bool SupportPostprocessorLoad { get; }
bool SupportPostprocessorInsideMachineLoad { get; }
bool SupportToolLoad { get; }
bool SupportToolSave { get; }
bool SupportDomainAuth { get; }

// IPLMInterface: methods
void SetLanguage(uint languageID, byte codePage);
IPLMParameters GetParameters();
IPLMResult Connect(IPLMParameterValues values, Guid connectionId, bool useDomainAuth);
IPLMResult Disconnect();
IPLMResult Install();
IPLMResult Uninstall();
IPLMResult GetItem(TPLMItemType itemType, string itemId, out IPLMTree? items);
IPLMResult GetLinkedItem(TPLMItemType itemType, TPLMItemType linkedItemType, string itemId, out IPLMTree? items);
IPLMResult GetChilds(TPLMItemType itemType, string parentItemId, out IPLMTree? items);
IPLMResult FindItems(TPLMItemType itemType, string itemName, out IPLMTree items);
IPLMResult DownloadItems(IPLMItems items, string downloadPath, out IPLMDataItems dwnItems);
IPLMResult DownloadProject(string itemId, string downloadPath, out IPLMDataItems dwnItems,
    out IPLMProjectStructItems prjStructItems);
IPLMResult UploadProject(IPLMCAMProject project, bool saveAs, bool replace);
IPLMResult UploadItem(TPLMItemType itemType, string itemId, IPLMFiles files, IPLMItemAttributes itemAttributes,
    bool replace, out IPLMDataItems uplItems);
IPLMResult GetItemData(TPLMItemType itemType, string itemId, out IPLMDataItem itemData);
```

The returned objects are classes of the extension. The example has one per interface — `PLMResult`, `PLMTree`, `PLMTreeItem`, `PLMDataItem`, `PLMDataItems`, `PLMFiles`, `PLMProjectStructItems`, the parameter classes — in [`project/main/src`](../../PLMIntegration/PLMExtensionNet/project/main/src/) next to the extension. Its result class:

```csharp
using CAMAPI.Extension.PLM;

public class PLMResult : IPLMResult
{
    public int Code { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
    public string WarningMessage { get; set; } = string.Empty;
}
```

The example reports a failure through the result and catches its own exceptions instead of throwing ([error-handling.md](../general/error-handling.md)):

```csharp
public IPLMResult GetItem(TPLMItemType itemType, string itemId, out IPLMTree? items)
{
    if (string.IsNullOrEmpty(itemId))
    {
        items = null;
        return new PLMResult { Code = 1, ErrorMessage = "The item identifier is empty" };
    }

    var tree = new PLMTree();   // the example's IPLMTree
    tree.AddTreeItem(itemId, itemId, string.Empty, itemType);
    items = tree;
    return new PLMResult();     // Code 0: success
}
```

---

## 3. IPLMInterface

The interface ENCY calls on a PLM extension (through `IExtensionPLM`). Every method except `SetLanguage` and `GetParameters` returns an `IPLMResult` ([§5](#5-results-trees-and-items)).

| Method | Description |
|---|---|
| `SetLanguage(LanguageID, CodePage)` | Sets the language (an LCID, `uint` in C#) and the code page associated with it |
| `GetParameters()` → `IPLMParameters` | The parameters of the extension: connection, login, settings, project preview ([§4](#4-parameters)) |
| `Connect(Values, ConnectionId, UseDomainAuth)` | Connects using the parameter values. `ConnectionId` (`Guid`) is a unique identifier for the connection session; `UseDomainAuth` tells whether domain authentication should be used |
| `Disconnect()` | Disconnects |
| `Install()` | Performs the setup steps for integrating the extension |
| `Uninstall()` | Performs the cleanup for a proper uninstallation |
| `GetItem(ItemType, ItemId, out Items)` | The item of type `ItemType` with the identifier `ItemId`, in an `IPLMTree` |
| `GetLinkedItem(ItemType, LinkedItemType, ItemId, out Items)` | The item of type `LinkedItemType` linked to the item `ItemId` of type `ItemType` |
| `GetChilds(ItemType, ParentItemId, out Items)` | The child items of the parent item `ParentItemId` |
| `FindItems(ItemType, ItemName, out Items)` | Items of type `ItemType` found by the name `ItemName` |
| `DownloadItems(Items, FilePath, out DwnItems)` | Downloads the items `Items` (`IPLMItems`) to the path `FilePath`; `DwnItems` describes the downloaded items |
| `DownloadProject(ItemId, FilePath, out DwnItems, out PrjStructItems)` | Downloads the project `ItemId` to `FilePath`: `DwnItems` holds its files, `PrjStructItems` its structure items |
| `UploadProject(Project, SaveAs, Replace)` | Uploads the project `Project` ([§6](#6-uploading-a-project)). `SaveAs`: save it as a new instance; `Replace`: replace an existing project |
| `UploadItem(ItemType, ItemId, Files, ItemAttributes, Replace, out UplItems)` | Uploads an item with its files and attributes; `Replace`: replace an existing item. `UplItems` describes the uploaded items |
| `GetItemData(ItemType, ItemId, out ItemData)` | Detailed data of an item, in an `IPLMDataItem` |

| Property (read-only, `bool`) | The extension supports |
|---|---|
| `SupportProjectLoad` | Working with projects |
| `SupportModelLoad` | Working with models |
| `SupportMachineLoad` | Working with machines |
| `SupportPostprocessorLoad` | Working with postprocessors |
| `SupportPostprocessorInsideMachineLoad` | Working with postprocessors inside machines |
| `SupportToolLoad` | Loading tools from the external system |
| `SupportToolSave` | Saving tools to the external system |
| `SupportDomainAuth` | Domain authentication |

---

## 4. Parameters

`IPLMParameters` groups what the extension asks from the user:

| Property | Type | Description |
|---|---|---|
| `Connection` | `IPLMConnectionParameters` | Connection parameters |
| `Login` | `IPLMLoginParameters` | Login parameters for user authentication |
| `Settings` | `IPLMSettingsParameters` | Settings parameters for configuring the extension |
| `ProjectPreview` | `IPLMProjectPreview` | Project preview: `Width`, `Height` |

| Interface | Members |
|---|---|
| `IPLMConnectionParameter` (in `IPLMConnectionParameters`) | `Id`, `Name` (display name), `DefaultValue`, `Order` (the order in which the parameter appears) |
| `IPLMLoginParameter` (in `IPLMLoginParameters`) | `Id`, `Name`, `DefaultValue`, `Order`; `Mandatory`, `Password` (a password field), `Login` (a login field), `LOV` — `IPLMLoginParamListOfValues`, the possible values |
| `IPLMLoginParamValue` (in `IPLMLoginParamListOfValues`) | `Value`, `DisplayName` |
| `IPLMSettingsParameter` (in `IPLMSettingsParameters`) | `Id`, `Name`, `DefaultValue`, `Order` |
| `IPLMParameterValue` (in `IPLMParameterValues`, passed to `Connect`) | `Id`, `Value` |

All members are read-only strings, except `Order` (`int`), the `bool` flags and `LOV`. The example declares the connection parameters `Host` and `Port`, the login parameters `Login` and `Password`, the setting `PLMFolder`, and in `Connect` takes the values it got by their `Id` ([`PLMParameters.cs`](../../PLMIntegration/PLMExtensionNet/project/main/src/Parameters/PLMParameters.cs)).

---

## 5. Results, trees and items

### IPLMResult

| Property | Type | Description |
|---|---|---|
| `Code` | `int` | Result code of the operation |
| `ErrorMessage` | `string` | Error message |
| `WarningMessage` | `string` | Warning message |

The example returns `Code` `0` with empty messages on success and `Code` `1` with an `ErrorMessage` on failure.

### IPLMTree and IPLMTreeItem

`IPLMTree` is a collection of `IPLMTreeItem` — what `GetItem`, `GetLinkedItem`, `GetChilds` and `FindItems` return.

| `IPLMTreeItem` property | Type | Description |
|---|---|---|
| `Id` | `string` | Unique identifier of the item |
| `Name` | `string` | Display name |
| `Type` | `TPLMItemType` | Type of the item |
| `Comment` | `string` | Comment |
| `ChildsLoaded` | `bool` | Whether the child items have been loaded |
| `Childs` | `IPLMTree` | The child items |

### Items and data items

| Interface | Members |
|---|---|
| `IPLMItem` (in `IPLMItems`, passed to `DownloadItems`) | `Id`, `Type` (`TPLMItemType`) |
| `IPLMDataItem` (in `IPLMDataItems`) | `Id`, `Name`, `Type` (`TPLMItemType`), `TimeStamp` (`double`, last modification time), `Files` (`IPLMFiles`), `Attributes` (`IPLMItemAttributes`), `ConnectionId` (`string`, the connection associated with the item) |
| `IPLMProjectStructItem` (in `IPLMProjectStructItems`) | `Id`, `Name`, `Type` (`TPLMItemType`), `TimeStamp` (`double`) — structure items of a downloaded project |
| `IPLMFiles` | `Count`, `Items[Index]` → `string`: file names |
| `IPLMItemAttributes` | Attributes as key and value: `Count`, `Values[Id]` (`string`, read and write), `Add(Id, Value)`, `Remove(Id)`, `Exists(Id)` → `bool` |

The example fills `TimeStamp` with `DateTime.ToOADate()`.

---

## 6. Uploading a project

`UploadProject` gets an `IPLMCAMProject` from ENCY:

| Property | Type | Description |
|---|---|---|
| `Id` | `string` | Unique identifier of the CAM project |
| `ProjectPath` | `string` | Full path to the project |
| `ProjectFiles` | `IPLMCAMProjectFiles` | Files of the project: `IPLMCAMProjectFile` with `FileName` and `Action` (`TPLMFileAction`: the action to perform on the file) |
| `ProjectPreview` | `string` | Preview of the project |
| `NCFiles` | `IPLMFiles` | NC files of the project |
| `ReportFiles` | `IPLMFiles` | Report files of the project |
| `OperationList` | `IPLMOperationList` | Operations: `IPLMOperation` with `Num`, `Type` (`string`), `Name`, `ToolNum`, `Time` (`double`), `Comment`, `NCProgram` |
| `ToolList` | `IPLMToolList` | Tools: `IPLMTool` with `Num`, `Type` (`string`), `Comment` |

```csharp
public IPLMResult UploadProject(IPLMCAMProject project, bool saveAs, bool replace)
{
    var files = new List<string>();
    for (var i = 0; i < project.ProjectFiles.Count; i++)
        files.Add(project.ProjectFiles[i].FileName);
    // ... store the files under project.Id
    return new PLMResult();
}
```

---

## 7. ENCY side: IPLMManager and IPLMApplication

### IPLMManager

The PLM manager of ENCY, from `ICamApiApplication.PLMManager`. It has no helper of its own: call it through `Invoke` / `InvokeAndWrap`.

```csharp
using CAMAPI.DotnetHelper;
using CAMAPI.Extension.PLM;

// context: IExtensionUtilityContext of IExtensionUtility.Run, see entry-points.md
using var contextCom = ComWrapper.Adopt(context);
using var applicationCom = contextCom.InvokeAndWrap(c => c.CamApplication);
using var plmManagerCom = applicationCom.PLMManager();   // ComWrapper<IPLMManager>
```

| Method | Returns | Description |
|---|---|---|
| `CreatePLMItemAttributes()` | `IPLMItemAttributes` | New instance of PLM item attributes |
| `CreatePLMFiles()` | `IPLMFiles` | New instance of PLM files |
| `SetConnectionLost(AConnectionId)` | — | Handles the loss of the connection `AConnectionId` (`Guid`) |
| `FindFirstConnectionByExtensionType(ExtensionTypeId)` | `string` | The first connection of the PLM extension `ExtensionTypeId` |
| `GetConnectionsByExtensionType(ExtensionTypeId)` | `IPLMConnectionsList` | The connections of the PLM extension: `Count` and `Items[Index]` (`string`) |
| `ShowAuthDialogAndConnect(ConnectionId)` | `bool` | Shows the login dialog for the connection `ConnectionId` (`Guid`) and connects using the entered credentials |
| `FindConnectionsByParameter(ExtensionTypeId, ParameterId, Value)` | `IPLMConnectionsList` | The connections of the PLM extension whose connection parameter `ParameterId` (the `Id` of an `IPLMConnectionParameter`) equals `Value`, compared ignoring case. Only connection parameters are searched, login parameters never are. Lets an external caller pick the connection by what it knows — for example, the name of the PLM database — instead of the connection name configured on this machine |

```csharp
const string extensionTypeId = "PLM.Extension.Net";   // the id of the example's PLM extension

var firstConnection = plmManagerCom.Invoke(m => m.FindFirstConnectionByExtensionType(extensionTypeId));

using var connectionsCom = plmManagerCom.InvokeAndWrap(m => m.GetConnectionsByExtensionType(extensionTypeId));
var count = connectionsCom.Invoke(c => c.Count);
for (var i = 0; i < count; i++)
    Console.WriteLine(connectionsCom.Invoke(c => c[i]));

// the connections whose connection parameter Host (declared by the example) is plm.example.com
using var byHostCom = plmManagerCom.InvokeAndWrap(
    m => m.FindConnectionsByParameter(extensionTypeId, "Host", "plm.example.com"));
```

### IPLMApplication and IPLMObjectInCAM

`IPLMApplication.FindObjectByID(PLMObjectID)` returns the PLM data of an object imported from a PLM system, as `IPLMObjectInCAM`:

| Property | Type | Description |
|---|---|---|
| `PLMObjectId` | `string` | ID of the object in the PLM manager |
| `IdInPLM` | `string` | ID of the object in the external PLM system |
| `Name` | `string` | Display name of the PLM item |
| `ItemType` | `TPLMItemType` | Type of the PLM item |
| `TimeStamp` | `double` | Last modification time |
| `ConnectionId` | `string` | The connection associated with the item |

The ID to look up is `PLMObjectID` of an imported model ([geometry.md](geometry.md#icamapiimportedgeometryentity-imported-folder-metadata)). The export example gets `IPLMApplication` by `QueryInterface` on the application:

```csharp
// importedCom: ComWrapper<ICamApiImportedGeometryEntity>, see geometry.md
if (importedCom.ImportedFromPLM())
{
    var plmObjectId = importedCom.PLMObjectID();
    using var plmApplicationCom = applicationCom.AsInstanceOf<IPLMApplication>();
    if (plmApplicationCom != null)
    {
        using var plmObjectCom = plmApplicationCom.InvokeAndWrap(p => p.FindObjectByID(plmObjectId));
        if (!plmObjectCom.IsNull)
            Console.WriteLine($"{plmObjectCom.Invoke(o => o.Name)}: {plmObjectCom.Invoke(o => o.IdInPLM)}");
    }
}
```

The example treats a null result as an object that is not resolved in this session — for example, in a project opened locally — and goes on.

---

## 8. PLM in other interfaces

| Member | Helper | Description |
|---|---|---|
| `ICamApiApplication.ImportToolsFromPLM` | `ImportToolsFromPLM(extensionTypeId, itemIds, connectionId = "", operationID = "")` → `IReadOnlyList<string>` (`ApplicationHelper`) | Imports machining tools from a PLM system into the active project — see below |
| `ICamApiApplication.OpenProjectFromPLM` | `OpenProjectFromPLM(plmItemId, connectionId)` (`ApplicationHelper`) | Closes the current project without saving and opens one from a PLM system |
| `ICamApiProject.PLMItemId` / `PLMConnectionId` | `PLMItemId()` / `PLMConnectionId()` (`ProjectHelper`) | Identifier of the project inside the PLM system and of the PLM connection (`Guid`), if the project was loaded from PLM ([project.md](project.md#icamapiproject)) |
| `ICamApiImportedGeometryEntity.ImportedFromPLM` / `PLMObjectID` | `ImportedFromPLM()` / `PLMObjectID()` (`ImportedGeometryEntityHelper`) | Whether an imported model came from a PLM system, and its ID in the PLM manager ([geometry.md](geometry.md#icamapiimportedgeometryentity-imported-folder-metadata)) |
| `ICamApiApplicationMainForm.LoadProjectFromPLM`, `ExportProjectToPLM`, `ConnectPLMConnection`, `DisconnectPLMConnection` | Same names, each taking `long connectionId` (`ApplicationMainFormHelper`) | PLM commands of the main window ([ui.md](ui.md#methods--plm-and-cloud)) |
| `ICamApiMainFormUiInfo.GetUiPLMInfo` | — (call through `Invoke` on the wrapper from `GetUiInfo()` of `ApplicationMainFormHelper`) | State of the PLM connections in the main window: `ICamApiMainFormUiPLMInfo` with `GetCount()` and `GetUiPLMInfoItem(Index)` → `ICamApiMainFormUiPLMInfoItem` (`GetCaption()`, `GetConnected()`, `GetSupportPrj()`, `GetConnectionId()`) ([ui.md](ui.md#icamapimainformuiinfo--ui-state-snapshot)) |

### ImportToolsFromPLM

- Several items are downloaded in one session, so a batch costs one round trip to the PLM system instead of one per tool.
- A tool that comes from an origin already present in the project replaces that tool instead of being added next to it; the place of the tool in the machine (identifier, number, magazine) is kept.
- `extensionTypeId` — the identifier of the PLM extension that defines which PLM system to use. Required.
- `itemIds` — identifiers of the tool assembly items inside the PLM system. At least one; repeated identifiers are imported once and reported in the log.
- `connectionId` — optional, as returned by `FindFirstConnectionByExtensionType` or `GetConnectionsByExtensionType`. When empty, the only connection of the given extension type is used; when several connections of that type are configured, an empty value is an error that lists the connections found.
- `operationID` — optional: the operation the imported tool becomes the tool of; a single item only, since an operation has exactly one tool. When the operation cannot use the tool, the tool still stays in the project tools and the reason goes to the log.
- Fails when at least one item has not been imported; the message then holds a summary line and a line per failed item, and the helper throws `Exception` with it. Items imported before the failure stay in the project.
- Returns the identifiers of the imported tools in the order of the requested items. Pass one to `ShowToolWindow` of the main form to show the tool to the user.

```csharp
// toolItemIds: IEnumerable<string> of tool assembly items in the PLM system
var toolIds = applicationCom.ImportToolsFromPLM(extensionTypeId, toolItemIds, firstConnection);
using var mainFormCom = applicationCom.MainForm();
mainFormCom.ShowToolWindow(toolIds[0]);
```

---

## 9. Over IPC

`CAMIPC.Extension.PLM` has only `IIpcPLMManager`, from `ICamIpcApplication.GetPLMManager(ref TExecuteContext)`; the helper is `PLMManager()` in `CAMIPC.DotnetHelper.ApplicationHelper`.

| `IIpcPLMManager` member | Returns | Description |
|---|---|---|
| `GetInstanceId()` | `string` | Identifier for IPC routing; you do not call it |
| `FindFirstConnectionByExtensionType(ExtensionTypeId, ref ctx)` | `string` | As in `IPLMManager` |
| `GetConnectionsByExtensionType(ExtensionTypeId, ref ctx)` | `string` | The connections as one string; in CAMAPI the same method returns `IPLMConnectionsList` |
| `FindConnectionsByParameter(ExtensionTypeId, ParameterId, Value, ref ctx)` | `string` | As in `IPLMManager`; the names of the connections in one string, separated by `;` |

- There is no IPC counterpart of `IPLMInterface`, `IPLMApplication`, `CreatePLMItemAttributes`, `CreatePLMFiles`, `SetConnectionLost` or `ShowAuthDialogAndConnect`: a PLM extension is a CAMAPI extension.
- Over IPC the application has `OpenProjectFromPLM` and `ImportToolsFromPLM` with the same helper names, and `ICamIpcProject` has `GetPLMItemId` / `GetPLMConnectionId` (helpers `PLMItemId()` / `PLMConnectionId()`). See also [`../ipc/extra.md`](../ipc/extra.md#camipcextensionplm--plm-connection-management).

```csharp
using CAMAPI.DotnetHelper;
using CAMAPI.ResultStatus;
using CAMIPC.DotnetHelper;
using CAMIPC.ExecuteContext;

// appCom: ComWrapper<ICamIpcApplication>, see ../ipc/connection.md; extensionTypeId as in §7
using var plmManagerCom = appCom.PLMManager();   // ComWrapper<IIpcPLMManager>
var firstConnection = plmManagerCom.Invoke(m =>
{
    var context = new TExecuteContext();
    var id = m.FindFirstConnectionByExtensionType(extensionTypeId, ref context);
    if (context.ResultStatus.Code == TResultStatusCode.rsError)
        throw new Exception(context.ResultStatus.Description);
    return id;
});
```

---

## 10. Enum reference

### TPLMItemType

| Value | Name | Meaning |
|---|---|---|
| 0 | `itNone` | No item type specified |
| 1 | `itModel` | 3D geometry model of the part |
| 2 | `itWorkpiece` | 3D model of the workpiece |
| 3 | `itTool` | A tool used in the operation |
| 4 | `itMachine` | A machine used for processing |
| 5 | `itProject` | A CAM project |
| 6 | `itPostprocessor` | A postprocessor that converts toolpaths into machine-readable code |
| 7 | `itFixture` | 3D model of the fixture |

### TPLMFileAction

| Value | Name | Meaning |
|---|---|---|
| 0 | `faNone` | No action specified |
| 1 | `faCreate` | Create a new file in the PLM system |
| 2 | `faUpdate` | Update an existing file in the PLM system |
| 3 | `faDelete` | Delete a file from the PLM system |

---

## 11. Pitfalls

- **Connection identifiers come in three types.** `Guid` in `Connect`, `SetConnectionLost`, `ShowAuthDialogAndConnect` and `ICamApiProject.PLMConnectionId`; `string` in `FindFirstConnectionByExtensionType`, `IPLMConnectionsList`, `IPLMDataItem.ConnectionId`, `IPLMObjectInCAM.ConnectionId`, `OpenProjectFromPLM` and `ImportToolsFromPLM`; `int64` in the main-window commands `LoadProjectFromPLM`, `ExportProjectToPLM`, `ConnectPLMConnection`, `DisconnectPLMConnection` — the type `ICamApiMainFormUiPLMInfoItem.GetConnectionId` returns.
- **Several connections of one extension type.** `ImportToolsFromPLM` with an empty `connectionId` then fails: pass one from `GetConnectionsByExtensionType`.
- **No exceptions out of `IPLMInterface`.** Report a failure in the returned `IPLMResult`, as the example does.
- **`IPLMFiles` has no way to add a file.** The interface has only `Count` and `Items`: an extension that returns files implements its own collection, as the example's `PLMFiles`.

---

## Related Examples

| Example | Location | Topics covered |
|---|---|---|
| PLM extension in C# | [`PLMIntegration/PLMExtensionNet/`](../../PLMIntegration/PLMExtensionNet/readme.md) | `IExtensionPLM` over local or network folders: parameters, `Connect`, trees, download, upload |
| PLM extension in Delphi | [`PLMIntegration/PLMExtensionDelphi/`](../../PLMIntegration/PLMExtensionDelphi/project/main/src/TestPLMInterface.pas) | The same interface in Delphi |
| Export project information | [`Project/ExtensionUtilityExportInformationNet/`](../../Project/ExtensionUtilityExportInformationNet/README.md) | `ImportedFromPLM`, `PLMObjectID`, `IPLMApplication.FindObjectByID` |
