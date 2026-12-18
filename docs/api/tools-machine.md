# Tools & Machine — CAMAPI Reference

This document covers the interfaces for working with machining tools, tool assemblies, tool and thread libraries, the feeds and speeds calculator, machines, machine configuration, workpiece setup, and coordinate systems in the ENCY CAM API (.NET helper layer).

**Primary syntax:** .NET helper extension methods (`ComWrapper<T>` pattern, namespace `CAMAPI.DotnetHelper`).
**Direct access:** Raw IDL/COM members are called through `Invoke(x => x.Member)` only where no helper covers them; they are marked as such.

Editing machine kits — `*.mKit` files and the kit of a registered component library (`GetKit`) — has its own page: [machine-kit.md](machine-kit.md).

---

## Table of Contents

1. [ICamApiMachiningTool](#icamapimachiningtool)
2. [ICamApiMachiningToolInfo](#icamapimachiningtoolinfo)
3. [ICamApiMachiningToolOperationsIterator](#icamapimachiningtooloperationsiterator)
4. [ICamApiMachiningToolsList](#icamapimachiningtoolslist)
5. [ICamApiMachiningToolsManager](#icamapimachiningtoolsmanager)
6. [Tool assemblies](#tool-assemblies)
7. [Libraries and thread libraries](#libraries-and-thread-libraries)
8. [Feeds and speeds calculator](#feeds-and-speeds-calculator)
9. [ICamApiMachineInfo](#icamapimachineinfo)
10. [ICamApiMachine](#icamapimachine)
11. [ICamApiMachineEvaluator](#icamapimachineevaluator)
12. [ICamApiMachineConfiguration](#icamapimachineconfiguration)
13. [ICamApiMachinesLibrary](#icamapimachineslibrary)
14. [ICamApiWorkpieceSetup](#icamapiworkpiecesetup)
15. [ICamApiWorkpieceCoordinateSystem](#icamapiworkpiececoordinatesystem)
16. [ICamApiToolConnector / ICamApiWorkpieceConnector](#connectors)

---

## ICamApiMachiningTool

**Namespace:** `CAMAPI.Tools`
**Helper:** `MachiningToolHelper`

Abstract interface of any machining tool. Cast it to a more specific interface depending on the exact tool type (`toolEntityCom.AsInstanceOf<T>()`). Obtained from `ICamApiMachiningToolInfo.ToolEntity`.

| Helper method | Returns | Description |
|---|---|---|
| `ToolName()` | `string` | Name of the tool visible to the user |
| `Notes()` | `string` | User notes for the tool |
| `SetNotes(string value)` | `void` | Replace the user notes |
| `AssemblyItemsJSON()` | `string` | Items of the tool assembly as a JSON string (`GetAssemblyItemsJSON`) |

```csharp
using var toolEntityCom = toolInfoCom.ToolEntity(); // ComWrapper<ICamApiMachiningTool>
string name = toolEntityCom.ToolName();
toolEntityCom.SetNotes("Checked by the tool crib");

// Items of the tool assembly as JSON
string assemblyJson = toolEntityCom.AssemblyItemsJSON();
// { "AssemblyName": "...", "AssemblyItems": [ { "ItemType": "...", "ItemName": "..." } ] }
// ItemType is one of: CuttingItem | ToolItem | AdaptiveItem | AssemblyItem
```

> **Direct access (IDL):** `propertyR (ToolName, string)`, `propertyRW (Notes, string)` and `function GetAssemblyItemsJSON(return(string))` on `ICamApiMachiningTool` (uuid `33B1098F-FA44-4D57-B08F-506E6CA2C5C5`).

---

## ICamApiMachiningToolInfo

**Namespace:** `CAMAPI.ToolsList`
**Helper:** `MachiningToolInfoHelper`

Properties of one tool of the project tools list. Obtained from `toolsListCom.ToolInfo(index)` (`ICamApiMachiningToolsList.ToolInfo[index]`) or, for the tool as an operation uses it, from `iteratorCom.GetCurrentOperationToolInfo()`.

| Helper method | Returns | Writable | Description |
|---|---|---|---|
| `ToolGUID()` | `string` | No | Global unique identifier of the tool |
| `ToolID()` | `string` | No | Identifier of the tool, unique in the list of tools |
| `ToolCaption()` | `string` | No | User-friendly tool caption |
| `ConnectorID()` | `string` | Yes (`SetConnectorID(string)`) | Text identifier of the machine connector that contains the tool |
| `MagazineNumber()` | `int` | No | Number of the magazine that contains the tool |
| `ToolNumber()` | `int` | No | Tool number that identifies the tool inside the CNC controller (T-code) |
| `FirstCorrectorNumber()` | `int` | No | Number of the first tooling point in the correctors table of the CNC controller |
| `ToolType()` | `string` | No | Type of the tool in terms of the CAM system |
| `ToolProperties()` | `ComWrapper<IST_XMLPropPointer>` | No | Properties of the tool; the set depends on the tool type. Save them with `SaveToXMLFile(fileName)` |
| `ToolEntity()` | `ComWrapper<ICamApiMachiningTool>` | No | The machining tool itself; cast it to an interface of the exact tool type |

```csharp
using var toolsListCom = projectCom.ToolsList();

for (int i = 0; i < toolsListCom.Count(); i++)
{
    using var toolInfoCom = toolsListCom.ToolInfo(i);

    Console.WriteLine($"Caption:          {toolInfoCom.ToolCaption()}");
    Console.WriteLine($"Type:             {toolInfoCom.ToolType()}");
    Console.WriteLine($"GUID:             {toolInfoCom.ToolGUID()}");
    Console.WriteLine($"ID:               {toolInfoCom.ToolID()}");
    Console.WriteLine($"Tool number:      {toolInfoCom.ToolNumber()}");
    Console.WriteLine($"First corrector:  {toolInfoCom.FirstCorrectorNumber()}");
    Console.WriteLine($"Connector ID:     {toolInfoCom.ConnectorID()}");
    Console.WriteLine($"Magazine number:  {toolInfoCom.MagazineNumber()}");
}
```

Changing the connector and saving the tool properties:

```csharp
toolInfoCom.SetConnectorID(connectorId);   // text identifier of a machine connector

using var toolPropsCom = toolInfoCom.ToolProperties();
toolPropsCom.SaveToXMLFile(@"C:\Temp\tool.xml");
```

> **Direct access (IDL):** `ICamApiMachiningToolInfo` (uuid `f3dee0e0-89d3-4870-9869-9b31d13a20b1`) in `CAMAPI.ToolsList`.

**Full working example:** [`ProjectToolsList/ExtensionToolsListPopupNet/project/main/ExtensionToolsListPopup.cs`](../../ProjectToolsList/ExtensionToolsListPopupNet/project/main/ExtensionToolsListPopup.cs)

---

## ICamApiMachiningToolOperationsIterator

**Namespace:** `CAMAPI.ToolsList`
**Helper:** `MachiningToolOperationsIteratorHelper`

Iterator over the operations that use a given tool. Obtained from `toolsListCom.GetOperationsUsingTheTool(toolId)`.

| Helper method | Returns | Description |
|---|---|---|
| `Reset()` | `void` | Resets the iterator to the first operation |
| `MoveNext()` | `bool` | Moves to the next operation; returns `false` when there are no more operations |
| `CurrentOperationIsEmpty()` | `bool` | `true` if the current operation is empty (the iterator is exhausted) |
| `GetCurrentOperationID()` | `string` | Unique identifier of the current operation in the project |
| `GetCurrentOperationCaption()` | `string` | Caption of the current operation |
| `GetCurrentOperationToolInfo()` | `ComWrapper<ICamApiMachiningToolInfo>` | Tool info as the current operation uses it |
| `AsEnumerable()` | `IEnumerable<ICamApiMachiningToolInfo>` | Calls `Reset()`, then yields `GetCurrentOperationToolInfo()` of every operation. Yields raw interfaces, not `ComWrapper` — the helper does not release them |

**Usage pattern — classic loop:**

```csharp
using var iterCom = toolsListCom.GetOperationsUsingTheTool(toolId);

iterCom.Reset();
while (!iterCom.CurrentOperationIsEmpty())
{
    Console.WriteLine($"{iterCom.GetCurrentOperationID()}: {iterCom.GetCurrentOperationCaption()}");
    iterCom.MoveNext();
}
```

**Usage pattern — LINQ:**

```csharp
foreach (var toolInfo in iterCom.AsEnumerable())
{
    Console.WriteLine(toolInfo.ToolCaption);
}
```

> **Note:** `Reset()` must be called before the first `CurrentOperationIsEmpty()` check. The iterator starts in an uninitialized state.

> **Direct access (IDL):** `ICamApiMachiningToolOperationsIterator` (uuid `9219593f-65f7-445f-bd57-f17281690479`) in `CAMAPI.ToolsList`.

---

## ICamApiMachiningToolsList

**Namespace:** `CAMAPI.ToolsList`
**Helper:** `MachiningToolsListHelper`

The list of machining tools of a project. Obtained from `projectCom.ToolsList()` (`ICamApiProject.ToolsList`).

| Helper method | Returns | Description |
|---|---|---|
| `Count()` | `int` | Number of tools in the list |
| `ToolInfo(int index)` | `ComWrapper<ICamApiMachiningToolInfo>` | Tool info at the given index (0-based) |
| `IndexOfToolID(string toolId)` | `int` | Index of the tool by its `ToolID` |
| `GetOperationsUsingTheTool(string toolId)` | `ComWrapper<ICamApiMachiningToolOperationsIterator>` | Iterator over the operations that use the tool |

```csharp
using var toolsListCom = projectCom.ToolsList();

int count = toolsListCom.Count();
int idx = toolsListCom.IndexOfToolID(toolId);

using var iterCom = toolsListCom.GetOperationsUsingTheTool(toolId);
```

> **Direct access (IDL):** `ICamApiMachiningToolsList` (uuid `e6bc17b8-4425-4928-9c45-59a6b8bd1c64`) in `CAMAPI.ToolsList`.

---

## ICamApiMachiningToolsManager

**Namespace:** `CAMAPI.Tools`
**Helper:** `MachiningToolsManagerHelper`

Manager over the machining tools of the CAM system: tool libraries and adding their tools to the active project. Obtained from `applicationCom.MachiningToolsManager()` (`ICamApiApplication.MachiningToolsManager`).

| Helper method | Returns | Description |
|---|---|---|
| `OpenExistingLibrary(string libraryPath)` | `void` | Attaches an existing library to the manager, so it is used for searching tools |
| `AddToolToProject(string libraryPath, string toolId)` | `void` | Adds a tool to the active project. `libraryPath` — library the tool is in; `toolId` — unique identifier of the tool in that library |

Both methods throw `Exception` when the underlying `TResultStatus` carries an error.

```csharp
using var managerCom = applicationCom.MachiningToolsManager();

// The example takes the library file from the libraries folder of ENCY
using var pathsCom = SystemExtensionFactory.GetPathsHelper();
string libraryPath = Path.Combine(pathsCom.LibrariesFolder(), "Tools", "Examples", libraryFileName);

// Open a library first (optional if already known to the project)
managerCom.OpenExistingLibrary(libraryPath);

// Add a specific tool by its ID in the library
managerCom.AddToolToProject(libraryPath, toolId);
```

Tools can also come from tool exchange files or a PLM system: `applicationCom.ImportToolsFromFile(fileNames, operationID)` and `applicationCom.ImportToolsFromPLM(extensionTypeId, itemIds, connectionId, operationID)` return the identifiers of the imported tools, and `mainFormCom.ShowToolWindow(toolID)` shows one of them in the tools window — see [application.md](application.md).

**Full working example:** [`Technologist/Operation/OperationToolAddNet/project/main/SelectToolOnClicked.cs`](../../Technologist/Operation/OperationToolAddNet/project/main/SelectToolOnClicked.cs)

> **Direct access (IDL):** `ICamApiMachiningToolsManager` (uuid `1d615fa9-5e39-4275-84e8-1a8ce245946b`) in `CAMAPI.Tools`. The raw `out TResultStatus` parameter must be checked manually when calling without the helper.

---

## Tool assemblies

**Namespace:** `CAMAPI.ToolAssemblies` (IDL `CAMAPI.ToolAssemblies.idl`)
**Helper:** `ToolAssembliesHelper` (one class for all interfaces below)

Component libraries (kits) and the tool assemblies installed in the machine magazines of a project — the *advanced tools mode*. A project in the classic tools mode has no machine tools.

### Entry points

| Helper method | Returns | Description |
|---|---|---|
| `applicationCom.ComponentsFramework()` | `ComWrapper<ICamApiComponentsFramework>` | Component libraries and tool assemblies of the application |
| `applicationCom.CreateNewProjectInToolsMode(bool advancedTools)` | `void` | Closes the current project and creates a new one in the given tools mode, as the classic and advanced items of the tools list menu do (`CreateNewProject` keeps the mode of the current project). Throws when the advanced mode is asked and the machine of the new project has no kit — the project stays classic |
| `projectCom.MachineTools()` | `ComWrapper<ICamApiMachineTools>` | Tools installed in the machine magazines of the project; **null wrapper (`IsNull`) in the classic tools mode**. The object follows the current evaluator of the project (a loaded tool set, a changed machine) |
| `operationCom.AsWithToolAssembly()` | `ComWrapper<ICamApiTechOperationWithToolAssembly>` | The operation seen through its tool assembly; null wrapper when the operation does not support it |

### Threading and status

- Every method of `ICamApiMachineTools` runs **on the main thread of CAM**, and `ICamApiToolMagazine`, `ICamApiMachineToolNode` and `ICamApiToolComponent` read their values anew on each call, on that thread; a call from another thread, or for a component, magazine or node that is gone, ends with `rsError`. The same goes for the methods of `ICamApiComponentLibraryManager`, `ICamApiComponentLibrary.GetComponentsCount` / `GetComponent` / `GetKit` and `ICamApiComponentLibraryInfo.GetEnabled`, marked "main thread of CAM only" in the IDL.
- The helpers throw `Exception` with the status description on `rsError`.
- `InstallTool`, `ChangePosition`, `DeleteTool` and `ImportGTC` of `ICamApiMachineTools` end with `rsSuccess` **and a Description** when the change is made but the views of CAM were not refreshed. The helpers ignore a non-error status; call the raw method through `Invoke` to read that description.

### Enumerations

- `TCamApiComponentLibraryKind`: `cplkLibrary` (0) — library of the library window (personal, supplier, example or system kit) · `cplkMachine` (1) — kit of the machine: magazines and machine blocks · `cplkProject` (2) — kit of the project: components of the installed assemblies.
- `TCamApiToolComponentKind`: `tckMagazine` (0) — magazine of the machine · `tckAdapter` (1) — adapter (holder, chuck, collet, block) · `tckMillTool` (2) — milling tool · `tckTurnTool` (3) — turning tool · `tckUnknownAdapter` (4) — placeholder for a missing adapter · `tckOther` (5) — any other component.

### ICamApiComponentsFramework / ICamApiComponentLibraryManager / ICamApiComponentLibraryInfo

| Interface | Helper method / raw member | Returns | Description |
|---|---|---|---|
| `ICamApiComponentsFramework` | `LibraryManager()` | `ComWrapper<ICamApiComponentLibraryManager>` | Registry of component libraries |
| | `CreateLibrary(string path)` | `ComWrapper<ICamApiComponentLibrary>` | Creates an empty personal library at `path` (`*.mKit`), registers it enabled and returns it loaded. The path must not exist |
| `ICamApiComponentLibraryManager` | `Libraries()` | `IEnumerable<ComWrapper<ICamApiComponentLibraryInfo>>` | Registered libraries, without loading them (`GetCount` + `GetItem`). Every call reads the registry as it is now |
| | `IndexOfPath(string path)` | `int` | Index of the library with the given file path; `-1` when it is not registered |
| `ICamApiComponentLibraryInfo` | raw `Name`, `Path` | `string` | Name as in the library window; path of the library file (`*.mKit`) |
| | `IsComponentLibraryEnabled()` | `bool` | The library takes part in tool search and assembly building (`GetEnabled`) |
| | `SetComponentLibraryEnabled(bool enabled)` | `void` | Turns the library on or off, as the check box of the library window (`SetEnabled`) |
| | `Open()` | `ComWrapper<ICamApiComponentLibrary>` | Loads the library on first access |

### ICamApiComponentLibrary

A loaded component library (kit).

| Helper method / raw member | Returns | Description |
|---|---|---|
| raw `Name`, `Path` | `string` | Name as in the library window; path of the library file (`*.mKit`), which identifies the library |
| raw `Kind` | `TCamApiComponentLibraryKind` | Kind of the library |
| raw `IsReadOnly` | `bool` | The library cannot be changed. The machine kit can be changed: `ImportGTC` writes the machine file, and every project of the machine sees the change |
| `Components()` | `IEnumerable<ComWrapper<ICamApiToolComponent>>` | Components of the library (`GetComponentsCount` + `GetComponent`) |
| `ImportGTC(string fileName)` | `IReadOnlyList<ComWrapper<ICamApiToolComponent>>` | Imports a GTC package (`*.zip`) into the library and saves the library file. Returns the components of the package that the library now holds |
| `GetKit()` | `ComWrapper<ICamApiMachineKit>` | The kit of the library for editing its components and connections with the `ICamApiMachineKit` API ([machine-kit.md](machine-kit.md)): the session the library window and the tool search use, so they see every change at once. Read-only when the library is. Not available for the machine kit (`ICamApiMachineTools.GetMachineKit`, helper `MachineKit()`). Its `Close`, and releasing it without `Close`, save the library |

### ICamApiToolComponent

A component of a library: a tool, an adapter, a magazine. `ICamApiToolComponentList` (raw `Count`, `Item[index]`) is a list of components fixed when the list is made; the helpers turn it into `IReadOnlyList<ComWrapper<ICamApiToolComponent>>`.

| Helper method / raw member | Returns | Description |
|---|---|---|
| raw `ID` | `string` | Identifier of the component, unique inside its library |
| raw `LibraryPath` | `string` | Path of the library that holds the component |
| `ComponentCaption()` | `string` | Evaluated name of the component (`GetCaption`) |
| `ComponentKind()` | `TCamApiToolComponentKind` | Kind of the component (`GetKind`) |
| `ComponentToolType()` | `string` | Tool type tag, for example `'Drill'`, `'EndMill'`, `'External'`; empty for components that are not tools (`GetToolType`) |
| `ComponentDiameter()` | `double` | Cutting diameter, mm; 0 when the component has no diameter (`GetDiameter`) |
| `ComponentWorkingLength()` | `double` | Working length, mm; 0 when the component has no working length (`GetWorkingLength`) |
| `ComponentPlugCode()` | `string` | Code of the plug connection (CCMS) (`GetPlugCode`) |
| `ComponentParameters()` | `IReadOnlyList<string>` | Keys of the numeric parameters of the component — the same keys as the MachineKit file API uses ([machine-kit.md](machine-kit.md)) (`GetParameters`) |
| `ComponentParameter(string key)` | `double` | Value of the numeric parameter as the kit stores it, units are not converted. Throws on an unknown key (`GetParameter`) |
| `ComponentOverhang()` | `double` | Own overhang of the mill, mm, as the simulation of CAM takes it — not the overhang from the holder face set at the node; 0 when the component is not a mill (`GetOverhang`) |

### ICamApiMachineTools

Tools installed in the machine magazines of a project. Obtained from `projectCom.MachineTools()`.

| Helper method | Returns | Description |
|---|---|---|
| `MachineKit()` | `ComWrapper<ICamApiComponentLibrary>` | Kit of the machine; null wrapper when the machine has no kit. Its components can be installed like the components of any library |
| `Magazines()` | `IEnumerable<ComWrapper<ICamApiToolMagazine>>` | Magazines (`GetMagazinesCount` + `GetMagazine`) |
| `InstallTool(toolCom, string magazineName = "", int position = -1, IEnumerable<string>? preferredAdapters = null, IEnumerable<string>? preferredLibraries = null, bool allowUnknownAdapter = false)` | `int` | Builds an assembly for the tool component and installs it; returns the node of the installed tool (see below) |
| `ChangePosition(int toolNodeID, int position)` | `void` | Moves the assembly of the tool to another position of its magazine, as the position field of the assembly window: an occupied position takes it next to the assembly standing there (no swap). Correctors of the moved tools and of their operations are reset to Auto |
| `DeleteTool(int toolNodeID)` | `void` | Deletes the assembly of the tool, as the delete command of the Equipment tree: the branch up to an adapter with several sockets or the magazine. Operations of the deleted tools are left without a tool |
| `ToolOperations(int toolNodeID)` | `IReadOnlyList<string>` | Identifiers of the operations (`ICamApiTechOperation.Id`) that use the tool node (`GetToolOperations`) |
| `FindTools(string toolType = "", double diameterMin = 0, double diameterMax = 0, string nameContains = "")` | `IReadOnlyList<ComWrapper<ICamApiToolComponent>>` | Tools of the machine kit and of the enabled libraries. `toolType` — part of the tool type tag (`""` — any); diameter bounds in mm (0 — no bound); `nameContains` — part of the name (`""` — any) |
| `ImportGTC(string packagePath, string libraryPath = "", string magazineName = "")` | `ComWrapper<ICamApiGTCImportResult>` | Imports a GTC package into a new library and installs every tool of the package (see below) |

**`InstallTool` parameters.** `magazineName` empty — the first magazine in machine order where the tool fits and a position is free (with preferences — the magazine with the best variant). `position` `-1` — the first free position; an explicit occupied position takes the tool into a free socket of the block standing there, otherwise the assembly is installed next to the one in the position. `preferredAdapters` — names of adapters adjacent to the magazine; `preferredLibraries` — paths of libraries whose adapters are preferred; without a match the shortest assembly is installed. `allowUnknownAdapter` — install through an unknown adapter when no real chain exists.

**`ImportGTC` of the machine tools.** The package (`*.zip`) goes into a new library and every tool of it is installed as `InstallTool` does, with that library preferred: adapters of the package go first. `libraryPath` — path of the new library (`*.mKit`); empty — next to the package, named after it without the `-gtc` suffix (a free name is taken). `magazineName` — as in `InstallTool`. A tool that cannot be installed does not stop the others; its error is in the result. A package that cannot be read or has no components ends with an error and leaves no library.

### ICamApiToolMagazine / ICamApiMachineToolNode / ICamApiGTCImportResult

| Interface | Helper method / raw member | Returns | Description |
|---|---|---|---|
| `ICamApiToolMagazine` | `ToolMagazineName()` | `string` | Name of the magazine — identifier of the machine schema node (`GetName`) |
| | `ToolMagazineCaption()` | `string` | Caption of the magazine (`GetCaption`) |
| | `IsUnlimited()` | `bool` | A magazine without fixed positions: any position from 1 is valid (`GetIsUnlimited`) |
| | `FirstFreePosition()` | `int` | First free position; `-1` when the magazine is full (`GetFirstFreePosition`) |
| | `Tools()` | `IEnumerable<ComWrapper<ICamApiMachineToolNode>>` | Installed tools in the order of positions (`GetToolsCount` + `GetTool`) |
| `ICamApiMachineToolNode` | raw `NodeID` | `int` | Node of the tool; operations store it as their tool |
| | `ToolNodeCaption()` | `string` | Evaluated name of the tool component (`GetCaption`) |
| | `ToolNodeMagazineName()` | `string` | Name of the magazine of the tool (`GetMagazineName`) |
| | `ToolNodePosition()` | `int` | Position of the assembly in the magazine (`GetPosition`) |
| | `ToolNodeComponent()` | `ComWrapper<ICamApiToolComponent>` | Component of the tool in the project kit (`GetComponent`) |
| | `Adapters()` | `IReadOnlyList<string>` | Captions of the adapters of the assembly, from the tool to the magazine (`GetAdapters`) |
| `ICamApiGTCImportResult` | `ComponentsLibrary()` | `ComWrapper<ICamApiComponentLibrary>` | Library created for the package |
| | `Components()` | `IReadOnlyList<ComWrapper<ICamApiToolComponent>>` | Components of the package that the library holds |
| | `Tools()` | `IEnumerable<ComWrapper<ICamApiMachineToolNode>>` | Installed tools in the order of the package (`ToolsCount` + `Tool[index]`) |
| | `InstallErrors()` | `IReadOnlyList<string>` | Tools of the package that were not installed, one line per tool: caption and reason (`GetInstallErrors`) |

The import result is fixed when the import ends.

### ICamApiTechOperationWithToolAssembly

Tool assembly of a technological operation, queried from `ICamApiTechOperation` with `operationCom.AsWithToolAssembly()`.

| Helper method / raw member | Returns | Description |
|---|---|---|
| raw `ToolNodeID` | `int` | Node of the tool of the operation in the machine tools; `-1` when the operation has no tool |
| `SetTool(int toolNodeID)` | `void` | Binds the operation to an installed tool node; correctors are reset to Auto |
| `InstallTool(toolCom, IEnumerable<string>? preferredAdapters = null, IEnumerable<string>? preferredLibraries = null, bool allowUnknownAdapter = false)` | `int` | Builds an assembly for the tool and puts it in place of the assembly of the operation (as Replace in the assembly window); the operations of the old tool move to the new one. An operation without a tool gets the assembly in the first free position. Returns the node of the installed tool |
| `ClearTool()` | `void` | Clears the tool of the operation; the assembly stays in the magazine |

### Wrapper lifetime

`Libraries()`, `Components()` of a library, `Magazines()` and `Tools()` are lazy enumerations that create a **new wrapper for every item and never dispose it** — dispose each one yourself. The lists returned by `FindTools`, `ImportGTC` and `Components()` of an import result hold wrappers you own as well. (The `Enumerate*` helpers of the machines library and the libraries below behave the other way round: they dispose each wrapper on the next step.)

### Example — find a tool and install it for an operation

```csharp
using var machineToolsCom = projectCom.MachineTools();
if (machineToolsCom.IsNull)
    throw new InvalidOperationException("The project is in the classic tools mode");

using var operationToolCom = operationCom.AsWithToolAssembly();
if (operationToolCom.IsNull)
    throw new InvalidOperationException("The operation has no tool assembly");

// tools D10 of the machine kit and of the enabled libraries
var found = machineToolsCom.FindTools(diameterMin: 9.9, diameterMax: 10.1);
try
{
    var millCom = found.FirstOrDefault(c => c.ComponentKind() == TCamApiToolComponentKind.tckMillTool);
    if (millCom != null)
    {
        int nodeId = operationToolCom.InstallTool(millCom, allowUnknownAdapter: true);
        Console.WriteLine($"{millCom.ComponentCaption()} installed as node {nodeId}, " +
                          $"operation tool node {operationToolCom.Invoke(op => op.ToolNodeID)}");
    }
}
finally
{
    foreach (var componentCom in found)
        componentCom.Dispose();
}
```

### Example — list magazines and installed tools

```csharp
foreach (var magazineCom in machineToolsCom.Magazines())
{
    using (magazineCom)
    {
        Console.WriteLine($"{magazineCom.ToolMagazineCaption()}, first free position {magazineCom.FirstFreePosition()}");
        foreach (var toolNodeCom in magazineCom.Tools())
        {
            using (toolNodeCom)
            {
                int nodeId = toolNodeCom.Invoke(t => t.NodeID);
                Console.WriteLine($"  #{toolNodeCom.ToolNodePosition()} {toolNodeCom.ToolNodeCaption()} " +
                                  $"via {string.Join(" > ", toolNodeCom.Adapters())}");
                foreach (var operationId in machineToolsCom.ToolOperations(nodeId))
                    Console.WriteLine($"    used by operation {operationId}");
            }
        }
    }
}
```

**Full working example:** [`ToolAssemblies/LibraryToolForOperationNet/project/main/LibraryToolForOperation.cs`](../../ToolAssemblies/LibraryToolForOperationNet/project/main/LibraryToolForOperation.cs) — an item of the operation popup menu that finds tools D10 in the machine kit and the enabled libraries with `FindTools`, reports `LibraryPath`, `ComponentOverhang()` and every `ComponentParameters()` key with its `ComponentParameter(key)`, installs the first mill for the operation with `InstallTool(millCom, allowUnknownAdapter: true)` and reports `ToolNodeID` before and after.

> **Direct access (IDL):** `ICamApiComponentsFramework` (uuid `1eeb033b-20d1-45c0-a1e6-7aa01e7e0270`), `ICamApiComponentLibraryManager` (`e8f0b76d-dcea-486b-b3cf-eade60bf63a3`), `ICamApiComponentLibraryInfo` (`ba8fb325-0adb-4727-85b1-e6b1a6d3f3f8`), `ICamApiComponentLibrary` (`f68c58d7-e6e3-4bf5-8cd7-825f79dc60ef`), `ICamApiToolComponentList` (`f79d0bf4-d802-43d9-a4ab-a155e15443d9`), `ICamApiToolComponent` (`f9d5a590-8687-4ed1-9019-e03f230bcf1c`), `ICamApiMachineTools` (`32f5805b-2aca-4d6a-ba9e-1d0be1ee4521`), `ICamApiToolMagazine` (`0fcd6150-8bbb-4999-8c1b-dd0bde82f445`), `ICamApiMachineToolNode` (`2b6b989d-cdd4-4aa3-80aa-564cb41a541b`), `ICamApiGTCImportResult` (`36d08ede-27f3-4a8b-955a-e62d672f845d`), `ICamApiTechOperationWithToolAssembly` (`7b8a6444-b282-4703-a42e-93ebae49bb0c`) in `CAMAPI.ToolAssemblies`. All their methods except `ICamApiGTCImportResult.GetInstallErrors` (properties aside) have an `out TResultStatus` parameter that must be checked without the helper.

---

## Libraries and thread libraries

**Namespace:** `CAMAPI.Libraries` (IDL `CAMAPI.Libraries.idl`)
**Helpers:** `LibrariesHelper`, `LibraryHelper`, `ThreadLibraryHelper`, `ThreadHelper`

The lists of libraries of CAM — tool, thread and auxiliary libraries — and the rows of thread libraries. Lengths are in project units, angles in degrees.

`ICamApiLibraries` is the singleton extension `"Extension.Helper.Libraries"`: get it with `LibrariesHelper.GetSingleton()`.

| Interface | Helper method | Returns | Description |
|---|---|---|---|
| `ICamApiLibraries` | `LibrariesHelper.GetSingleton()` | `ComWrapper<ICamApiLibraries>` | Libraries of CAM: one object per CAM over the lists of all kinds |
| | `EnumerateLibraries(TCamApiLibraryKind kind)` | `IEnumerable<ComWrapper<ICamApiLibrary>>` | Libraries of the list of the kind: the libraries of the folder of the kind and the libraries the user added from other folders (`GetLibraries` + `ICamApiLibraryIterator`). Throws on error |
| `ICamApiLibrary` | `Kind()` | `TCamApiLibraryKind` | The list of libraries it belongs to |
| | `FileName()` | `string` | Full path of the library file |
| | `Name()` | `string` | Name of the library as the library window shows it |
| | `IsReadOnly()` | `bool` | Supplied with CAM (an example or a supplier library) and not edited by the user |
| | `IsCurrent()` | `bool` | The current library of its kind: the one the library window opens |
| | `AsThreadLibrary()` | `ComWrapper<ICamApiThreadLibrary>` | The library as a thread library; null wrapper (`IsNull`) for a library of another kind |
| `ICamApiThreadLibrary` | `EnumerateThreads()` | `IEnumerable<ComWrapper<ICamApiThread>>` | Threads of the library in the order of the file (`GetThreads` + `ICamApiThreadIterator`). Throws on error |

Rows of a kind are read through the interface of the kind; only thread libraries have one (`ICamApiThreadLibrary`).

**What `GetThreads` sees.** CAM reads the file on the first request and keeps the library in memory: the threads include the edits of the thread library window that are not saved yet, and a change of the file made outside CAM is not seen while the library stays loaded. It fails when a thread has a type or an orientation this interface does not know.

**Wrapper lifetime.** `EnumerateLibraries` and `EnumerateThreads` dispose each wrapper on the next step of the enumeration: use it inside the loop; a wrapper kept after it (`ToList()`) holds a released object.

### ICamApiThread

One row of the table of a thread library, read when the threads of the library were requested.

| Helper method | Returns | Description |
|---|---|---|
| `Name()` | `string` | Designation of the thread, for example `M24x2` or `1/4-20 UNC` |
| `ThreadType()` | `TCamApiThreadType` | Type of the thread |
| `NominalDiameter()` | `double` | Nominal diameter |
| `OuterDiameter()` | `double` | Outer diameter of the thread profile |
| `InnerDiameter()` | `double` | Inner diameter of the thread profile |
| `PitchKind()` | `TCamApiThreadPitchKind` | How the library gives the pitch: as a length or as threads per inch |
| `Pitch()` | `double` | Pitch of one start as a length, also for a pitch given as threads per inch |
| `ThreadsPerInch()` | `double` | Threads per inch; 0 when the library gives the pitch as a length |
| `StartCount()` | `int` | Number of starts |
| `ProfileAngle()` | `double` | Profile angle; 0 when the library leaves it to the thread type |
| `InclinationAngle()` | `double` | Angle between the normal to the thread axis and one flank of the profile; half the profile angle for a symmetric profile |
| `TaperAngle()` | `double` | Taper angle; 0 for a parallel thread |
| `Orientation()` | `TCamApiThreadOrientation` | Side of a part the thread is cut on |
| `HoleDiameter()` | `double` | Diameter of the hole for the thread; 0 when the library does not give it |

### Enumerations

- `TCamApiLibraryKind`: `clkTools` (0) — tool libraries · `clkThreads` (1) — thread libraries · `clkAuxiliary` (2) — auxiliary libraries: materials of the workpiece.
- `TCamApiThreadType`: `cttSpecial` (0) — the profile is given by the angles of the thread · `cttMetric` (1) · `cttParallelPipe` (2) · `cttTrapezoidal` (3) · `cttButtress` (4) · `cttRound` (5) · `cttTaperPipe` (6) · `cttInternalTaperPipe` (7) · `cttInternalParallelPipe` (8) · `cttTaperInch` (9) · `cttUnified` (10) — unified inch thread: UNC, UNF, UNEF.
- `TCamApiThreadOrientation`: `ctoExternal` (0) · `ctoInternal` (1) · `ctoFace` (2).
- `TCamApiThreadPitchKind`: `ctpkLength` (0) — pitch is a length · `ctpkThreadsPerInch` (1) — pitch is a number of threads per inch.

```csharp
using var librariesCom = LibrariesHelper.GetSingleton();

foreach (var libraryCom in librariesCom.EnumerateLibraries(TCamApiLibraryKind.clkThreads))
{
    Console.WriteLine($"{libraryCom.Name()}{(libraryCom.IsCurrent() ? " (current)" : "")}: {libraryCom.FileName()}");

    using var threadLibraryCom = libraryCom.AsThreadLibrary();
    if (threadLibraryCom.IsNull)
        continue;

    foreach (var threadCom in threadLibraryCom.EnumerateThreads())
        Console.WriteLine($"  {threadCom.Name()}: D={threadCom.NominalDiameter()}, P={threadCom.Pitch()}, " +
                          $"{threadCom.ThreadType()}, {threadCom.Orientation()}");
}
```

> **Direct access (IDL):** `ICamApiLibraries` (uuid `499e8364-296a-49a0-a615-5d0e8f257cdf`), `ICamApiLibrary` (`20352152-d7b3-473b-94ee-158ecc34132b`), `ICamApiLibraryIterator` (`803a7dbf-2370-41a3-b954-d19cec24c59e`), `ICamApiThreadLibrary` (`62591281-248c-4e97-8de5-8d5c18aeffc2`), `ICamApiThreadIterator` (`3c3dccba-3d49-41b2-938e-78ab1deeef62`), `ICamApiThread` (`5f259e8f-4109-4536-8e01-4b2c6229055c`) in `CAMAPI.Libraries`. The iterators have `Next()` (returns `false` when there are no more), `Current()` (nil when the list is empty) and `Reset()`; `GetLibraries` and `GetThreads` have an `out TResultStatus` parameter.

---

## Feeds and speeds calculator

**Namespaces:** `CAMAPI.CuttingControlInt`, `CAMAPI.CuttingLibraryInt` (IDL `CAMAPI.CuttingControlInt.idl`, `CAMAPI.CuttingLibraryInt.idl`)
**Helpers:** `ToolCuttingControlHelper`, `ToolCuttingDialogHelper`, `ToolCuttingLibLocalServerHelper`

The feeds and speeds calculator of CAM: its library and its window. `ICAMAPI_ToolCuttingControl` is the singleton extension `"Extension.Helper.ToolCutting"`: get it with `ToolCuttingControlHelper.GetSingleton()` — one per CAM, with the active library of the user.

### ICAMAPI_ToolCuttingControl

| Helper method | Returns | Description |
|---|---|---|
| `ToolCuttingControlHelper.GetSingleton()` | `ComWrapper<ICAMAPI_ToolCuttingControl>` | The calculator of CAM |
| `ToolCuttingLibLocalServer()` | `ComWrapper<ICAMAPI_ToolCuttingLibLocalServer>` | Library of the calculator: lists of materials and cut methods, the calculation without the window |
| `CreateToolCuttingForm(string toolName, double toolDiameter, double toolLength, ICAMAPI_ToolCuttingDialogOnApply onApply)` | `ComWrapper<ICAMAPI_ToolCuttingDialog>` | Creates the calculator window for a tool; `onApply` receives the values the user applies. Show it with `ShowForm` or `ShowFormNonModal`; a window that was never shown is freed together with the returned object |
| `ShowWorkpieceMaterialWindow(ICAMAPI_WorkpieceMaterialDialogOnApply onApply)` | `void` | Shows the window of workpiece materials; `onApply` receives the chosen material |

### ICAMAPI_ToolCuttingDialog — the calculator window

Calls on a window that is already closed throw.

| Helper method / raw member | Returns | Description |
|---|---|---|
| `ShowForm()` | `void` | Shows the window modally and returns after the user closes it. The closed window is freed |
| `ShowFormNonModal()` | `void` | Shows the window non-modally and returns at once. The window is freed when the user closes it |
| `DestroyForm()` | `void` | Closes and frees the window |
| `ToolDiameter()` / `SetToolDiameter(double)` | `double` | Diameter of the tool in the window, mm |
| `Flutes()` / `SetFlutes(int)` | `int` | Number of flutes of the tool in the window |
| `ToolMatTypeCode()` / `SetToolMatTypeCode(string)` | `string` | ISO code of the tool material in the window, for example `HC` |
| `IsMillOp()` / `SetIsMillOp(bool)` | `bool` | The window calculates a milling operation |
| raw `ToolLength`, `ToolName`, `WorkpieceMat`, `WorkpieceMatInd`, `ConstructionCode`, `CutMethodCode`, `OnFeedSpeedApply`, `ToolCuttingLibLocalServer` (all R/W) | — | Other fields of the window; no helper wrappers |

### Callbacks you implement

| Interface | Method | Called with |
|---|---|---|
| `ICAMAPI_ToolCuttingDialogOnApply` | `OnApply(TFeedSpeedTypes FeedSpeedType, double Value, bool IsSetCurrent)` | A value the user applies in the calculator window |
| | `OnToolParamsApply(string WorkpieceMat, int WorkpieceMatInd, double Diameter, double OverallLength, string ToolMatTypeCode, string ConstructionCode, int Flutes, string CutMethodCode)` | The tool parameters the user applies |
| `ICAMAPI_WorkpieceMaterialDialogOnApply` | `OnApply(int MaterialIndex)` | The material chosen in the window of workpiece materials |

`TFeedSpeedTypes`: `tfstSpindleSpeed` (0) · `tfstCuttingSpeed` (1) · `tfstFeedrate` (2) · `tfstFeedPerRev` (3) · `tfstFeedPerTooth` (4).

`ICAMAPI_WorkpieceMaterialDialog` (R/W `ToolCuttingLibLocalServer`, R/W `OnApply`) is declared in `CAMAPI.CuttingControlInt` as well; no member of these libraries returns it — the window of workpiece materials is shown with `ShowWorkpieceMaterialWindow`.

```csharp
using var calculatorCom = ToolCuttingControlHelper.GetSingleton();
using var dialogCom = calculatorCom.CreateToolCuttingForm("D10 end mill", 10, 50, new FeedSpeedReceiver());
dialogCom.SetFlutes(4);
dialogCom.ShowForm();   // modal: returns after the user closes the window

class FeedSpeedReceiver : ICAMAPI_ToolCuttingDialogOnApply
{
    public void OnApply(TFeedSpeedTypes feedSpeedType, double value, bool isSetCurrent)
        => Console.WriteLine($"{feedSpeedType} = {value}");

    public void OnToolParamsApply(string workpieceMat, int workpieceMatInd, double diameter, double overallLength,
        string toolMatTypeCode, string constructionCode, int flutes, string cutMethodCode)
    {
    }
}
```

### ICAMAPI_ToolCuttingLibLocalServer — the calculator library

**Lists are indexed from 1, and the calculation takes the IDs of the items, not their indices.** Note that some helper names differ from the raw ones: `GetWorkpieceMaterialId` wraps `GetWorkpieceMaterialID`, `GetToolMaterialId` wraps `GetToolMaterialID`, `GetCutMethodId` wraps `GetCutMethodsID`, `GetCutMethodName` wraps `GetCutMethodsName`.

| Helper method | Returns | Description |
|---|---|---|
| `WorkpieceMaterialCount()` | `int` | Number of workpiece materials in the list, categories included |
| `GetWorkpieceMaterialId(int index)` | `int` | ID of the workpiece material at `index` (from 1) |
| `GetWorkpieceMaterialName(int index)` | `string` | Name of the workpiece material at `index` |
| `GetIsWorkpieceMaterialCategory(int index)` | `bool` | The row at `index` is a category of materials, not a material |
| `ToolMaterialCount()` | `int` | Number of tool materials in the list |
| `GetToolMaterialId(int index)` | `int` | ID of the tool material at `index` (from 1) |
| `GetToolMaterialCode(int index)` | `string` | ISO code of the tool material, for example `HC` for coated carbide |
| `GetToolMaterialName(int index)` | `string` | Name of the tool material |
| `CutMethodsCount()` | `int` | Number of cut methods in the list |
| `GetCutMethodId(int index)` | `int` | ID of the cut method at `index` (from 1) |
| `GetCutMethodName(int index)` | `string` | Name of the cut method |
| `GetMillFeedSpeed(int cutMethodId, int workpieceMaterialId, int toolMaterialId, string gradeId, double diameter, double length, int construction, double depth, double step, out double feed, out double cuttingSpeed)` | `bool` | The calculation of the calculator window without the window (see below) |

**`GetMillFeedSpeed`.** Input: IDs of the cut method, of the workpiece material and of the tool material; the grade (`GetGradeGUID`, empty — any); diameter and length of the tool; construction (0 any, 1 solid, 2 indexable); depth `ap` and step `ae` in mm; the coolant is any. Output: `cuttingSpeed` — cutting speed Vc in m/min; `feed` — feed per tooth fz in mm for milling, feed per revolution in mm for drilling and turning cut methods. `false` — the library has no data for the input. The window derives the spindle speed and feedrate of a mill as `n = Vc * 1000 / (pi * D)` and `F = fz * Z * n`. The raw method names its first inputs `CutMethodInd`, `WorkMatInd`, `ToolMatType`, but takes IDs as well.

```csharp
using var calculatorCom = ToolCuttingControlHelper.GetSingleton();
using var libraryCom = calculatorCom.ToolCuttingLibLocalServer();

int cutMethodId = libraryCom.GetCutMethodId(1);        // lists are indexed from 1
int toolMaterialId = libraryCom.GetToolMaterialId(1);
int workpieceMaterialId = 0;
for (int i = 1; i <= libraryCom.WorkpieceMaterialCount(); i++)
{
    if (libraryCom.GetIsWorkpieceMaterialCategory(i))
        continue;                                       // a category row, not a material
    workpieceMaterialId = libraryCom.GetWorkpieceMaterialId(i);
    break;
}

double diameter = 10;
int flutes = 4;
if (libraryCom.GetMillFeedSpeed(cutMethodId, workpieceMaterialId, toolMaterialId, "", diameter, 50, 0, 2, 5,
        out double feedPerTooth, out double cuttingSpeed))
{
    double spindleSpeed = cuttingSpeed * 1000 / (Math.PI * diameter);   // n = Vc * 1000 / (pi * D)
    double feedrate = feedPerTooth * flutes * spindleSpeed;             // F = fz * Z * n
    Console.WriteLine($"Vc={cuttingSpeed} m/min, fz={feedPerTooth} mm, n={spindleSpeed:0}, F={feedrate:0}");
}
```

**Raw members without helpers** (call through `Invoke`; the IDL gives no further description):

| Group | Members |
|---|---|
| Library files | `GetCurrentPropFile()`, `LoadUserLibs(FilePath)`, `CreateUserLibrary(FilePath)`, `DeleteLibrary(FilePath)`, `LoadRootLibrary()`, `LoadLibraries()`, `UpdateAll()`, R/W `SelectedLib` (`ICAMAPI_LibInfo`), R/W `LibsInfoList` (`ICAMAPI_LibInfoArray`) |
| Workpiece materials | `UpdateWorkpieceMaterials(ISOGroup)`, `UpdateWorkpieceMaterialsTables()`, `GetWorkpieceMaterialCategoryID(ind)`, `GetWorkpieceMaterialHardnessHB(ind)`, `GetWorkpieceMaterialHardnessHRc(ind)`, `GetWorkpieceMaterialHardnessHV(ind)`, `GetWorkpieceMaterialHardness(ind, out name)`, `GetWorkpieceMaterialISOName(ind)`, `GetWorkpieceMaterialISOGroupType(ind)`, `GetWorkpieceMaterialIsoSubgroupInd(ind)`, `GetISOMatName(ISOGroup)`, `GetISOGroupTypeByName(ISOName)` |
| ISO subgroups | `ISOSubgroupCount()`, `IsISOSubgroupInISO(ind, ISO)`, `GetISOSubgroupID(ind)`, `GetISOSubgroupName(ind)` |
| Tool materials | `UpdateToolMaterials()`, `UpdateToolMaterialCategories()`, `GetToolMaterialCategory(ind)`, `GetToolMaterials()` (`ICAMAPI_ToolMaterialInfoArray`) |
| Brands and grades | `UpdateBrands()`, `BrandCount()`, `GetBrandID(ind)`, `GetBrandName(ind)`, `UpdateGrades()`, `GradeCount()`, `GetGradeGUID(ind)`, `GetGradeName(ind)`, `GetGradeNameByBrand(Ind, BrandFilterInd, out Name)`, `GetCoatingMethodByGrade(GradeInd)`, `GetCoatingByGrade(GradeInd)`, `GetToolMaterialByGrade(GradeInd)`, `GetBrandByGrade(GradeInd)` |
| Coatings and coolants | `UpdateCoatingMethods()`, `CoatingMethodCount()`, `GetCoatingMethodID(ind)`, `GetCoatingMethodName(ind)`, `UpdateCoatings()`, `CoatingCount()`, `GetCoatingID(ind)`, `GetCoatingName(ind)`, `UpdateCoolants()`, `CoolantCount()`, `GetCoolantID(ind)`, `GetCoolantName(ind)` |
| Tool material summary | `UpdateToolMatSummary()`, `ToolMatSummaryCount()`, `GetToolMatSummaryGUID(ind)`, `GetToolMatSummary_MatID(ind)`, `GetToolMatSummaryName(ind)`, `GetToolMatSummaryAppRange(ind)`, `GetToolMatSummaryCoatingMethodID(ind)`, `GetToolMatSummaryCoatingID(ind)` |
| Cut methods | `UpdateCutMethodsCategories()`, `CutMethodsCategoryCount()`, `GetCutMethodsCategoryID(ind)`, `GetCutMethodsCategoryName(ind)`, `UpdateCutMethods()`, `GetCategoryNameOfCutMethod(CutMethodInd)`, `GetCutMethods()` (`ICAMAPI_CutMethodsInfoArray`) |
| Machining data | `UpdateMillMachiningDatas()`, `MillMachiningDatasCount()`, `GetMillMachiningDataValues(ind, out ID, out CutMethod, out WorkMaterial, out GradeGUID, out Coolant, out Diameter, out Length, out Construction, out Depth, out Step, out Speed, out Feed)` |

`TMatISOGroupTypes`: `tmigAll` (0) · `tmigP` (1) · `tmigM` (2) · `tmigK` (3) · `tmigN` (4) · `tmigS` (5) · `tmigH` (6) · `tmigO` (7).

Data holders of `CAMAPI.CuttingLibraryInt`: `ICAMAPI_LibInfo` (`Name`, `Path`, `ID`, `Ind`, `isLibDefault`), `ICAMAPI_ToolMaterialInfo` (`ID`, `CategoryID`, `Code`, `Name`), `ICAMAPI_CutMethodsInfo` (`ID`, `CategoryID`, `Name`); their array interfaces `ICAMAPI_LibInfoArray`, `ICAMAPI_ToolMaterialInfoArray`, `ICAMAPI_CutMethodsInfoArray` have `Count`, default indexed `Value[i]`, `Clear()` and `Add(item)`.

---

## ICamApiMachineInfo

**Namespace:** `CAMAPI.Machine`
**Helper:** `MachineInfoHelper`

Global information about a machine of the CAM system. Obtained from `projectCom.MachineInformation()` (`ICamApiProject.MachineInformation`, the machine of the project) and from the [machines library](#icamapimachineslibrary). Pass it to `applicationCom.SetActiveProjectMachine(machineInfoCom)` to set the machine of the active project.

| Helper method | Returns | Description |
|---|---|---|
| `SchemaFilePath()` | `string` | Path to the machine schema file |
| `XMLNodeName()` | `string` | ID of the machine's root XML node inside the schema file |
| `GUID()` | `string` | Global identifier (GUID) of the machine schema |
| `MachineCaption()` | `string` | User-friendly machine name |
| `MachineTypeName()` | `string` | Identifier of the machine in the XML |

```csharp
using var machineInfoCom = projectCom.MachineInformation();

Console.WriteLine($"Machine:  {machineInfoCom.MachineCaption()}");
Console.WriteLine($"GUID:     {machineInfoCom.GUID()}");
Console.WriteLine($"File:     {machineInfoCom.SchemaFilePath()}");
Console.WriteLine($"XML node: {machineInfoCom.XMLNodeName()}");
Console.WriteLine($"Type:     {machineInfoCom.MachineTypeName()}");
```

**Full working example:** [`ProjectMachine/ExtensionUtilityProjectMachineInfoNet/project/main/ExtensionProjectMachineInfo.cs`](../../ProjectMachine/ExtensionUtilityProjectMachineInfoNet/project/main/ExtensionProjectMachineInfo.cs)

> **Direct access (IDL):** `ICamApiMachineInfo` (uuid `7367e163-74b9-4715-b03e-dbad8d171a88`) in `CAMAPI.Machine`.

---

## ICamApiMachine

**Namespace:** `CAMAPI.Machine`
**Helper:** `MachineHelper`

A machine instance with access to its XML properties, connectors, and kinematic evaluation. Obtained from `projectCom.Machine()` (`ICamApiProject.Machine`); `operationCom.Machine()`, `setupStageCom.Machine()` and `partStageCom.Machine()` give the machine instance of an operation, a setup stage and a part stage.

| Helper method | Returns | Description |
|---|---|---|
| `XMLNodeName()` | `string` | ID of the machine's root XML node inside the schema file |
| `GUID()` | `string` | Global identifier (GUID) of the machine schema |
| `MachineCaption()` | `string` | User-friendly machine name |
| `XMLProp()` | `ComWrapper<IST_XMLPropPointer>` | Full XML property tree of the machine (read/write) |
| `CreateEvaluator()` | `ComWrapper<ICamApiMachineEvaluator>` | Creates an instance of the machine evaluator |
| `WorkpieceConnectorsCount()` | `int` | Number of workpiece connectors |
| `WorkpieceConnector(int index)` | `ComWrapper<ICamApiWorkpieceConnector>` | Workpiece connector `0..WorkpieceConnectorsCount-1` |
| `ToolPieceConnectorsCount()` | `int` | Number of tool connectors |
| `ToolPieceConnector(int index)` | `ComWrapper<ICamApiToolConnector>` | Tool connector `0..ToolPieceConnectorsCount-1` |
| `LoadFromOperationXml(ComWrapper<IST_XMLPropPointer> xmlProp)` | `void` | Updates the machine properties from operation XML |

> **Axes, spindles, feed, TCPM and the current workpiece CS are not members of `ICamApiMachine`.** They belong to the
> [machine evaluator](#icamapimachineevaluator): create one with `CreateEvaluator()`, or take the live one of a
> simulation channel.

**Reading XML properties:**

```csharp
using var machineCom = projectCom.Machine();
using var xmlPropCom = machineCom.XMLProp();

double spindleX = xmlPropCom.Flt("MachineDimensions.SpindleCenter.X");   // throws if the property does not exist
Console.WriteLine($"Spindle X: {spindleX}");
```

**Writing XML properties:**

```csharp
xmlPropCom.SetFlt("MachineDimensions.TableCenter.X", 1000);
xmlPropCom.SetFlt("MachineDimensions.TableCenter.Y", 0);

projectCom.LoadMachineFromXmlProp();   // apply the edits to the machine of the project
```

The property paths come from the machine schema; the ones above belong to the robot cell of the example below.
`ICamApiProject.LoadMachineFromXmlProp` is the apply step that must follow edits made through `XMLProp`.

**Structural edits — switching optional nodes off:**

Structural edits — enabling or disabling an optional machine node such as a turn table or a
tail stock — change what the machine *consists of*; the same call rebuilds the machine from the
edited XML:

```csharp
using var machineCom = activeProjectCom.Machine();
using var xmlPropCom = machineCom.XMLProp();
xmlPropCom.SetStr("Schema.AxisY.AxisX.TurnTable.ActiveNode", "Base0");   // "Base0" = the empty variant
xmlPropCom.SetStr("Schema.AxisY.AxisX.TailStock.ActiveNode", "Base0");

activeProjectCom.LoadMachineFromXmlProp();   // rebuild the machine and everything derived from it
```

The selector path mirrors the node chain of the schema file, and the shared `.xml` schema on
disk is never modified — the edit lives in the project.

**Until `LoadMachineFromXmlProp` is called, the XML and the machine in memory disagree.** It
differs from `LoadFromOperationXml`, which reloads the machine object alone: it also rebuilds
the initial machine state, the operation enability, the toolpath and the simulation. That is
what makes it the right call for structural changes and the wrong one for a tight loop.

> **Removing a node also removes its connectors**, which shifts the whole connector list. Locate
> connectors by `Name` *after* the structural edit, never by a hard-coded index.

`LoadMachineFromXmlProp` lives on the project, not on the machine — see
[project.md](project.md#icamapiproject).

**Iterating connectors:**

```csharp
int wpCount = machineCom.WorkpieceConnectorsCount();
for (int i = 0; i < wpCount; i++)
{
    using var connCom = machineCom.WorkpieceConnector(i);
    Console.WriteLine($"Workpiece connector [{i}]: {connCom.Name()}");
}

int tcCount = machineCom.ToolPieceConnectorsCount();
for (int i = 0; i < tcCount; i++)
{
    using var connCom = machineCom.ToolPieceConnector(i);
    Console.WriteLine($"Tool connector [{i}] id={connCom.Id()} name={connCom.Name()}");
}
```

**Full working example:** [`ProjectMachine/MachinePropsChangeNet/project/main/ExtensionMachinePropsChange.cs`](../../ProjectMachine/MachinePropsChangeNet/project/main/ExtensionMachinePropsChange.cs)

> **Direct access (IDL):** `ICamApiMachine` (uuid `f953cd89-f706-4e6a-94a7-b2aab3b17aff`) in `CAMAPI.Machine`. `LoadFromOperationXml` has an `out TResultStatus` parameter that must be checked without the helper.

---

## ICamApiMachineEvaluator

**Namespace:** `CAMAPI.Machine`
**Helper:** `MachineEvaluatorHelper`

Machine evaluator: stores the state of the machine and solves kinematic problems — forward/inverse kinematics, axis values, robot configuration, TCPM, and the live feed, spindle and coolant state of a simulation.

### Where an evaluator comes from

| Source | Helper | Notes |
|---|---|---|
| `ICamApiMachine.CreateEvaluator()` | `machineCom.CreateEvaluator()` | Your own evaluator. Seed it with the state of an operation through `operationCom.InitMachineEvaluator(evaluatorCom)` |
| `ICamApiMcdChannel.MachineEvaluator` | `channelCom.MachineEvaluator()` | Live evaluator at the simulation cursor of a channel ([nc-simulation.md](nc-simulation.md)). Reflects the state of the last simulated frame — read it on a paused or stepped cursor, not while the simulation is running. Its mutating methods (`SetNextPos`, `CalcNextPos*`, `TCPMEnabled`) act on the live simulation machine state |
| `ICamApiApplicationMainForm.GlobalMachineEvaluator` | `mainFormCom.GlobalMachineEvaluator()` | The machine as it is shown in the main window; its axes move with the simulation. Shared with the application: read from it, do not move its axes. Null wrapper when the project has no machine to show. `GetCurrentWorkpieceCSWorldMatrix()` of it places the scene (the geometry model) in the machine |
| `ICamApiMachineCLDReceiver.MachineEvaluator` | `receiverCom.MachineEvaluator()` | The evaluator of a solver that produces machine CLData; valid for the duration of the solver call only, must not be stored |

An evaluator of your own is also what the [redundant axes optimizer](project.md#redundant-axes-optimizer--icamapiredundantaxesoptimizer) of an operation puts into a machine pose (`SetMachineStateAtLength`, `SetMachineStateAtMapPoint`).

### Solving positions

| Helper method | Returns | Description |
|---|---|---|
| `CalcNextPos5D(TST5DPoint p, bool alternate, bool checkAllVariants, bool ignoreRailsLimits)` | `bool` | Calculates the machine position for a 5D point; the result goes to the internal *NextPos*. `alternate` — take the alternative solution; `checkAllVariants` — check all solutions; `ignoreRailsLimits` — ignore rail limits. For the robot 6th-axis ToolPath modes it solves as Point/Vector — a lone 5D point carries no path tangent; to honor ToolPath, use `CalcNextPos6D` with the lead direction in the `vX` column of the matrix |
| `CalcNextPos(TST5DPoint p, bool alternate, bool checkAllVariants, bool ignoreRailsLimits)` | `bool` | Same, by the 5D point and `AngleAroundTool` |
| `CalcNextPos6D(TST3DMatrix p, bool alternate, bool checkAllVariants)` | `bool` | Calculates the machine position for a 6D point (matrix) |
| `NextPosOutOfLimits()` | `bool` | `true` when the position found by the last `CalcNextPos*` is unreachable: no solution was found, or an axis, a robot joint or a positioner axis is beyond its limit. The same check turns an axis value red in the machine control panel |
| `PutNextPosInLimits()` | `bool` | Brings the position computed by `CalcNextPos*` into the axis travel limits, choosing full turns for periodic axes; `false` if no in-limits solution exists |
| `SetNextPos(bool rotaryOnly)` | `void` | Sets the machine to the position of the previous `CalcNextPos*` call; `rotaryOnly` moves only the rotary axes |
| `GetAbsoluteMatrix()` | `TST3DMatrix` | Position of the current tool coordinate system relative to the current workpiece coordinate system |
| `NCToGeom(TST3DMatrix matrix)` / `GeomToNC(TST3DMatrix matrix)` | `TST3DMatrix` | Converts a matrix from NC to geometry coordinates and back |
| `GetWorldWorkpieceConnectorMatrix(int workpieceConnectorIndex)` | `TST3DMatrix` | World position of the workpiece connector with the given index |

> A `true` from `CalcNextPos*` does not mean the pose is inside the limits — check `NextPosOutOfLimits()` before
> `SetNextPos`. On a machine with rotary axes, especially a robot, the branch the solver returns depends on the flips.

### TCPM and the current workpiece CS

| Helper method | Returns | Description |
|---|---|---|
| `TCPMEnabled()` / `SetTCPMEnabled(bool value)` | `bool` | Current state of the tool center point management (TCPM, RTCP) mode |
| `GetCurrentWorkpieceCSWorldMatrix()` | `TST3DMatrix` | Current workpiece CS (G54) matrix relative to the world CS. The result depends on the TCPM mode |
| `GetCurrentWorkpieceCSMatrix()` | `TST3DMatrix` | Current workpiece CS (G54) matrix relative to the workpiece connector |
| `GetCurrentWorkpieceCSID()` | `string` | Identifier of the current workpiece CS, for example `"G54"` |

### Axes and robot configuration

| Helper method | Returns | Description |
|---|---|---|
| `AxisCount()` | `int` | Number of axes in the machine schema. Axes are shared across all channels; the per-channel state of an axis is read with `GetAxisValue` |
| `GetAxisInfo(int index)` | `TCamApiMachineAxisInfo` | Static info about axis `0..AxisCount-1` (does not include the live value) |
| `GetAxisValue(int index)` | `double` | Value of the axis for the current simulation frame; for the live evaluator of a channel, the state of the last simulated frame |
| `SetAxisValue(int index, double value)` | `void` | Sets the value of the axis and marks it defined |
| `GetAxisDefined(int index)` / `SetAxisDefined(int index, bool defined)` | `bool` | Whether the axis has a defined value; `SetAxisDefined` does not change the value. Undefined axes are not emitted into a frame by `ICamApiMachineCLDReceiver.OutEvaluatorState` |
| `IsRobot()` | `bool` | The machine schema is a robot (robot flips and rails apply) |
| `GetFlip(TCamApiRobotFlip flip)` / `SetFlip(TCamApiRobotFlip flip, bool value)` | `bool` | Robot joint configuration flag: `false` — direct, `true` — inverted. Affects the solution picked by `CalcNextPos*` |
| `RailCount()` | `int` | Number of redundant robot rail axes |
| `GetRailControlMode(int index)` / `SetRailControlMode(int index, TCamApiRailControlMode mode)` | `TCamApiRailControlMode` | How the redundant rail `0..RailCount-1` is resolved while solving the kinematics |

### Feed, spindles and coolant

Only `GetChannelCoolant` has a helper; call the other members through `Invoke`.

| IDL member | Helper | Returns | Description |
|---|---|---|---|
| `ChannelCount` (R) | — | `int` | Number of simulation channels addressed by `GetChannelFeed` |
| `GetChannelFeed(ChannelIndex)` | — | `TCamApiChannelFeedState` | Current feedrate state of channel `0..ChannelCount-1`. Read a channel from the evaluator of that channel: the entries of the other channels there may be stale |
| `GetChannelCoolant(ChannelIndex)` | `GetChannelCoolant(int channelIndex)` | `TCamApiChannelCoolantState` | Current coolant state of channel `0..ChannelCount-1`. A coolant-on command of the channel switches its tubes on, a coolant-off command switches off only its own tubes; a coolant-off command naming no tube switches off all coolant of the channel. For the live evaluator of a simulation channel it is the state of the last simulated frame; read a channel from the evaluator of that channel, the entries of the other channels there may be stale |
| `ActiveSpindleIndex` (R) | — | `int` | Index of the currently active spindle, or `-1` if no spindle is active |
| `SpindleCount` (R) | — | `int` | Number of spindles in the machine schema |
| `GetSpindleSpeed(SpindleIndex)` | — | `TCamApiSpindleSpeedState` | Current speed state of spindle `0..SpindleCount-1` |

### Enumerations and records

- `TCamApiAxisMotion`: `camLinear` (0) · `camRotary` (1).
- `TCamApiMachineAxisInfo`: `Name` (user-facing, e.g. `"X"`, `"A"`, `"Spindle"`), `Address` (unique machine schema identifier), `Motion` (`TCamApiAxisMotion`), `MinValue`, `MaxValue` (reachable range).
- `TCamApiFeedMode`: `acfmUndefined` (0) · `acfmRapid` (1, rapid positioning) · `acfmMMPM` (2, per minute: mm/min or inch/min) · `acfmMMPR` (3, per spindle revolution: mm/rev or inch/rev).
- `TCamApiChannelFeedState`: `FeedMode` (`TCamApiFeedMode`), `FeedValue` (in the units of `FeedMode`).
- `TCamApiSpindleSpeedMode`: `cssmUndefined` (0) · `cssmOff` (1) · `cssmRPM` (2, constant RPM, G97 — read `SpeedRPM`) · `cssmCSS` (3, constant surface speed, G96 — read `SpeedCSS`).
- `TCamApiSpindleSpeedState`: `SpeedMode` (`TCamApiSpindleSpeedMode`), `SpeedRPM` (valid for `cssmRPM`; negative — counterclockwise, M04; positive — clockwise, M03), `SpeedCSS` (valid for `cssmCSS`; its sign gives the direction of rotation, as for `SpeedRPM`).
- `TCamApiChannelCoolantState`: `IsOn` (`bool`; coolant is on: some tubes of `TubesMask`, or, when `TubesMask` is 0, the default coolant switched on without naming a tube, for example M08 of a G-code program), `TubesMask` (`uint`; tubes switched on by name: bit *i* is the tube with index *i* of `ICamApiTechOperation.GetCoolantTubeState` — bit 0 flood, bit 1 mist, bit 2 through the tool, the next bits the other tubes of the machine; see [coolant tubes](project.md#coolant-tubes)).
- `TCamApiRobotFlip`: `arfA1` (0) — configuration of the first joint · `arfA3` (1) — third joint (elbow) · `arfA5` (2) — fifth joint (wrist).
- `TCamApiRailControlMode`: `arcmFixed` (0) — keep the current value of the rail · `arcmNear` (1) — pick the nearest reachable value of the rail.

### Example — live machine state of a simulation channel

```csharp
using var evaluatorCom = channelCom.MachineEvaluator();   // channel of the simulator, see nc-simulation.md

int axisCount = evaluatorCom.AxisCount();
for (int i = 0; i < axisCount; i++)
{
    TCamApiMachineAxisInfo info = evaluatorCom.GetAxisInfo(i);
    double value = evaluatorCom.GetAxisValue(i);   // last simulated frame
    Console.WriteLine($"{info.Name} ({info.Motion}) = {value:0.###}");
}

int spindle = evaluatorCom.Invoke(e => e.ActiveSpindleIndex);
if (spindle >= 0)
{
    TCamApiSpindleSpeedState speed = evaluatorCom.Invoke(e => e.GetSpindleSpeed(spindle));
    Console.WriteLine(speed.SpeedMode == TCamApiSpindleSpeedMode.cssmCSS
        ? $"CSS {speed.SpeedCSS}" : $"RPM {speed.SpeedRPM}");
}

// the entries of the other channels may be stale: trust the one of the channel this evaluator belongs to
int channelCount = evaluatorCom.Invoke(e => e.ChannelCount);
for (int c = 0; c < channelCount; c++)
{
    TCamApiChannelFeedState feed = evaluatorCom.Invoke(e => e.GetChannelFeed(c));
    TCamApiChannelCoolantState coolant = evaluatorCom.GetChannelCoolant(c);
    Console.WriteLine($"Channel {c}: {feed.FeedMode} {feed.FeedValue}, " +
                      $"coolant {(coolant.IsOn ? "on" : "off")}, tubes 0x{coolant.TubesMask:X}");
}

// Active work offset (G54 and siblings)
string csId = evaluatorCom.GetCurrentWorkpieceCSID();
TST3DMatrix world = evaluatorCom.GetCurrentWorkpieceCSWorldMatrix();   // relative to the world CS, depends on TCPM
TST3DMatrix local = evaluatorCom.GetCurrentWorkpieceCSMatrix();        // relative to the workpiece connector
bool tcpm = evaluatorCom.TCPMEnabled();
```

### Example — point the tool axis of an operation and store the pose

```csharp
using var machineCom = projectCom.Machine();
using var evaluatorCom = machineCom.CreateEvaluator();
using var machineConfigCom = operationCom.MachineConfiguration();

// seed the evaluator with the state of the operation: flips, robot mode, setup CS, external axes
operationCom.InitMachineEvaluator(evaluatorCom);

var target = new TST5DPoint
{
    P = evaluatorCom.GetAbsoluteMatrix().vT,   // keep the tool tip
    n = toolAxis                               // new tool direction (TST3DPoint)
};

if (evaluatorCom.CalcNextPos5D(target, false, false, true) && !evaluatorCom.NextPosOutOfLimits())
{
    evaluatorCom.SetNextPos(false);                                   // without it the previous pose is stored
    machineConfigCom.SetToolOrientationFromEvaluator(evaluatorCom);   // store the pose into the operation
}
```

The full example also walks the flip combinations until a reachable branch is found, and recalculates the toolpath
afterwards — storing the orientation leaves the existing toolpath of the operation as it is.

**Full working example:** [`FullWorkflow/ToolOrientationFromFacesNet/project/main/ToolOrientationAligner.cs`](../../FullWorkflow/ToolOrientationFromFacesNet/project/main/ToolOrientationAligner.cs)

> **Direct access (IDL):** `ICamApiMachineEvaluator` (uuid `b14befd9-e63f-4e87-ba5b-0aec1aa97f46`) in `CAMAPI.Machine`.

---

## ICamApiMachineConfiguration

**Namespace:** `CAMAPI.MachineConfiguration`
**Helper:** `MachineConfigurationHelper`

Machine configuration of an operation: which axes have explicit values and which flips are active. Obtained from `operationCom.MachineConfiguration()` (`ICamApiTechOperation.MachineConfiguration`); pick-and-place items have their own (`GetMachineConfiguration()` of `ICamApiPnPPickItem`, `ICamApiPnPPlaceItem`, `ICamApiPnPMoveItem`).

### Flips

| Helper method | Returns | Writable | Description |
|---|---|---|---|
| `FlipsCount()` | `int` | No | Number of flips in the machine configuration |
| `FlipId(int index)` | `string` | No | Flip ID by index `0..FlipsCount-1` |
| `FlipCaption(int index)` | `string` | No | Flip caption (depends on localization) |
| `FlipEnabled(int index)` | `bool` | Yes (`SetFlipEnabled(int, bool)`) | Whether the flip is enabled in the machine configuration |
| `GetFlipIndexOf(string flipId)` | `int` | — | Index of the flip by its ID, or `-1` (helper only — loops over `FlipId`) |

### Axes

| Helper method | Returns | Writable | Description |
|---|---|---|---|
| `AxesCount()` | `int` | No | Number of axes in the machine configuration |
| `AxisId(int index)` | `string` | No | Axis ID by index `0..AxesCount-1` |
| `AxisAvailable(int index)` | `bool` | No | Whether the axis is available in the configuration (not all axes are available for the current machine) |
| `AxisDefined(int index)` | `bool` | Yes (`SetAxisDefined(int, bool)`) | Whether the axis value is set in the configuration (if not, the value comes from the previous operation) |
| `AxisValue(int index)` | `double` | Yes (`SetAxisValue(int, double)`) | Axis value in the configuration |
| `GetAxisIndexOf(string axisId)` | `int` | — | Index of the axis by its ID, or `-1` if it is not in the configuration |
| `SetAxesValues(ComWrapper<ICamApiMachineEvaluator> machineEvaluator, bool rotaryAxesOnly)` | `void` | — | Sets all axis values according to the current position of the machine evaluator; updates the axes the operation already indexes |
| `SetToolOrientationFromEvaluator(ComWrapper<ICamApiMachineEvaluator> machineEvaluator)` | `void` | — | Stores the pose the evaluator currently holds into the operation, indexing the axes that carry the tool orientation — the programmatic equivalent of picking a face in "Setup tab / Tool orientation". Unlike `SetAxesValues` it defines the axes from scratch, so it works on an operation created programmatically. Feed it an evaluator seeded with `InitMachineEvaluator` and solved with `CalcNextPos5D` + `SetNextPos` (see the [evaluator example](#example--point-the-tool-axis-of-an-operation-and-store-the-pose)) |

```csharp
using var machineConfigCom = operationCom.MachineConfiguration();

// List all configured axes
int axesCount = machineConfigCom.AxesCount();
for (int i = 0; i < axesCount; i++)
{
    if (!machineConfigCom.AxisAvailable(i))
        continue;

    string id = machineConfigCom.AxisId(i);
    bool defined = machineConfigCom.AxisDefined(i);
    double value = defined ? machineConfigCom.AxisValue(i) : double.NaN;
    Console.WriteLine($"  Axis {id}: defined={defined}, value={value}");
}

// Set axis value by ID
int bIdx = machineConfigCom.GetAxisIndexOf("B");
if (bIdx >= 0)
{
    machineConfigCom.SetAxisDefined(bIdx, true);
    machineConfigCom.SetAxisValue(bIdx, 45.0);
}

// Sync all axis values from a machine evaluator
machineConfigCom.SetAxesValues(evaluatorCom, rotaryAxesOnly: true);
```

> **Direct access (IDL):** `ICamApiMachineConfiguration` (uuid `feef5150-e500-4c54-9399-732ff1caf3ed`) in `CAMAPI.MachineConfiguration`. `SetAxesValues` and `SetToolOrientationFromEvaluator` have an `out TResultStatus` that must be checked without the helper. The robot sub-objects below are `ICamApiMachineConfigurationRobot6thAxisControl` (uuid `c3b02298-1a9f-48f2-acd1-05a643775533`) and `ICamApiMachineConfigurationRobotRotaryTable` (uuid `e529a299-1ec6-41dc-8122-ee5a764cd715`); their `Set*` methods have an `out TResultStatus`, the `Is*` readers and the properties do not.

### Robot external axes and orientation control

For robotic machines the configuration also exposes external rail/table axes and two
orientation-control sub-objects. `Robot6thAxisControl()` and `RobotRotaryTable()` (IDL
`GetRobot6thAxisControl()` / `GetRobotRotaryTable()`) return a wrapper around `nil` (check
`.IsNull`) when the machine is not a robot or the feature does not apply.

| Helper method | Returns | Writable | Description |
|---|---|---|---|
| `RobotRailsCount()` | `int` | No | Number of robot rail axes (linear external, max 3) |
| `RobotTableAxesCount()` | `int` | No | Number of robot table axes (rotary external, max 2) |
| `RobotRailMoveEnabled(int index)` | `bool` | Yes (`SetRobotRailMoveEnabled(int, bool)`) | "Move up" enabled for rail axis `0..RobotRailsCount-1` |
| `RobotTableMoveEnabled(int index)` | `bool` | Yes (`SetRobotTableMoveEnabled(int, bool)`) | "Move up" enabled for table axis `0..RobotTableAxesCount-1` |
| `Robot6thAxisControl()` | `ComWrapper<ICamApiMachineConfigurationRobot6thAxisControl>` | — | 6th-axis orientation control (see below) |
| `RobotRotaryTable()` | `ComWrapper<ICamApiMachineConfigurationRobotRotaryTable>` | — | Rotary-table vector settings (see below) |

**6th-axis control** (`MachineConfigurationRobot6thAxisControlHelper`) — the tool's rotation
about its own axis; reads and writes `MEParameters.Robot6thAxisControl.*` in the operation XML.
`Mode()` returns `TRobot6thAxisMode`: `r6amPoint` (0) · `r6amVector` (1) · `r6amToolPath` (2).
The mode is a tagged union: set it with one of `SetModeVector(vecType)` /
`SetModeVectorCustom(customVec)` / `SetModePoint(pointType)` / `SetModePointCustom(customPoint)` /
`SetModeToolPath(angle, tangentApproxType, tangentApproxValue)` (`angle` — angular deviation in
degrees; `tangentApproxValue` — percent for `r6tatPercent`, distance for `r6tatDistance`), and
read it back with the matching `IsVector(out vecType)` / `IsVectorCustom(out customVec)` /
`IsPoint(out pointType)` / `IsPointCustom(out customPoint)` /
`IsToolPath(out angle, out tangentApproxType, out tangentApproxValue)` (each returns `bool`;
`IsVector` and `IsPoint` are `true` only for a preset, not for Custom). A fixed lead direction
is set with `SetLeadDir(enabled, dirType)` (a preset axis X/Y/Z) / `SetLeadDirCustom(enabled, fromPoint, toPoint)`
(the vector from `fromPoint` to `toPoint`) and queried with `IsLeadDir(out enabled, out dirType)` (`true` only for a
preset axis) / `IsLeadDirCustom(out enabled, out fromPoint, out toPoint)`.

Enums: `TRobot6thAxisVecType` (`r6vtTop` (0) = +Z, `r6vtBottom` (1) = −Z, `r6vtLeft` (2) = +Y,
`r6vtRight` (3) = −Y, `r6vtFar` (4) = +X, `r6vtNear` (5) = −X, `r6vtCustom` (6)) ·
`TRobot6thAxisPointType` (`r6ptBase` (0), `r6ptElbow` (1), `r6ptCustom` (2)) ·
`TRobot6thAxisTangentApproxType` (`r6tatPercent` (0), `r6tatDistance` (1)) ·
`TRobot6thAxisLeadDirType` (`r6ldX` (0), `r6ldY` (1), `r6ldZ` (2), `r6ldCustom` (3)).

```csharp
using var sixthCom = machineConfigCom.Robot6thAxisControl();
if (!sixthCom.IsNull)
{
    sixthCom.SetModeVector(TRobot6thAxisVecType.r6vtTop);
    if (sixthCom.IsVector(out var vecType))
        Console.WriteLine($"6th axis vector preset: {vecType}");
}
```

**Rotary-table vector** (`MachineConfigurationRobotRotaryTableHelper`) — orientation of the
robot rotary table, the "Align tool" of the setup tab; reads and writes `MEParameters.RobotRotaryTableVector.*` in the operation XML.
`SetVec(vecType, positioningMode)` / `SetVecCustom(customVec, positioningMode)` set it;
`IsVec(out vecType, out positioningMode)` / `IsVecCustom(out customVec, out positioningMode)`
read it back; `PositioningMode()` / `SetPositioningMode(mode)` access the mode alone, keeping the
current vector. Enums: `TRobotRotaryTableVecType` (`artvAuto` (0) = +Z, `artvTop` (1) = +Z,
`artvBottom` (2) = −Z, `artvLeft` (3) = +Y, `artvRight` (4) = −Y, `artvFar` (5) = +X, `artvNear` (6) = −X,
`artvCustom` (7)) · `TRobotRotaryTablePositioningMode` (`arpmToolAxis` (0), `arpmTooltipPoint` (1),
`arpmMixed` (2)).

All `Set*` methods of both sub-objects throw on an error status.

### Per-operation axis limits

An operation can narrow the travel of individual machine axes, overriding the limits it would
otherwise inherit. All three are indexed by axis and read/write.

| Helper method | Writable | Type | Description |
|---|---|---|---|
| `AxisLimitsEnabled(int index)` | Yes (`SetAxisLimitsEnabled(int, bool)`) | `bool` | `true` — the per-operation limits below apply; `false` — limits are inherited from the parent |
| `AxisLimitMin(int index)` | Yes (`SetAxisLimitMin(int, double)`) | `double` | Lower limit, degrees for rotary axes and mm for linear |
| `AxisLimitMax(int index)` | Yes (`SetAxisLimitMax(int, double)`) | `double` | Upper limit, same units |

```csharp
machineConfigCom.SetAxisLimitsEnabled(3, true);   // constrain axis 3 for this operation only
machineConfigCom.SetAxisLimitMin(3, -120.0);
machineConfigCom.SetAxisLimitMax(3, 120.0);
```

> `AxisLimitMin` / `AxisLimitMax` are only honoured while `AxisLimitsEnabled[index]` is
> `true` — writing the bounds alone changes nothing.

---

## ICamApiMachinesLibrary

**Namespace:** `CAMAPI.MachinesLibrary`
**Helper:** `MachinesLibraryHelper`

Access to the library of machines of the CAM system: the machine of the active project, finding a machine by GUID, loading a schema file, scan folders, and the event of a machine change. Obtained from `applicationCom.MachinesLibrary()` (`ICamApiApplication.MachinesLibrary`). The found machine is applied with `applicationCom.SetActiveProjectMachine(machineInfoCom)`.

| Helper method | Returns | Description |
|---|---|---|
| `CurrentMachine()` | `ComWrapper<ICamApiMachineInfo>` | Machine of the current project (read-only) |
| `FindMachine(Guid guid, string filePath, string typeName)` | `ComWrapper<ICamApiMachineInfo>` | Tries to find the best matching machine by GUID; `filePath` and `typeName` are optional |
| `LoadMachineFromFile(string schemaFilePath, string typeName)` | `ComWrapper<ICamApiMachineInfo>` | Loads machine info directly from a schema file, bypassing the machines search tree (see below). Throws on error |
| `TryLoadMachineFromFile(string schemaFilePath, string typeName, out TResultStatus status)` | `ComWrapper<ICamApiMachineInfo>` | Same, returns the status instead of throwing |
| `EnumerateMachines()` | `IEnumerable<ComWrapper<ICamApiMachineInfo>>` | All machines currently known to the library: indexed scan folders, registered files and machines of recently opened projects (`GetMachines` + `ICamApiMachineInfoIterator`) |
| `ScanFolders()` | `ComWrapper<IListString>` | Folders currently scanned for machine schemas. Not every machine of the library comes from them — see `EnumerateMachines` |
| `AddScanFolder(string path)` | `void` | Adds a user folder to scan for machine schemas. The folder is scanned immediately and persists across CAM restarts; machines found in it become resolvable by `FindMachine` and visible in the standard machines window |
| `RemoveScanFolder(string path)` | `void` | Removes a previously added user scan folder |
| `Rescan()` | `void` | Re-indexes all scan folders from the file system, picking up schema files added or changed on disk since the last scan, without restarting CAM |
| `RegisterCurrentMachineChangedHandler(string handlerIdent, Action<ComWrapper<ICamApiMachineInfo>> onChanged, bool async = true)` | `object` | Subscribes to the machine change of the active project (see below) |
| `UnregisterHandler(string handlerIdent)` | `void` | Unsubscribes a handler registered with `handlerIdent` |

**`LoadMachineFromFile`.** The file is read even when it is not registered in any scan folder and even when it has no `MachineRegistrator` block (a MachineMaker/DMC export). The machine becomes resolvable by `FindMachine` and applicable via `SetActiveProjectMachine` for the current session. `typeName` selects the root machine type; `""` picks the first machine type in the file.

**Machine change event.** The callback of `RegisterCurrentMachineChangedHandler` is called right after the machine of the active project changed. By default the callback fires asynchronously on a background thread — marshal to the UI thread before touching UI; pass `async: false` to receive it on the thread that changed the machine. The wrapper handed to the callback is disposed right after it returns, and it is null-wrapped (`IsNull`) when the project is left without a machine. Keep the returned handler object referenced while subscribed.

**Wrapper lifetime.** `EnumerateMachines` disposes each wrapper on the next step of the enumeration — use it inside the loop.

```csharp
using var machinesLibraryCom = applicationCom.MachinesLibrary();

// The machine of the active project
using var currentMachineCom = machinesLibraryCom.CurrentMachine();
Console.WriteLine(currentMachineCom.MachineCaption());

// All machines the library knows
foreach (var machineInfoCom in machinesLibraryCom.EnumerateMachines())
    Console.WriteLine($"{machineInfoCom.MachineCaption()}: {machineInfoCom.SchemaFilePath()}");

// Locate a machine by the GUID of its schema (ICamApiMachineInfo.GUID) and apply it to the project
using var foundCom = machinesLibraryCom.FindMachine(machineGuid, filePath: "", typeName: "");
if (!foundCom.IsNull)
    applicationCom.SetActiveProjectMachine(foundCom);

// A schema file outside the scan folders
using var loadedCom = machinesLibraryCom.LoadMachineFromFile(schemaFilePath, "");

// React to a machine change; keep _machineChangedHandler referenced while subscribed
_machineChangedHandler = machinesLibraryCom.RegisterCurrentMachineChangedHandler("MyExtension.MachineChanged",
    machineCom => Console.WriteLine(machineCom.IsNull ? "<no machine>" : machineCom.MachineCaption()));
// ...
machinesLibraryCom.UnregisterHandler("MyExtension.MachineChanged");
```

**Full working example:** [`FullWorkflow/PartCalibrationWorkflowNet/project/main/Service/ProjectSetupService.cs`](../../FullWorkflow/PartCalibrationWorkflowNet/project/main/Service/ProjectSetupService.cs) (`FindMachine` + `SetActiveProjectMachine`)

> **Direct access (IDL):** `ICamApiMachinesLibrary` (uuid `43b54d38-0b3c-46d4-9129-8f3301a9db59`), `ICamApiMachineInfoIterator` (uuid `6f2a1d84-3c9b-4e57-8a12-7b0d9c4e5f61`: `Next()`, `Current()`, `Reset()`) and the handler interface `ICamApiHandlerMachinesLibraryCurrentMachineChanged` (uuid `9d1f7c2a-58e4-4b06-9f3d-2c7a415e88b3`: `CurrentMachineChanged(HandlerIdent, Machine)`) in `CAMAPI.MachinesLibrary`. Without the helper, register an object implementing `ICamApiEventHandler` and that handler interface through `RegisterHandler(HandlerIdent, Handler, Events, out status)`; all methods except `CurrentMachine` and `FindMachine` have an `out TResultStatus`.

---

## ICamApiWorkpieceSetup

**Namespace:** `CAMAPI.Workpiece`
**Helper:** `WorkpieceSetupHelper`

The **physical placement** of the workpiece in the machine cell, used to calculate the
trajectory. Called *"Base setup"* for robots and *"Workpiece setup"* for mills. Obtained from
`partStageCom.WorkpieceSetup()` (`ICamApiPartStage.WorkpieceSetup`); a pick-and-place place item
has its own (`placeItemCom.GetWorkpieceSetup()` — position of the workpiece after placement).

> **Do not confuse this with [`ICamApiWorkpieceCoordinateSystem`](#icamapiworkpiececoordinatesystem)**, which
> declares the **NC output frame** (the named frame the NC program references). This
> interface answers *"where does the part physically sit?"* and so affects CAM
> calculation; that one answers *"which frame is written into the program?"*.

| Helper method | Returns | Writable | Description |
|---|---|---|---|
| `MachineSideConnectorIndex()` | `int` | Yes (`SetMachineSideConnectorIndex(int)`) | Index of the workpiece connector in the machine (`ICamApiMachine.WorkpieceConnector[...]`) — which fixture / rotatable holder holds the part |
| `WorkpieceSideCoordinateSystemName()` | `string` | Yes (`SetWorkpieceSideCoordinateSystemName(string)`) | Name of the coordinate system defining the workpiece orientation in the machine cell |
| `Offset()` | `TST3DMatrix` | Yes (`SetOffset(TST3DMatrix)`) | Additional offset (rotation + translation matrix) applied **on top of** that coordinate system |

```csharp
using var setupCom = partStageCom.WorkpieceSetup();

int connectorIdx = setupCom.MachineSideConnectorIndex();
string csName = setupCom.WorkpieceSideCoordinateSystemName();
TST3DMatrix offset = setupCom.Offset();

// Change the mounting connector
setupCom.SetMachineSideConnectorIndex(1);
```

> **Direct access (IDL):** `ICamApiWorkpieceSetup` (uuid `3b1c2d3e-4f5a-6b7c-8d9e-a0b1c2d3e4f5`) in `CAMAPI.Workpiece`.

---

## ICamApiWorkpieceCoordinateSystem

**Namespace:** `CAMAPI.Workpiece`
**Helper:** `WorkpieceCoordinateSystemHelper`

The **NC output coordinate system** — the *Base* frame for robots, `G54`/`G55`… for mills.
It determines which named frame the NC program references. Obtained from
`operationCom.WorkpieceCoordinateSystem()` (`ICamApiTechOperation.WorkpieceCoordinateSystem`) or
`partStageCom.WorkpieceCoordinateSystem()` (`ICamApiPartStage.WorkpieceCoordinateSystem`).

> **Do not confuse this with [`ICamApiWorkpieceSetup`](#icamapiworkpiecesetup)**, which
> defines the workpiece's *physical* position in the machine cell used for CAM calculation.
> Changing the mode here changes what is emitted into the program, not where the part sits.

### Coordinate system modes (`TCamApiWorkpieceCoordinateSystemMode`)

| Value | Constant | Description |
|---|---|---|
| `0` | `wcsGlobal` | Global coordinate system |
| `1` | `wcsOff` | No coordinate system |
| `2` | `wcsPrevious` | Coordinate system of the previous part in the setup stage |
| `3` | `wcsOffset` | Global coordinate system with an offset |
| `4` | `wcsName` | A specific coordinate system by name |

### Helper members

| Helper method | Returns | Writable | Description |
|---|---|---|---|
| `ID()` | `string` | Yes (`SetID(string)`) | Value provided into G-code, like `"54"`, `"54.1"`, `"54.2"`, `"55"` … `"59"` (without the `G`) |
| `Mode()` | `TCamApiWorkpieceCoordinateSystemMode` | Yes (`SetMode(...)`) | Coordinate system mode |
| `CoordinateSystemName()` | `string` | Yes (`SetCoordinateSystemName(string)`) | Name of an existing coordinate system from `ICamApiProject.CoordinateSystems`; used when the mode is `wcsName` |
| `Offset()` | `TST3DPoint` | Yes (`SetOffset(TST3DPoint)`) | Offset from the global coordinate system; used when the mode is `wcsOffset` |

```csharp
using var wcsCom = operationCom.WorkpieceCoordinateSystem();

// Select G55
wcsCom.SetID("55");
wcsCom.SetMode(TCamApiWorkpieceCoordinateSystemMode.wcsGlobal);

// Use a named coordinate system
wcsCom.SetMode(TCamApiWorkpieceCoordinateSystemMode.wcsName);
wcsCom.SetCoordinateSystemName("Op2_CS");

// Apply an offset from the global coordinate system
wcsCom.SetMode(TCamApiWorkpieceCoordinateSystemMode.wcsOffset);
wcsCom.SetOffset(new TST3DPoint { X = 100, Y = 0, Z = 50 });
```

> **Direct access (IDL):** `ICamApiWorkpieceCoordinateSystem` (uuid `b31672f7-67fe-4608-98ea-d16769adced8`) in `CAMAPI.Workpiece`.

---

## Connectors

### ICamApiToolConnector

**Namespace:** `CAMAPI.Machine`
**Helper:** `ToolConnectorHelper`

A spindle/tool holder position on the machine. Obtained from `machineCom.ToolPieceConnector(index)`.

| Helper method | Returns | Description |
|---|---|---|
| `Id()` | `string` | Identifier of the tool connector (the IDL comment calls it the index of the connector) |
| `Name()` | `string` | Non-unique name of the tool connector |

```csharp
int count = machineCom.ToolPieceConnectorsCount();
for (int i = 0; i < count; i++)
{
    using var tcCom = machineCom.ToolPieceConnector(i);
    Console.WriteLine($"Tool connector: id={tcCom.Id()}, name={tcCom.Name()}");
}
```

### ICamApiWorkpieceConnector

**Namespace:** `CAMAPI.Machine`
**Helper:** `WorkpieceConnectorHelper`

A workpiece mounting point on the machine. Obtained from `machineCom.WorkpieceConnector(index)`; its index is what `ICamApiWorkpieceSetup.MachineSideConnectorIndex` refers to.

| Helper method | Returns | Description |
|---|---|---|
| `Name()` | `string` | Non-unique name of the workpiece connector |

```csharp
int count = machineCom.WorkpieceConnectorsCount();
for (int i = 0; i < count; i++)
{
    using var wcCom = machineCom.WorkpieceConnector(i);
    Console.WriteLine($"Workpiece connector [{i}]: {wcCom.Name()}");
}
```

> **Direct access (IDL):** `ICamApiToolConnector` (uuid `a093352c-1600-4486-ae3c-b11bd36556aa`), `ICamApiWorkpieceConnector` (uuid `34f1950f-5bb6-478e-960a-a474c5b0726c`) in `CAMAPI.Machine`.

---

## Common Patterns

### Obtaining tools-related objects

```csharp
using var applicationCom = new ComWrapper<ICamApiApplication>(context.CamApplication);
using var projectCom = applicationCom.GetActiveProject();

// Tools list
using var toolsListCom = projectCom.ToolsList();

// Machine info (read-only snapshot)
using var machineInfoCom = projectCom.MachineInformation();

// Machine instance (live, with XML props)
using var machineCom = projectCom.Machine();

// Tools manager and machines library
using var managerCom = applicationCom.MachiningToolsManager();
using var machinesLibraryCom = applicationCom.MachinesLibrary();

// Tool assemblies: null wrapper in the classic tools mode
using var machineToolsCom = projectCom.MachineTools();
using var componentsCom = applicationCom.ComponentsFramework();

// Singletons: thread libraries and the feeds and speeds calculator
using var librariesCom = LibrariesHelper.GetSingleton();
using var calculatorCom = ToolCuttingControlHelper.GetSingleton();
```

### COM lifetime management

Always use `using` (or explicit `Dispose`) on every `ComWrapper<T>`. Do not rely on the garbage collector for COM object release, as ENCY CAM may reclaim server-side objects unpredictably.

```csharp
// Correct
using var toolInfoCom = toolsListCom.ToolInfo(i);
// toolInfoCom is released at end of using block

// Incorrect — do not hold COM wrappers across long-lived scopes without explicit disposal
var toolInfoCom = toolsListCom.ToolInfo(i); // leaks if not disposed
```

Enumerating helpers differ in who owns the yielded wrappers:

| Helper | Who disposes each wrapper |
|---|---|
| `EnumerateMachines`, `EnumerateLibraries`, `EnumerateThreads` | The helper, on the next step — do not keep the wrapper after the loop (`ToList()` gives released objects) |
| `Libraries`, `Components`, `Magazines`, `Tools` (tool assemblies) | You — dispose every item |
| `FindTools`, `ImportGTC`, `Components` of `ICamApiGTCImportResult` (lists) | You — dispose every item of the list |
| `AsEnumerable` of the tool operations iterator | Nobody — it yields raw interfaces, not wrappers |

---

## Related Examples

| Example | Location | Topics covered |
|---|---|---|
| Project tools list | [`ProjectToolsList/ExtensionToolsListPopupNet/`](../../ProjectToolsList/ExtensionToolsListPopupNet/) | `ICamApiMachiningToolsList`, `ICamApiMachiningToolInfo`, `ICamApiMachiningToolOperationsIterator` |
| Machine info | [`ProjectMachine/ExtensionUtilityProjectMachineInfoNet/`](../../ProjectMachine/ExtensionUtilityProjectMachineInfoNet/) | `ICamApiMachineInfo` |
| Machine XML props change | [`ProjectMachine/MachinePropsChangeNet/`](../../ProjectMachine/MachinePropsChangeNet/) | `ICamApiMachine`, `XMLProp` |
| Bundled machine + structural XML edit | [`FullWorkflow/WorkpieceMillingWorkflowNet/`](../../FullWorkflow/WorkpieceMillingWorkflowNet/) | `SetMachine` from a schema outside the machines folder, switching optional nodes off, locating a connector by `Name`, `OpenExistingLibrary` + `AddToolToProject` from a bundled `.db` |
| Add tool to operation | [`Technologist/Operation/OperationToolAddNet/`](../../Technologist/Operation/OperationToolAddNet/) | `ICamApiMachiningToolsManager`, `AddToolToProject` |
| Library tool for an operation | [`ToolAssemblies/LibraryToolForOperationNet/`](../../ToolAssemblies/LibraryToolForOperationNet/) | `ICamApiMachineTools.FindTools`, `ICamApiToolComponent` (`GetParameters`, `GetParameter`, `GetOverhang`), `ICamApiTechOperationWithToolAssembly.InstallTool` and `ToolNodeID` |
| Tool orientation from faces | [`FullWorkflow/ToolOrientationFromFacesNet/`](../../FullWorkflow/ToolOrientationFromFacesNet/) | `ICamApiMachineEvaluator`, `InitMachineEvaluator`, `NextPosOutOfLimits`, `SetToolOrientationFromEvaluator`, flips |
| Part calibration workflow | [`FullWorkflow/PartCalibrationWorkflowNet/`](../../FullWorkflow/PartCalibrationWorkflowNet/) | `ICamApiMachinesLibrary.FindMachine`, `SetActiveProjectMachine` |
| DIN 4000 tool import | [`MachiningTools/DIN4000ImportPluginNet/`](../../MachiningTools/DIN4000ImportPluginNet/) | `IMTI_MachiningToolsImportLibrary`, tool storage creation |
| Machining tools creation | [`MachiningTools/MachiningToolsCreateExampleNet/`](../../MachiningTools/MachiningToolsCreateExampleNet/) | `IMTI_MachiningToolsImportLibrary`, tool 3D models |
