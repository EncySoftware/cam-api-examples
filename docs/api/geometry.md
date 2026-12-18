# Geometry — ENCY CAM API

This document covers the full geometry domain of the ENCY CAM API: the model tree, entity inspection, B-rep traversal (Face / Loop / CoEdge / Surface / Curve), mesh access, coordinate systems, geometry import, interactive picking, the geometry tree context-menu extension point, sketching, nesting and the node under the mouse.

All .NET examples use the `ComWrapper<T>` pattern and the extension methods from `CAMAPI.DotnetHelper`. Raw IDL access is shown as secondary "direct access" notes where it differs meaningfully.

---

## Table of contents

1. [Concepts and object model](#1-concepts-and-object-model)
2. [ICAMAPIGeomLibrary — factory](#2-icamapigeomlibrary--factory)
3. [ICAMAPIGeometryModel — model root](#3-icamapigeometrymodel--model-root)
4. [ICAMAPIGeometryTreeNode — tree navigation](#4-icamapigeometrytreenode--tree-navigation)
5. [Traversing the geometry tree](#5-traversing-the-geometry-tree)
6. [ICAMAPIGeometryEntity — entity inspection](#6-icamapigeometryentity--entity-inspection)
7. [B-rep structure: Face, Loop, CoEdge](#7-b-rep-structure-face-loop-coedge)
8. [ICamApiSurface — underlying surface](#8-icamapisurface--underlying-surface)
9. [ICamApiCurve and ICamApiCurve5D](#9-icamapicurve-and-icamapicurve5d)
10. [ICamApiMesh — triangulated representation](#10-icamapimesh--triangulated-representation)
11. [ICamApiCoordinateSystem](#11-icamapicoordinatesystem)
12. [ICAMAPIGeometryImporter — importing files](#12-icamapigeometryimporter--importing-files)
13. [ICamApiGeomPicker — interactive picking](#13-icamapigeompicker--interactive-picking)
14. [IExtensionGeomModelNodePopup — context menu](#14-iextensiongeommodelnodepopup--context-menu)
15. [ICMAPITurnGeneratrixExtractor — lathe generatrix](#15-icmapiturngeneratrixextractor--lathe-generatrix)
16. [Export helpers](#16-export-helpers)
17. [Entity type reference](#17-entity-type-reference)
18. [ICamApiGeometryModelSketcher — creating primitives](#18-icamapigeometrymodelsketcher--creating-primitives)
19. [ICamApiPointSnapper — snapping points to faces](#19-icamapipointsnapper--snapping-points-to-faces)
20. [ICamApiNesting — nesting of flat parts](#20-icamapinesting--nesting-of-flat-parts)
21. [ICAMAPIGeometryObjectsVO — node under the mouse](#21-icamapigeometryobjectsvo--node-under-the-mouse)

---

## 1. Concepts and object model

The geometry domain is built around a **tree of named nodes**. Each node (`ICAMAPIGeometryTreeNode`) carries one `ICAMAPIGeometryEntity` payload that describes what the node represents (group, face, curve, coordinate system, mesh, etc.). The tree is rooted at `ICAMAPIGeometryModel.RootNode`.

```
ICAMAPIGeomLibrary            — standalone factory: creates models, importers, extractors
  └─ ICAMAPIGeometryModel     — the whole geometry model (owns the tree)
       ├─ ICAMAPIGeometryTreeNode  — one node in the tree
       │    ├─ ICAMAPIGeometryEntity  — the actual geometry payload
       │    │    ├─ ICamApiFaceGeometryEntity  → ICamApiFace
       │    │    │    ├─ ICamApiLoop           → ICamApiCoEdge → ICamApiSurfaceCurve / ICamApiEdge
       │    │    │    └─ ICamApiSurface        (NURBS form available)
       │    │    ├─ ICamApiCurveGeometryEntity → ICamApiCurve / ICamApiCurve5D
       │    │    ├─ ICamApiCSGeometryEntity    (4×4 matrix)
       │    │    └─ ICamApiPmiGeometryEntity   (PMI annotation or thread, see pmi.md)
       │    ├─ AsCadModel()   → ICadApiModel   (CAD group, see cad.md)
       │    ├─ AsNesting()    → ICamApiNesting (§20)
       │    └─ AsScadModel()  → IScadApiModel  (SCAD drawing)
       ├─ ICAMAPIGeometryTreeNodeIterator  — depth-first tree walker
       └─ ICamApiGeometryModelSketcher     — the same object, QI for sketching (§18)
```

In an extension, take the model and the importer from the active project: `ICamApiProject.CAMAPIGeomModel` and `ICamApiProject.GeomImporter` (helpers `projectCom.CAMAPIGeomModel()` and `projectCom.GeomImporter()`). `ICAMAPIGeomLibrary` is only for working with geometry outside a project (§2) — no CAMAPI interface returns it.

---

## 2. ICAMAPIGeomLibrary — factory

`ICAMAPIGeomLibrary` is a low-level factory used when creating geometry models outside of a project context (e.g., in standalone utilities or unit tests). No CAMAPI interface returns it: the standalone example loads `OSDMaker.dll` from the ENCY `Bin64` folder and calls its `CreateCAMAPIGeometryLibrary` export — see [`Geometry/OSDMakerExampleNet/Program.cs`](../../Geometry/OSDMakerExampleNet/Program.cs).

### Properties

| Property | Type | Access | Helper | Description |
|---|---|---|---|---|
| `HideUserMessages` | `bool` | R/W | `HideUserMessages()` / `SetHideUserMessages(v)` | Do not show user messages |
| `VisTolerancePercent` | `int` | R/W | `VisTolerancePercent()` / `SetVisTolerancePercent(v)` | Visualization accuracy, percent (0–100) |
| `SearchFontFolder` | `string` | R/W | `SearchFontFolder()` / `SetSearchFontFolder(v)` | Priority folder for font files (useful in CI/VM environments) |

### Methods

| Method | Returns | Description |
|---|---|---|
| `CreateGeometryModel()` | `ICAMAPIGeometryModel` | Create a new empty geometry model |
| `CreateGeometryImporter()` | `ICAMAPIGeometryImporter` | Create an importer; set its `GeometryModel` before importing (§12) |
| `CreateProjectEtalonFormer()` | `ICAMAPIProjectEtalonFormer` | Etalon former for comparing projects in unit tests |
| `CreateTurnGeneratrixExtractor()` | `ICMAPITurnGeneratrixExtractor` | Create a lathe generatrix extractor (§15) |
| `CreateFacesToTriangulatedFilesConverter()` | `ICamApiFacesToTriangulatedFilesConverter` | Create a face-to-STL/OSD converter (§16). No helper — call it through `InvokeAndWrap` |

### .NET helper usage

```csharp
// geomLibCom is a ComWrapper<ICAMAPIGeomLibrary>
geomLibCom.SetHideUserMessages(true);
using var modelCom = geomLibCom.CreateGeometryModel();
using var importerCom = geomLibCom.CreateGeometryImporter();
importerCom.SetGeometryModel(modelCom);
using var nodeCom = importerCom.ImportFileAsNode(@"C:\models\part.igs", "", false);
modelCom.ExportSelectedToOSD(@"C:\out\part.osd");
```

Helper class: `GeomLibraryHelper` in `CAMAPI.DotnetHelper`.

---

## 3. ICAMAPIGeometryModel — model root

Obtained in extension code via the active project:

```csharp
// projectCom is a ComWrapper<ICamApiProject>
using var modelCom = projectCom.CAMAPIGeomModel();
```

Helper class: `GeometryModelHelper` in `CAMAPI.DotnetHelper` (the nesting entry points are in `NestingHelper`).

### Properties

| Property | Type | Access | Helper | Description |
|---|---|---|---|---|
| `RootNode` | `ICAMAPIGeometryTreeNode` | R | `RootNode()` | Root of the geometry tree |
| `ActiveNode` | `ICAMAPIGeometryTreeNode` | R/W | `ActiveNode()` / `SetActiveNode(nodeCom)` | Active node of the geometry tree. Older examples read it right after `ImportFile` to find the imported node — `ImportFileAsNode` returns that node directly (§12) |

### Methods

| Method (helper) | Description |
|---|---|
| `GetNodes()` | Returns `ICAMAPIGeometryTreeNodeIterator` for a depth-first walk (§5) |
| `EnumerateNodes()` | Helper only: every node of the tree, depth first; each yielded node is disposed before the walk moves on |
| `FindByFullName(fullName)` | Find a node by its full name, as `ICAMAPIGeometryTreeNode.FullName` returns it |
| `Transform(nodeCom, matrix)` | Multiply the node by a `TST3DMatrix`. The IDL method returns `TResultStatus`; the helper throws on error |
| `ExportSelectedToSTL(fileName)` | Export selected nodes to STL |
| `ExportSelectedToOSD(fileName)` | Export selected nodes to OSD |
| `ExportSelectedToDXF(fileName)` | Export selected nodes to DXF |
| `ExportSelectedToStep(fileName)` | Export selected nodes to a STEP file (experimental) |
| `DeselectAll()` | Deselect all nodes, as a click on empty space of the view does: the view is redrawn and the change of the selection is reported, `ICamApiHandlerSelectionChanged` included |
| `DeleteNode(nodeCom)` | Delete a node with its children. Operation job assignments and the feature finder learn of it as after the Delete button; the selection and the copy buffer change only if they hold deleted nodes. Error, nothing deleted, when the node can only be deleted together with others: a predefined node, a body edge or vertex, a part of a CAD body, an undeletable sketch curve or point, a node of an old sketch |
| `SetVisibleByFullNames(fullNames, visible)` | Set `Visible` of every node named in the list (full names as `FindByFullName` takes them), with the same effect as setting it on each node: hiding or showing a folder does the same to the nodes under it, showing a node shows its parent folders too. The view is redrawn once for the whole list; a repeated name counts once, an empty list changes nothing. Error, nothing changed, when a name matches no node (the message lists such names) or, in the raw call, when the list is null. The helper takes `IEnumerable<string>` |
| `GetFaceListOfSelected()` | Returns `ICamApiFaceList` of selected face nodes |
| `AddGroup(nodeCom = null)` | Add an empty group node to the tree. The IDL argument is `Node`; the helper passes null when you omit it |
| `AddCadGroup(name, lcs = null)` | Add a CAD-typed group (a fresh GeCAD model) under the current node; the helper defaults `lcs` to identity. The axes of the LCS must be of unit length, mutually perpendicular and right-handed within 2e-4 (axes rounded to four decimals pass) — they are then stored made exact; otherwise an error is reported and no group is created. `name` becomes the `DisplayName` of the new node and is not checked against its siblings; the `Name` used in full paths is generated as "Design" plus a number (a number freed by deleting a group is not given again), so find the group by the `Name` or `FullName` of the returned node. An empty `name` shows the default caption "Design" plus the same number in the interface language. The returned node hosts an editable `ICadApiModel` — reach it with `AsCadModel()` from CADAPI.DotnetHelper |
| `AddScadDrawing(name, matrix = null, parent = null)` | Create a SCAD drawing (see [SCAD drawings](#scad-drawings) below) |
| `CreateNesting(sourceNodeCom)` | Create a nesting of the curves under a node (§20) |
| `RegisterHandler(ident, handler, events, out status)` | Raw only. Subscribe an event handler (currently `ICamApiHandlerSelectionChanged`); `ident` is your key for unregistering, `events` is an optional `IListString` filter of event names (empty list = every event the handler implements) |
| `UnregisterHandler(ident, out status)` | Raw only. Remove a previously registered handler by its `ident` |
| `SaveToEtalonReceiver(receiverCom)` | Save the model to an etalon receiver, to compare it in unit tests |

`AddCadGroup` is the entry point to the CAD axis (GeCAD) that sits on top of the geometry model: `modelCom.AddCadGroup("Fixtures")`. A node selected in the tree does not replace the given LCS and adds no sketch to the new group.

### Finding a node by name

```csharp
// fullName comes from nodeCom.FullName(), a picker result or a selection event
using var nodeCom = modelCom.FindByFullName(fullName);   // throws on error
```

### Applying a transformation

```csharp
// Shift a node by (100, 200, 0)
var shift = MatrixHelper.Identity();
shift.vT = new TST3DPoint { X = 100, Y = 200, Z = 0 };
modelCom.Transform(geomNodeCom, shift);
```

The example builds its matrices with `T3DMatrix.MakeShiftMatrix` / `MakeRotMatrix` from `Geometry.VecMatrLib`. See full example: [`Geometry/ExtensionUtilityGeometryModelNet/project/main/GeometryNodeTransformExample.cs`](../../Geometry/ExtensionUtilityGeometryModelNet/project/main/GeometryNodeTransformExample.cs)

### Exporting the selection

```csharp
modelCom.ExportSelectedToOSD(exportedFilePath);   // throws on error
```

See full example: [`Geometry/ExtensionUtilityGeometryModelNet/project/main/GeometryModelExportExample.cs`](../../Geometry/ExtensionUtilityGeometryModelNet/project/main/GeometryModelExportExample.cs)

> **Direct access (IDL):** `ExportSelectedToOSD` takes an `[out] TResultStatus*` parameter. The .NET helper wraps this and throws on error.

### Observing selection changes

Register a handler to be notified when the set of selected geometry nodes changes — both from interactive viewport picking and from programmatic `Selected` / `DeselectAll` calls. The handler object implements `ICamApiEventHandler` (the generic event-handler interface with `GetAsyncMode`, see [application.md](application.md)) together with `ICamApiHandlerSelectionChanged`. `AddedNodes` / `RemovedNodes` carry the `FullName` of the nodes that became / stopped being selected — resolve them via `FindByFullName`.

```csharp
class SelectionWatcher : ICamApiEventHandler, ICamApiHandlerSelectionChanged
{
    public bool GetAsyncMode(string interfaceUid) => true;

    public void SelectionChanged(string handlerIdent, IListString addedNodes, IListString removedNodes)
    {
        for (int i = 0; i < addedNodes.Count(); i++)
            Console.WriteLine("selected: " + addedNodes.Get(i));
    }
}

var watcher = new SelectionWatcher();
modelCom.Invoke(m =>
{
    m.RegisterHandler("my-watcher", watcher, new ListString(), out var status);   // empty list = all events
    if (status.Code == TResultStatusCode.rsError)
        throw new Exception(status.Description);
});
// ... later
modelCom.Invoke(m => m.UnregisterHandler("my-watcher", out var _));
```

`ListString` is the C# `IListString` implementation from `CAMAPI.DotnetHelper`.

### SCAD drawings

A geometry node can hold a SCAD drawing; its editing API is `IScadApiModel` (SCADAPI), not covered here.

| Member | Description |
|---|---|
| `ICAMAPIGeometryModel.AddScadDrawing(Parent, Name, Matrix, out status)` | Create a SCAD drawing with one plane under `Parent` (null means the model root). `Matrix` is the plane's rigid local XY-to-drawing transform in model units. Preserves the selection and the active drawing/plane; does not add a SCAD Undo step. `Name` becomes the `DisplayName` of the new node and is not checked against its siblings; the `Name` of the node, used in full paths, is generated as "Sketch" plus a number. Returns the new node. Helpers: `modelCom.AddScadDrawing(name, matrix = null, parent = null)` (identity when `matrix` is null; throws) and `TryAddScadDrawing(name, matrix, parent, out status)` |
| `ICAMAPIGeometryTreeNode.AsScadModel(out status)` | Raw only. The SCAD model of an existing drawing node. Ordinary nodes return null with a successful status; an unavailable SCAD bridge/core returns an error. Call on the application main thread |
| `ICAMAPIGeometryTreeNode.GetDrawingFolder()` | Folder where the Import button of the geometry panel puts a new drawing when this node is the active one (§4) |
| `ICAMAPIGeometryImporter.ImportDxfAsDrawing(...)` | Import a DXF file as a new SCAD drawing (§12) |

```csharp
using var drawingNodeCom = modelCom.AddScadDrawing("Plate");
using var scadCom = drawingNodeCom.InvokeAndWrap(node =>
    (node.AsScadModel(out var status), status));   // ComWrapper<IScadApiModel>
```

---

## 4. ICAMAPIGeometryTreeNode — tree navigation

Each node in the geometry tree exposes parent/child/sibling links, forming a classical linked-tree structure.

### Properties

| Property | Type | Access | Helper | Description |
|---|---|---|---|---|
| `Name` | `string` | R | `Name()` | Identifier the node was imported or created with; renaming does not change it |
| `DisplayName` | `string` | R | `DisplayName()` | Name as the user sees it in the geometry tree — what renaming changes. A node that has never been renamed may still show other text than `Name`: nodes ENCY generates have an English `Name` and show it in the language of the interface, IGES curves are named by their number ("7") and show "Curve7", and CAD groups and drawings added through this API show the name the client passed |
| `FullName` | `string` | R | `FullName()` | Full name of the node — the key `FindByFullName`, `SetVisibleByFullNames` and the selection event use |
| `Selected` | `bool` | R/W | `Selected()` / `SetSelected(v)` | Selection state. Setting it acts as selecting the node in the window: the view is redrawn and the change of the selection is reported, `ICamApiHandlerSelectionChanged` included |
| `Visible` | `bool` | R/W | `Visible()` / `SetVisible(v)` | Visibility state |
| `Parent` | `ICAMAPIGeometryTreeNode` | R | `Parent()` | Parent node (`null` for root) |
| `Child` | `ICAMAPIGeometryTreeNode` | R | `Child()` | First child node (`null` if none) |
| `Sibling` | `ICAMAPIGeometryTreeNode` | R | `Sibling()` | Next sibling node (`null` if none) |
| `GeometryEntity` | `ICAMAPIGeometryEntity` | R | `GeometryEntity()` | The geometry payload (§6) |

### Methods

| Method (helper) | Description |
|---|---|
| `SetDisplayName(value)` | Rename the node, the same way the name field of the geometry properties panel does. The node then shows this text in every language of the interface; `Name` does not change. The name must be unique among the siblings of the node, otherwise the rename is refused with an error (the helper throws) |
| `MoveTo(targetFolderCom, asCopy = false)` | Move the node into another folder of the same model tree, as dragging it in the model tree does, or copy it there with its whole sub-tree when `asCopy` is true, as Ctrl+C / Ctrl+V do. Returns the moved node or its copy, which becomes the last child of the target folder; a copied CAD group stays an editable CAD model. Fails when the target is not a folder or is the node itself or one of its children; a move also fails when the node is a predefined folder or the target already holds it, a copy when the node cannot be copied |
| `GetDrawingFolder()` | Folder where the Import button of the geometry panel puts a new drawing when this node is the active one: this node when it is a folder, otherwise its nearest parent folder. A node inside a CAD model or a sketch first leaves that subtree, because the subtree is rebuilt from its source. With no folder above, the model root. Pass it to `ImportDxfAsDrawing` (§12) |
| `AsCadModel()` | CADAPI.DotnetHelper: CAD content of a CAD-typed node (below) |
| `AsNesting()` | `NestingHelper`: the nesting of a nesting node, a null wrapper otherwise (§20) |
| `AsScadModel(out status)` | Raw only: the SCAD drawing of a drawing node, null otherwise ([SCAD drawings](#scad-drawings)) |

```csharp
using var folderCom = modelCom.FindByFullName(targetFolderFullName);
using var copyCom = nodeCom.MoveTo(folderCom, asCopy: true);
copyCom.SetDisplayName("Fixture copy");
```

### .NET helper

The `GeometryTreeNodeHelper` extension class provides typed wrappers for all properties, plus:

```csharp
// Enumerate only the direct children of a node.
// Each child is disposed by the enumerator after the loop body — do not dispose it yourself.
foreach (var childCom in nodeCom.EnumerateChildren())
    Console.WriteLine(childCom.Name());
```

### Rendering and tessellation

| Helper method | Type | Description |
|---|---|---|
| `DoubleNormal()` / `SetDoubleNormal(v)` | `bool` | Double-sided rendering — mill both sides of surfaces (vs. only the normal side) |
| `VisTol()` / `SetVisTol(v)` | `double` | Visual tessellation tolerance (lower = finer mesh) |
| `VisMeshU()` / `SetVisMeshU(v)` | `int` | Isoparametric curves shown in the U direction |
| `VisMeshV()` / `SetVisMeshV(v)` | `int` | Isoparametric curves shown in the V direction |

### User parameters on a node

Nodes carry free-form name/value parameters typed by `TCAMAPIGeomParamType` (`aptInteger`=0,
`aptReal`=1, `aptString`=2, `aptBoolean`=3; the enum lives in `CAMAPI.ResultStatus`). Values are
passed as strings. System parameters added by the engine or at import time cannot be overwritten
or deleted (the IDL reports an error, the helpers throw).

| Helper method | Description |
|---|---|
| `ParamsCount()` | Number of parameters on the node |
| `GetParamName(i)` / `GetParamValue(i)` / `GetParamType(i)` | Read parameter `0..ParamsCount-1` |
| `AddParam(name, type, value)` | Add or overwrite a user parameter |
| `DeleteParam(name)` | Remove a user parameter; `false` if it did not exist |

```csharp
nodeCom.AddParam("BatchNo", TCAMAPIGeomParamType.aptString, "A-17");
for (int i = 0; i < nodeCom.ParamsCount(); i++)
    Console.WriteLine($"{nodeCom.GetParamName(i)} = {nodeCom.GetParamValue(i)}");
```

### CAD content of a node

For a CAD-typed node, `nodeCom.AsCadModel()` (CADAPI.DotnetHelper) returns an `ICadApiModel`
for inspecting or mutating the CAD content; the wrapper is null (`IsNull`) for non-CAD nodes
(mesh, body, plain folders). This is the same CAD axis reached by
`ICAMAPIGeometryModel.AddCadGroup`. Sketches, extrude, cuts, fillets: [cad.md](cad.md).

---

## 5. Traversing the geometry tree

### Preferred approach: iterator + LINQ

`ICAMAPIGeometryTreeNodeIterator` performs a **depth-first** walk. The `AsEnumerable()` extension method from `GeometryTreeNodeIteratorHelper` wraps it as a standard `IEnumerable`, with correct COM disposal.

```csharp
using var iteratorCom = modelCom.GetNodes();

foreach (var nodeCom in iteratorCom.AsEnumerable())
{
    // nodeCom is a ComWrapper<ICAMAPIGeometryTreeNode>
    // It is automatically disposed after the loop body
    using var entityCom = nodeCom.GeometryEntity();
    if (!entityCom.IsNull && entityCom.EntityType() == TCAMAPIGeometryEntityType.etFace)
        Console.WriteLine(nodeCom.FullName());
}
```

`modelCom.EnumerateNodes()` (`GeometryModelHelper`) does the same walk without an explicit iterator.

The iterator interface and its helpers (`GeometryTreeNodeIteratorHelper`, same names):

| Method | Returns | Description |
|---|---|---|
| `MoveToChild()` | `bool` | Move down to first child; returns `false` if none |
| `MoveToSibling()` | `bool` | Move to next sibling; returns `false` if none |
| `MoveToParent()` | `bool` | Move up to parent; returns `false` at root |
| `Current()` | `ICAMAPIGeometryTreeNode` | Current node |
| `Reset()` | — | Reset to tree root |

### Manual low-level traversal (explicit MoveToChild / MoveToSibling)

When you need direct control of the iterator (instead of the `AsEnumerable()` wrapper above), call the iterator helpers one by one. This walk goes down the chain of first children, then over the siblings at that level — the pattern the example uses:

```csharp
using var iteratorCom = modelCom.GetNodes();

// descend along the first children
while (iteratorCom.MoveToChild()) { }

// walk all siblings at that level
do
{
    using var nodeCom = iteratorCom.Current();
    using var entityCom = nodeCom.GeometryEntity();
    if (!entityCom.IsNull && entityCom.EntityType() == TCAMAPIGeometryEntityType.etFace)
        Console.WriteLine(nodeCom.Name());
} while (iteratorCom.MoveToSibling());
```

See full example: [`Geometry/ExtensionUtilityGeometryModelNet/project/main/GeometryNodesIteratorExample.cs`](../../Geometry/ExtensionUtilityGeometryModelNet/project/main/GeometryNodesIteratorExample.cs)

### Collecting selected nodes

```csharp
var selectedNodes = new List<ComWrapper<ICAMAPIGeometryTreeNode>>();
foreach (var nodeCom in iteratorCom.AsEnumerable())
{
    if (nodeCom.Selected())
        selectedNodes.Add(nodeCom.TransferOwnership()); // take ownership away from the iterator
}
// ... use them, then dispose every wrapper in selectedNodes
```

See full example: [`Geometry/UtilityGeometryEntityReader/project/main/ExtensionGeometryEntityReader.cs`](../../Geometry/UtilityGeometryEntityReader/project/main/ExtensionGeometryEntityReader.cs)

---

## 6. ICAMAPIGeometryEntity — entity inspection

Each tree node carries one `ICAMAPIGeometryEntity`. The entity's `EntityType` property determines what additional interface is available.

```csharp
using var entityCom = nodeCom.GeometryEntity();   // ComWrapper<ICAMAPIGeometryEntity>
```

### ICAMAPIGeometryEntity properties

| Property | Type | Access | Helper | Description |
|---|---|---|---|---|
| `EntityClass` | `string` | R | `EntityClass()` | Internal class name string |
| `EntityType` | `TCAMAPIGeometryEntityType` | R | `EntityType()` | Discriminator enum (see §17) |
| `Color` | `int` | R/W | `Color()` / `SetColor(v)` | RGB color packed as integer. Setting it resets `ParentColor` to `false` |
| `ParentColor` | `bool` | R/W | `ParentColor()` / `SetParentColor(v)` | When `true`, the entity inherits its color from the parent group and `Color` returns the parent's color |
| `UpdateStamp` | `long` | R | `UpdateStamp()` | Monotonically increasing change counter |

Helper class: `GeometryEntityHelper`.

### GetBoundBox

```csharp
// The box is computed in the given LCS; identity gives model coordinates
var box = entityCom.GetBoundBox(MatrixHelper.Identity());   // throws on error
// box.Min and box.Max are TST3DPoint
```

> **Direct access (IDL):** `GetBoundBox(in LCS: TST3DMatrix, [out] TResultStatus*): TST3DBox`

### Specialised entity interfaces

The entity object also implements one of the following interfaces depending on `EntityType`. Query it with `AsInstanceOf<T>()` on the entity wrapper — it returns `null` when the interface is not implemented (a raw `node.GeometryEntity is ICamApiFaceGeometryEntity` cast inside `Invoke` does the same):

#### ICamApiCSGeometryEntity (etCS)

```csharp
using var csEntityCom = entityCom.AsInstanceOf<ICamApiCSGeometryEntity>();
if (csEntityCom != null)
{
    var matrix = csEntityCom.Matrix(); // TST3DMatrix — position/orientation (CSGeometryEntityHelper)
    Console.WriteLine($"CS origin: {matrix.vT.X}, {matrix.vT.Y}, {matrix.vT.Z}");
}
```

#### ICamApiFaceGeometryEntity (etFace)

```csharp
using var faceEntityCom = entityCom.AsInstanceOf<ICamApiFaceGeometryEntity>();
if (faceEntityCom != null)
{
    using var faceCom = faceEntityCom.Face();   // FaceGeometryEntityHelper
    // work with ICamApiFace — see §7
}
```

#### ICamApiCurveGeometryEntity (etCurve)

```csharp
using var curveEntityCom = entityCom.AsInstanceOf<ICamApiCurveGeometryEntity>();
if (curveEntityCom != null)
{
    using var curveCom = curveEntityCom.Curve();   // CurveGeometryEntityHelper
    Console.WriteLine($"Length: {curveCom.FullLen()}");
}
```

Helpers: `CSGeometryEntityHelper.Matrix`, `FaceGeometryEntityHelper.Face`, `CurveGeometryEntityHelper.Curve` — the returned `ICamApiFace` / `ICamApiCurve` is owned by a `ComWrapper`.

#### ICamApiPmiGeometryEntity (etPmi)

A PMI annotation or a thread of an imported model: cast the entity to `ICamApiPmiGeometryEntity` — helper `entityCom.AsPmiGeometryEntity()` (`PmiGeometryEntityHelper`, a null wrapper for an entity of another type). PMI has its own documentation page: [pmi.md](pmi.md). It also covers the other PMI members declared in `CAMAPI.GeomModel`: `ICamApiPmiDrawnText`, `ICamApiPmiAssociation`, `ICamApiPmiAssociationList`, `TCamApiPmiTextRole` and `TCamApiPmiAssociationRole`.

#### ICamApiImportedGeometryEntity (imported folder metadata)

A node that represents the root of an imported CAD model can be queried for the source file path and PLM metadata. This interface is implemented by the tree-node object itself (not reached through `GeometryEntity`), so the cast is performed on `ICAMAPIGeometryTreeNode`.

| Helper method | Returns | Description |
|---|---|---|
| `importedCom.CADModelLocalFileName()` | `string` | Absolute path of the source CAD file |
| `importedCom.ImportedFromPLM()` | `bool` | `true` if the model was imported from a PLM system |
| `importedCom.PLMObjectID()` | `string` | Identifier of the imported file in PLMManager (empty when `ImportedFromPLM` is false) |

```csharp
using var importedCom = nodeCom.AsInstanceOf<ICamApiImportedGeometryEntity>();
if (importedCom != null)
{
    string src = importedCom.CADModelLocalFileName();
    bool   plm = importedCom.ImportedFromPLM();
    string pId = importedCom.PLMObjectID();
}
```

Helper class: `ImportedGeometryEntityHelper` in `CAMAPI.DotnetHelper`.

See full entity-reading example: [`Geometry/UtilityGeometryEntityReader/project/main/ExtensionGeometryEntityReader.cs`](../../Geometry/UtilityGeometryEntityReader/project/main/ExtensionGeometryEntityReader.cs)

---

## 7. B-rep structure: Face, Loop, CoEdge

B-rep topology follows the standard **Face → Loop → CoEdge** hierarchy.

```
ICamApiFace
  └─ ICamApiLoop (outer + inner loops via GetNext chain)
       └─ ICamApiCoEdge (via CoEdges iterator)
            └─ ICamApiSurfaceCurve (trimming curve on surface)
```

### ICamApiFace

Obtained from `ICamApiFaceGeometryEntity.Face` or from `ICamApiFaceList`. Helper class: `FaceHelper` (helper names match the members below).

| Member | Description |
|---|---|
| `Surface` | The underlying `ICamApiSurface` |
| `Orientation` | `true` = face normal agrees with surface normal |
| `GetFirstLoop()` | First `ICamApiLoop`; chain via `loop.GetNext()` |
| `GetMesh(tol)` | Triangulate to `ICamApiMesh` at given tolerance |
| `GetNurbsForm()` | Return the face converted to NURBS representation (an `ICamApiFace`) |
| `IsCylindricalHole(tol, out center, out axis, out radius, out zMin, out zMax)` | Convenience test; `true` when the face is a cylindrical hole, with its center, axis direction, radius and Z range |
| `SurfaceKind` | Classified analytic kind of the surface — `TCamApiSurfaceKind` |
| `GetMinCurvatureRadius(tol)` | Minimum radius of curvature over the face, sampled within its UV bounds; `MaxFloat` for a planar face |
| `GetMaxCurvatureRadius(tol)` | Maximum radius of curvature of the iso-parametric curves sampled over the face — on a sphere this is the sphere radius. `MaxFloat` when no finite curved direction exists (planar face, or the straight direction of a cylinder or cone) |
| `GetPlane(out origin, out normal)` | If planar, returns a point on the plane and the unit normal; `true` when planar. The normal is that of the surface, without the orientation of the face — `ICamApiFaceEvaluator.GetNormalAt` gives it with the orientation |
| `GetCylinder(out center, out axis, out radius)` | If cylindrical, returns a point on the axis, the axis direction and the radius, recognized from the shape of the surface; `true` when cylindrical |
| `GetCone(out center, out axis, out radius, out halfAngle)` | If conical, returns apex, axis, base radius and half-angle (rad), recognized from the shape of the surface; `true` when conical |
| `GetSphere(out center, out radius, out isExact)` | If spherical, returns center and radius (always positive); `true` when spherical. A surface stored in the model as a sphere, moved or not, gives its own parameters (`isExact = true`); any other surface, an offset of a sphere too, gets them recognized from its shape (`isExact = false`) |
| `GetTorus(out center, out axis, out majorRadius, out minorRadius, out isExact)` | If toroidal, returns center, unit axis (its sign is arbitrary), radius of the circle of tube centers and tube radius (always positive); `true` when toroidal. A stored torus gives its own parameters (`isExact = true`); any other surface gets them recognized from its shape and is accepted when its points lie within 0.1 mm of the found torus |
| `CreateEvaluator()` | Create an `ICamApiFaceEvaluator` — nearest point and normal on this face (below) |

#### Enumerate all loops

```csharp
// Each loop is disposed by the enumerator when it moves on — do not dispose it yourself
foreach (var loopCom in faceCom.EnumerateLoops())
{
    bool isOuter = loopCom.IsOuter();
    // ...
}
```

#### Check for a cylindrical hole

```csharp
if (faceCom.IsCylindricalHole(0.01,
        out var center, out var axis, out var radius, out var zMin, out var zMax))
{
    Console.WriteLine($"Hole radius={radius}, axis=({axis.X},{axis.Y},{axis.Z})");
}
```

#### Analytic surface recognition

`SurfaceKind` classifies the face's underlying surface. The `Get*` methods then extract the analytic parameters for the matching kind (they return `false` when the face is not of that kind).

`TCamApiSurfaceKind` values: `skOther` = 0, `skPlanar` = 1, `skCylindrical` = 2, `skConical` = 3, `skSpherical` = 4, `skToroidal` = 5.

```csharp
switch (faceCom.SurfaceKind())
{
    case TCamApiSurfaceKind.skPlanar:
        faceCom.GetPlane(out var origin, out var normal);
        break;

    case TCamApiSurfaceKind.skCylindrical:
        faceCom.GetCylinder(out var center, out var axis, out var radius);
        break;

    case TCamApiSurfaceKind.skConical:
        faceCom.GetCone(out var apex, out var coneAxis, out var baseRadius, out var halfAngle);
        break;

    case TCamApiSurfaceKind.skSpherical:
        faceCom.GetSphere(out var sphereCenter, out var sphereRadius, out var sphereIsExact);
        break;

    case TCamApiSurfaceKind.skToroidal:
        faceCom.GetTorus(out var torusCenter, out var torusAxis,
            out var majorRadius, out var minorRadius, out var torusIsExact);
        break;
}

double rMin = faceCom.GetMinCurvatureRadius(0.01);   // MaxFloat for a plane
```

`FaceHelper` exposes `SurfaceKind`, `GetMinCurvatureRadius`, `GetMaxCurvatureRadius`, `GetPlane`, `GetCylinder`, `GetCone`, `GetSphere`, `GetTorus`.

#### Nearest point and normal — ICamApiFaceEvaluator

`faceCom.CreateEvaluator()` returns an evaluator bound to the face. It finds the point of the face nearest to a point of space and gives the face normal there.

- It holds **its own copy** of the face geometry, taken at creation: later changes of the face are not seen, and the evaluator stays usable after the face is gone.
- Call `CreateEvaluator` on the thread that owns the face; the evaluator itself may then be used on any **one** thread. It keeps the working data of a calculation inside, so each thread creates its own evaluator and uses it without locking — never share one between threads.
- `CreateEvaluator` returns null (an `IsNull` wrapper) for a face whose geometry cannot be copied.

| Member (helper) | Description |
|---|---|
| `FindNearestPoint(point, tol)` | Point of the face nearest to `point` (given in the coordinates of the face). When the projection onto the surface falls outside the bounds of the face, the nearest point of its boundary is taken. Helper returns `(bool Found, TST2DPoint UV)`; the raw method returns `bool` with `out UV` |
| `GetNormalAt(uv)` | Unit normal of the face at `uv` — the surface normal, reversed when the face is oriented against its surface (`ICamApiFace.Orientation` is `false`) |

```csharp
using var evaluatorCom = faceCom.CreateEvaluator();
if (!evaluatorCom.IsNull)
{
    var (found, uv) = evaluatorCom.FindNearestPoint(new TST3DPoint { X = 10, Y = 5, Z = 0 }, 0.001);
    if (found)
    {
        TST3DPoint normal = evaluatorCom.GetNormalAt(uv);
    }
}
```

Helper class: `FaceEvaluatorHelper`.

### ICamApiLoop

| Member (helper) | Description |
|---|---|
| `IsOuter()` | `true` for the outer (boundary) loop |
| `CoEdges()` | `ICamApiCoEdgeIterator` for the co-edges in this loop |
| `EnumerateCoEdges()` | Helper only: the co-edges of the loop as `IEnumerable` |
| `GetNext()` | Next loop on the same face (`null` after last) |
| `GetNurbsForm(needUVCurve)` | NURBS form of the loop boundary — `ICamApiAbstractNurbsCurve` (§9) |

Helper class: `LoopHelper`.

### ICamApiCoEdgeIterator

| Method | Returns | Description |
|---|---|---|
| `Next()` | `bool` | Move to the next co-edge |
| `Prev()` | `bool` | Move to the previous co-edge |
| `Current()` | `ICamApiCoEdge` | Current co-edge |
| `Reset()` | — | Back to the start |

These methods have no helpers — call them inside `Invoke`. `CoEdgeIteratorHelper.AsEnumerable()` walks the iterator with `Reset` / `Current` / `Next` and disposes each co-edge after the loop body; `loopCom.EnumerateCoEdges()` does the same without taking the iterator.

### ICamApiCoEdge

| Member (helper) | Description |
|---|---|
| `Geometry()` | `ICamApiSurfaceCurve` — the trimming curve on the surface |
| `Orientation()` | Whether the curve direction agrees with the loop traversal direction |
| `Edge()` | The underlying `ICamApiEdge` (3D curve) this co-edge runs along |

#### Iterate co-edges

```csharp
// Each co-edge is disposed by the enumerator after the loop body
foreach (var coEdgeCom in loopCom.EnumerateCoEdges())
{
    bool orientation = coEdgeCom.Orientation();
    using var curveCom = coEdgeCom.Geometry();
    var startPt = curveCom.StartPoint();
}
```

Helper classes: `FaceHelper`, `LoopHelper`, `CoEdgeHelper`, `CoEdgeIteratorHelper` in `CAMAPI.DotnetHelper`.

### ICamApiEdge

The 3D curve running between two vertices — the geometry a co-edge sits on (`coEdge.Edge()`). Geometry only; adjacency and convexity come from `ICamApiEdgeAnalyzer` (below).

| Property | Description |
|---|---|
| `StartPoint`, `EndPoint` | Edge endpoints in model space (`TST3DPoint`) |
| `Length` | Straight-line distance between the endpoints |

Helper: `EdgeHelper` (`StartPoint`, `EndPoint`, `Length`).

### ICamApiSurfaceCurve

A curve living on a surface (the 3D trim curve of a co-edge). Helper class: `SurfaceCurveHelper` (same names, as methods).

| Property/Method | Description |
|---|---|
| `TMin`, `TMax` | Parameter range |
| `StartPoint`, `EndPoint` | 3D start/end points |
| `StartNormal`, `EndNormal` | Surface normal at start/end |
| `StartTangent`, `EndTangent` | Curve tangent at start/end |
| `SaveToReceiver(receiver, tMin, tMax, tolerance)` | Read the curve between `tMin` and `tMax`, calling the `ICamApiAbstractCurveReceiver` methods at each point; `tolerance` drives the point spacing. The helper takes the receiver as `ComWrapper<ICamApiAbstractCurveReceiver>` |

### ICamApiFaceList

A flat list of faces, e.g. from `ICAMAPIGeometryModel.GetFaceListOfSelected()`. Helper class: `FaceListHelper` (`Count()`, `Face(i)`, `GetMesh(...)`).

```csharp
using var faceListCom = modelCom.GetFaceListOfSelected();

int count = faceListCom.Count();
for (int i = 0; i < count; i++)
{
    using var faceCom = faceListCom.Face(i);
    // ...
}
```

`GetMesh(index, tol, holeCappingSize, fromThread)` on `ICamApiFaceList` triangulates the i-th face; the IDL gives no further description of `HoleCappingSize` and `FromThread`.

### Edge adjacency and convexity — ICamApiEdgeAnalyzer

Imported CAM geometry has **no shared edges** between faces — each face carries its own trim curves, so there is no built-in "which two faces meet at this edge" relation. `ICamApiEdgeAnalyzer` reconstructs that: it matches coincident per-face edges within a tolerance and classifies each edge as convex / concave / smooth / boundary. Pass **all** faces of a solid so boundary (free) edges are detected correctly.

It is a singleton extension — resolve it via `EdgeAnalyzerHelper.GetSingleton()`.

| Interface | Member | Description |
|---|---|---|
| `ICamApiEdgeAnalyzer` | `CreateFaceList()` | Create an empty `ICamApiFaceListBuilder` |
| | `Build(faces, tolerance, out status)` | Analyze the face set → `ICamApiEdgeFaceInfoList` |
| `ICamApiFaceListBuilder` | `AddFace(face)` / `AddRange(faces)` | Accumulate faces. `AddFace` reports a failure (e.g. a nil face) in its `out TResultStatus`; the raw `Add(face)` has no status and fails with an opaque exception, so its helper is marked `[Obsolete]` |
| | `Build()` | Immutable `ICamApiFaceList` snapshot |
| | `Count`, `Face[i]`, `GetMesh(...)` | The builder is itself an `ICamApiFaceList` (it derives from it) |
| `ICamApiEdgeFaceInfoList` | `Count`, `Item[i]` | Per-edge results |
| | `GetByEdge(edge)` | Info for a given `ICamApiEdge` (endpoint match); null if none |
| `ICamApiEdgeFaceInfo` | `FaceA`, `FaceB` | The two adjacent faces; `FaceB` is null for a boundary edge |
| | `IsConvex`, `IsConcave`, `IsSmooth`, `IsBoundary` | Edge classification |

```csharp
using var analyzerCom = EdgeAnalyzerHelper.GetSingleton();

using var builderCom = analyzerCom.CreateFaceList();
builderCom.AddRange(faceListCom);              // ICamApiFaceList of the whole solid
using var facesCom = builderCom.Build();

using var edgeInfoListCom = analyzerCom.Build(facesCom, 0.001);
for (int i = 0; i < edgeInfoListCom.Count(); i++)
{
    using var infoCom = edgeInfoListCom.Item(i);
    if (infoCom.IsConcave())
    {
        using var faceACom = infoCom.FaceA();
        using var faceBCom = infoCom.FaceB();   // IsNull for a boundary edge
        // ... concave edge between faceA and faceB (fillet/pocket candidate)
    }
}
```

Helpers: `EdgeAnalyzerHelper`, `FaceListBuilderHelper`, `EdgeFaceInfoListHelper`, `EdgeFaceInfoHelper`.

### Shape descriptors — ICamApiShapeAnalyzer

Where `ICamApiEdgeAnalyzer` answers *how faces connect*, `ICamApiShapeAnalyzer` answers *what
a shape looks like numerically*: it computes **shape descriptors** — form characteristics of a
single face or a whole face set — intended for shape recognition and AI classification.

Also a singleton extension: `ShapeAnalyzerHelper.GetSingleton()`.

Descriptors come at two levels:

- **Level 1 — scale-dependent**: areas, volume, bounding box, centroid, curvature radii,
  face and edge counts. Real millimetres; two parts of the same shape and different size
  differ here.
- **Level 2 — scale-invariant**: ratios, normalized inertia, sphericity, distance histogram.
  Dimensionless, so the same shape at any size gives the same numbers. This is what
  `GetVector()` packs for a classifier.

| Method | Description |
|---|---|
| `CreateFaceList()` | Empty `ICamApiFaceListBuilder` (same builder as the edge analyzer) |
| `BuildFaceInfo(face, tolerance)` | Descriptor of one face → `ICamApiShapeFaceInfo`. Throws on error |
| `BuildBodyInfo(faces, tolerance)` | Descriptor of a face set → `ICamApiShapeBodyInfo`. Throws on error |

`tolerance` drives tessellation, curvature sampling and edge matching — the same value used
for the edge analyzer is a reasonable choice.

**`ICamApiShapeFaceInfo`** — level 1: `Area` (on the tessellation at the build tolerance),
`BoxMin`, `BoxMax`, `MinCurvatureRadius`, `MaxCurvatureRadius`, `LoopCount` (1 = simple face,
≥2 = face with holes), `SurfaceKind`; level 2: `CurvatureRatio` (≈1 when the face bends alike in
both directions like a sphere or plane, ≈0 when one direction is straight like a cylinder or
cone), `GetNormalizedInertia(out moments)` (principal moments of the face area divided by the
largest, ascending); feature vector: `VectorSchemaVersion`, `VectorSize`, `VectorValue[i]`.

**`ICamApiShapeBodyInfo`** — level 1: `IsClosed`, `Volume`, `TotalArea`, `BoxMin`, `BoxMax`,
`Centroid` (volume-weighted for a closed shell, surface-area-weighted otherwise), `FaceCount`,
`GetFaceCountByKind(kind)`, `ConvexEdgeCount`, `ConcaveEdgeCount`, `SmoothEdgeCount`,
`BoundaryEdgeCount`, `GetPrincipalInertia(out moments, out axis1, out axis2, out axis3)`;
level 2: `Sphericity` (exactly 1 for a ball), `GetNormalizedInertia(out moments)`,
`DistanceHistogramBinCount` / `DistanceHistogramBin[i]` (the bins sum to 1); feature vector:
`VectorSchemaVersion`, `VectorSize`, `VectorValue[i]`.

The helpers turn the out-parameter and indexed members into plain calls:
`GetNormalizedInertia()` returns the moments, `GetVector()` and `GetDistanceHistogram()` return
`double[]`.

```csharp
using var analyzerCom = ShapeAnalyzerHelper.GetSingleton();

using var builderCom = analyzerCom.CreateFaceList();
builderCom.AddRange(faceListCom);            // ALL faces of the solid
using var facesCom = builderCom.Build();

using var bodyCom = analyzerCom.BuildBodyInfo(facesCom, 0.001);
if (bodyCom.IsClosed())
    Console.WriteLine($"volume {bodyCom.Volume():0.##}, sphericity {bodyCom.Sphericity():0.###}");

// Scale-invariant feature vector for a classifier
double[] vector = bodyCom.GetVector();
int schema = bodyCom.VectorSchemaVersion();

// Per-face descriptor
using var faceInfoCom = analyzerCom.BuildFaceInfo(faceCom, 0.001);
if (faceInfoCom.SurfaceKind() == TCamApiSurfaceKind.skCylindrical)
    Console.WriteLine($"cylinder R≈{faceInfoCom.MinCurvatureRadius():0.###}");
```

> **Always check `VectorSchemaVersion` before feeding `GetVector()` to a trained model** — the
> vector's meaning and order are versioned, and a classifier trained on one version must not
> consume another.

> **Pass every face of the solid to `BuildBodyInfo`.** Closedness, boundary-edge count and
> volume are derived from the set you hand in — a partial set silently reports as an open
> shell with `Volume = 0`.

> Curvature radii return `MaxFloat` (not infinity, not an error) where there is no finite
> curved direction — a planar face, or the straight direction of a cylinder or cone. Guard for
> that before using them in arithmetic.

> `Volume`, `Sphericity` and the volume-based inertia are meaningless for an open face set:
> volume and sphericity read `0`, and inertia falls back to surface-area weighting.

> `GetDistanceHistogram()` is estimated from a fixed-size sample of the tessellation, so
> identical shapes agree closely rather than bit-exactly — compare with a tolerance.

Helpers: `ShapeAnalyzerHelper`, `ShapeFaceInfoHelper`, `ShapeBodyInfoHelper` (the last two
wrap the indexed `VectorValue` / `DistanceHistogramBin` properties as plain `double[]`).

---

## 8. ICamApiSurface — underlying surface

Each `ICamApiFace` owns one `ICamApiSurface`. The primary use is to obtain the NURBS representation.

```csharp
using var surfaceCom = faceCom.Surface();
using var nurbsCom = surfaceCom.GetNurbsForm();   // SurfaceHelper

int uDegree = nurbsCom.Degree(0);
int uCount = nurbsCom.CPCount(0), vCount = nurbsCom.CPCount(1);
for (int u = 0; u < uCount; u++)
    for (int v = 0; v < vCount; v++)
    {
        TST3DPoint cp = nurbsCom.ControlPoint(u, v);
        double w = nurbsCom.ControlWeight(u, v);
    }
```

### ICamApiNurbsSurface

The NURBS definition of a surface, taken from `ICamApiSurface.GetNurbsForm`. **Read-only:** the IDL declares the properties writable, but writing any of them is an error. The direction index is 0 for U and 1 for V; control points are in model coordinates; an index out of range is an error.

| IDL property | Helper (`NurbsSurfaceHelper`) | Description |
|---|---|---|
| `Degree[i]` | `Degree(direction)` | Polynomial degree in direction i |
| `IsClosed[i]` | `IsClosed(direction)` | Closed flag in direction i |
| `IsRational` | `IsRational()` | Rational (NURBS, weighted) vs. non-rational (B-spline) |
| `KnotCount[i]` | `KnotCount(direction)` | Number of knots in direction i |
| `Knot[i, j]` | `Knot(direction, index)` | Knot j (0..`KnotCount[i]`-1) in direction i |
| `CPCount[i]` | `CPCount(direction)` | Control point count in direction i |
| `ControlPoint[i, j]` | `ControlPoint(uIndex, vIndex)` | Control point (0,0)..(`CPCount[0]`-1, `CPCount[1]`-1) as `TST3DPoint` |
| `ControlWeight[i, j]` | `ControlWeight(uIndex, vIndex)` | Weight of that control point; 1 for a plain B-spline |

> **Direct access:** two-index properties are reached in C# as `get_Knot(i, j)`, `get_ControlPoint(i, j)`, `get_ControlWeight(i, j)`; one-index ones as `get_Degree(i)` etc.

---

## 9. ICamApiCurve and ICamApiCurve5D

### ICamApiCurve

A parametric 3D curve with knot-point access and arc-length operations. Helper class: `CurveHelper` — note that the helpers drop the underscore of the `Get_*` methods.

| IDL member | Helper | Description |
|---|---|---|
| `QntP` | `QntP()` | Number of knot points |
| `KnotPoint[i]` | `KnotPoint(i)` | i-th knot point (`TST3DPoint`) |
| `TMin`, `TMax` | `TMin()`, `TMax()` | Parameter range |
| `FullLen` | `FullLen()` | Total arc length |
| `IsClosed` | `IsClosed()` | Closed curve flag |
| `Box` | `Box()` | Bounding box (`TST3DBox`) |
| `Get_Point(t)` | `GetPoint(t)` | Evaluate position at parameter `t` |
| `Get_UnitTangent(t, isForward)` | `GetUnitTangent(t, isForward)` | Normalized tangent at `t` |
| `Get_Len(t1, t2)` | `GetLen(t1, t2)` | Arc length between `t1` and `t2` |
| `FindNearestPoint(p, t1, t2)` | `FindNearestPoint(p, t1, t2)` | Parameter of closest point on `[t1,t2]` to `p` |
| `LenToParameter(len)` | `LenToParameter(len)` | Convert arc length to parameter |
| `MakeStepByLen(t, step, out residual, out status)` | — (raw only) | Move `step` (arc length) along the curve from `t`; returns the new parameter. `residual` is the distance left untraveled when the step runs past the end of the curve, 0 when the step was completed |
| `SavePartToReceiver(receiver, t1, t2, tol)` | `SavePartToReceiver(receiverCom, t1, t2, tol)` | Discretise `[t1,t2]` into a polyline |
| `Inverse()` | `Inverse()` | Reverse curve direction in-place |

```csharp
// MakeStepByLen has no helper
double tNext = curveCom.Invoke(c =>
{
    var t = c.MakeStepByLen(c.TMin, 5.0, out var residual, out var status);
    if (status.Code == TResultStatusCode.rsError)
        throw new Exception(status.Description);
    return t;
});
```

#### Sampling a curve as a polyline

```csharp
// Implement ICamApiAbstractCurveReceiver to collect points
class PolylineReceiver : ICamApiAbstractCurveReceiver
{
    public List<TST3DPoint> Points = new();
    public void StartCurve3D(TST3DPoint p) => Points.Add(p);
    public void CutTo3D(TST3DPoint p) => Points.Add(p);
    public void StopCurve(bool isClosed) { }
}

var receiver = new PolylineReceiver();
curveCom.Invoke(c => c.SavePartToReceiver(receiver, c.TMin, c.TMax, 0.01));
```

#### NURBS form of a curve

`GetNurbsForm()` lives on `ICamApiAbstractCurve` — the curve type returned by curve model items and by `ICamApiAbstractCurveList`. Query it from a curve wrapper; `AsInstanceOf` returns `null` when the object does not implement it:

```csharp
using var abstractCurveCom = curveCom.AsInstanceOf<ICamApiAbstractCurve>();
if (abstractCurveCom != null)
{
    using var nurbsCom = abstractCurveCom.InvokeAndWrap(c => c.GetNurbsForm());
    // nurbsCom is ComWrapper<ICamApiAbstractNurbsCurve>
    int degree = nurbsCom.Invoke(n => n.Degree);
}
```

### ICamApiAbstractNurbsCurve

No helper — read it through `Invoke`. Also returned by `ICamApiLoop.GetNurbsForm(needUVCurve)`.

| Property | Description |
|---|---|
| `Degree` | Polynomial degree |
| `Is3d` | True if 3D, false if 2D (UV) |
| `IsRational` | True for NURBS, false for B-spline |
| `KnotCount` | Total knot count |
| `Knot[i]` | i-th knot value |
| `CPCount` | Control point count |
| `CP[i]` | i-th control point (`TST3DPoint`) |
| `CW[i]` | i-th weight |

### ICamApiAbstractCurveList

`Count` and `Curve[i]` (`ICamApiAbstractCurve`) — returned by curves-array model items (`GetCurveList(lcs)`).

### ICamApiCurve5D

An optional interface, also implemented by curve objects, that exposes 5-axis tool-axis information. It is also the type of `ICamApiCurve5DModelItem.Curve` (model former items).

```csharp
using var curve5DCom = curveCom.AsInstanceOf<ICamApiCurve5D>();
if (curve5DCom != null)
{
    var pt5D = curve5DCom.Get_Point5D(curve5DCom.TMin()); // TST5DPoint — position + tool axis
}
```

Helper class: `Curve5DHelper` — besides `Get_Point5D(t)` it repeats every `CurveHelper` method on a `ComWrapper<ICamApiCurve5D>` (they cast to `ICamApiCurve` and throw `InvalidOperationException` if the object is not one).

### ICamApiAbstractCurveReceiver

The callback a curve is read into — implemented by your code and passed to `ICamApiCurve.SavePartToReceiver`, `ICamApiSurfaceCurve.SaveToReceiver` or `ICMAPITurnGeneratrixExtractor.Receiver`. No helper: it is your own class.

| Method | Description |
|---|---|
| `StartCurve3D(p)` | The first point of a spatial curve |
| `CutTo3D(p)` | Adds a line segment to the spatial curve, ending at `p` |
| `StopCurve(isClosed)` | Completes the construction of the curve |

### ICamApiCurveArcsReceiver

An extended receiver that can accept arc segments in addition to line segments. Implement both `ICamApiAbstractCurveReceiver` and `ICamApiCurveArcsReceiver` to receive full arc-accurate output.

| Method | Description |
|---|---|
| `ArcTo3D(pc, ep, R)` | Arc in the XY plane from the current point to `ep` around center `pc`; signed radius `R`: positive = counterclockwise, negative = clockwise |
| `AddCircle(pc, R)` | Full 360-degree circle in the XY plane around `pc`; it starts and ends at the last given point. Signed radius as above |

---

## 10. ICamApiMesh — triangulated representation

A triangulated mesh obtained from `ICamApiFace.GetMesh(tol)` or `ICamApiFaceList.GetMesh(...)`.

| Method | Description |
|---|---|
| `GetVertexCount()` | Total number of vertices |
| `GetTriangleCount()` | Total number of triangles |
| `GetVertex(i)` | `TST3DPoint` for the i-th vertex |
| `GetTriangle(i)` | `TST3IPoint` — three vertex indices for the i-th triangle |
| `GetTriangleNormal(i)` | `TST3DPoint` — normal of the i-th triangle |

```csharp
using var meshCom = faceCom.GetMesh(0.05); // tolerance in model units

int vtxCount  = meshCom.GetVertexCount();
int triCount  = meshCom.GetTriangleCount();

for (int i = 0; i < triCount; i++)
{
    var tri = meshCom.GetTriangle(i);    // .X .Y .Z are indices into the vertex array
    var n   = meshCom.GetTriangleNormal(i);
    var v0  = meshCom.GetVertex(tri.X);
}
```

Helper class: `MeshHelper` in `CAMAPI.DotnetHelper` (same method names).

`ICamApiMeshList` is a plain list of meshes: `Count` and `Mesh[i]` (helper `MeshListHelper`: `Count()`, `Mesh(i)`).

---

## 11. ICamApiCoordinateSystem

Two things carry coordinate systems:

- nodes of the geometry tree with `EntityType == etCS` — their entity implements `ICamApiCSGeometryEntity` with a read-only `Matrix` (§6);
- the project's list of named coordinate systems, `ICamApiProject.CoordinateSystems` → `ICamApiListCoordinateSystem` (helper `projectCom.CoordinateSystems()`), whose items are `ICamApiCoordinateSystem`.

### ICamApiCoordinateSystem properties

| Property | Type | Access | Helper | Description |
|---|---|---|---|---|
| `Name` | `string` | R | `Name()` | Unique name |
| `Parent` | `ICamApiCoordinateSystem` | R | `Parent()` | Parent CS (`null` = global) |
| `Matrix` | `TST3DMatrix` | R/W | `Matrix()` / `SetMatrix(m)` | Matrix relative to the global CS. The axes must be of unit length, mutually perpendicular and right-handed within 2e-4 (axes rounded to four decimals pass) — they are then stored made exact; otherwise an error is reported and the matrix is not changed |
| `Color` | `int` | R/W | `Color()` / `SetColor(v)` | Display color |

### ICamApiListCoordinateSystem

Manages the collection of named coordinate systems of the project.

| Member (helper) | Description |
|---|---|
| `Count()` | Number of CS in the list |
| `CoordinateSystem(index)` | Access by zero-based index (IDL: indexed property `CoordinateSystem[Index]`) |
| `Add(name, matrix, parentName)` | Add a new CS and return it. The matrix axes are checked as for `Matrix` above; a bad matrix is an error and no system is added |
| `Remove(name)` | Remove a CS by name |
| `GetByName(name)` | Find a CS by name |
| `GetActive()` | The active CS — only one CS of the list is active (IDL: read-only property `GetActive`) |
| `SetActive(name)` | Make a CS active |

```csharp
using var listCsCom = projectCom.CoordinateSystems();

var matrix = MatrixHelper.Identity();
matrix.vT = new TST3DPoint { X = 0, Y = 0, Z = 50 };
using (var csCom = listCsCom.Add("MyCS", matrix, ""))   // throws on error
    Console.WriteLine(csCom.Name());
listCsCom.SetActive("MyCS");

using var activeCom = listCsCom.GetActive();
var origin = activeCom.Matrix().vT;   // translation part
```

Helper classes: `CoordinateSystemHelper` and `ListCoordinateSystemHelper` in `CAMAPI.DotnetHelper`.

See full example: [`Geometry/ExtensionUtilityLCSCreatorNet/project/main/ExtensionLCSCreator.cs`](../../Geometry/ExtensionUtilityLCSCreatorNet/project/main/ExtensionLCSCreator.cs)

---

## 12. ICAMAPIGeometryImporter — importing files

The importer is obtained from the active project or from `ICAMAPIGeomLibrary.CreateGeometryImporter()`.

```csharp
// Obtain from project (most common in extensions)
using var importerCom = projectCom.GeomImporter();
```

### ICAMAPIGeometryImporter members

| Member (helper) | Description |
|---|---|
| `GeometryModel()` / `SetGeometryModel(modelCom)` | R/W — the target `ICAMAPIGeometryModel` |
| `ImportFileAsNode(filePath, targetFolder, showDialog)` | Import the file into the `targetFolder` folder and return the node of the imported file. `targetFolder = ""` → the current folder. `showDialog = true` shows the import file window; otherwise errors come back in the status (the helper throws) instead of message boxes. Importing a file into its own node again refreshes that node, as in CAM, so the same node is returned. In a windowed CAM call `RefreshGeomModelView()` on the main form ([ui.md](ui.md)) afterwards to show the result |
| `ImportDxfAsDrawing(dxfFilePath, targetFolderCom = null)` | Import a DXF file as a new SCAD drawing (below) |
| `ImportFile(filePath, targetFolder, showDialog)` | **Deprecated** — use `ImportFileAsNode`, it returns the imported node. The helper is marked `[Obsolete]` |

### Basic import

```csharp
using var importerCom = projectCom.GeomImporter();
using var importedCom = importerCom.ImportFileAsNode(@"C:\models\part.igs", "", false);
Console.WriteLine(importedCom.FullName());
```

### Import with dialog

Pass `showDialog: true` to let the user configure format-specific options:

```csharp
using var importedCom = importerCom.ImportFileAsNode(filePath, "", showDialog: true);
```

### Importing into another model

```csharp
// Set a different target model (standalone usage)
importerCom.SetGeometryModel(anotherModelCom);
using var importedCom = importerCom.ImportFileAsNode(filePath, "SubFolder", false);
```

### DXF as a SCAD drawing

`ImportDxfAsDrawing` imports a DXF file as a new SCAD drawing, the same way the Import button of the geometry panel does: dimensions, annotations, hatches, texts, blocks and the sheet frame stay in the drawing, lines are joined into contours, and only the main part line goes to machining, each line and arc of a contour as a curve of its own. The drawing goes into the target folder (null means the model root) and is named after the file, with a number when the name is taken. File units are converted to the project's units. No dialogs; the active node, the selection and the active drawing stay. It returns the drawing node — `AsScadModel` gives its SCAD model ([SCAD drawings](#scad-drawings)).

Error, nothing created, when the file is missing or has no geometry SCAD can import, SCAD is not loaded, the license has no DXF import, or the target folder is not a folder of this model or lies inside a CAD model or a drawing.

```csharp
// Place the drawing where the Import button would: GetDrawingFolder of the active node
using var activeCom = modelCom.ActiveNode();
using var folderCom = activeCom.IsNull ? null : activeCom.GetDrawingFolder();
using var drawingNodeCom = importerCom.ImportDxfAsDrawing(@"C:\drawings\plate.dxf", folderCom);
```

Helper class: `GeometryImporterHelper` in `CAMAPI.DotnetHelper`.

See full example: [`Geometry/ExtensionUtilityGeometryImporterNet/project/main/ExtensionGeometryImporter.cs`](../../Geometry/ExtensionUtilityGeometryImporterNet/project/main/ExtensionGeometryImporter.cs) (it still calls the deprecated `ImportFile`)

> **Direct access (IDL):** `ImportFile` returns a `TResultStatus` by value; `ImportFileAsNode` and `ImportDxfAsDrawing` take an `[out] TResultStatus*`. The helpers throw on `rsError`.

---

## 13. ICamApiGeomPicker — interactive picking

The geometry picker shows a dialog that lets the user select nodes from the geometry tree. `Show()` returns at once; the result is delivered through the `OnClose` callback.

The picker is created as a system extension (not through `ICAMAPIGeomLibrary`):

```csharp
using var geomPickerCom = SystemExtensionFactory.CreateExtension<ICamApiGeomPicker>(
    "Extension.GeomPicker");
```

### ICamApiGeomPicker members

| Member | Description |
|---|---|
| `AvailableEntityTypes` | R/W — entity types the picker may return: a bitmask of `TGeometryEntityTypeFlag` values (type `SetOfTCAMAPIGeometryEntityType`, a `ushort` in .NET) |
| `OnClose` | R/W — an `ICamApiGeomPickerOnClose` callback implementation, called when the user closes the window |
| `Show()` | Display the picker dialog (non-blocking; result arrives via callback) |
| `Title` | R/W — window title of the dialog; empty string keeps the default |
| `ButtonCount` | Number of customizable buttons |
| `ButtonType[i]` | R — role of the button at index i — `TCamApiGeomPickerButton` |
| `ButtonCaption[i]`, `ButtonHint[i]` | R/W per-button caption / tooltip; empty string keeps the default |
| `ButtonVisible[i]`, `ButtonEnabled[i]` | R/W per-button visibility / enabled state; default `true` |

`TCamApiGeomPickerButton` values: `gpbOk` = 0 (confirm, Ok), `gpbCancel` = 1 (cancel, Close), `gpbClear` = 2 (clear the list), `gpbDelete` = 3 (delete an item).

#### Customizing the dialog

Set `Title` and tweak buttons before `Show()`. `GeomPickerHelper` finds a button by its role, so you don't index by position:

```csharp
geomPickerCom.SetTitle("Pick faces to protect");
geomPickerCom.SetButtonCaption(TCamApiGeomPickerButton.gpbOk, "Protect");
geomPickerCom.SetButtonVisible(TCamApiGeomPickerButton.gpbClear, false);
geomPickerCom.SetButtonHint(TCamApiGeomPickerButton.gpbDelete, "Remove from list");
```

Helper: `GeomPickerHelper` — `Title`/`SetTitle`, `ButtonCount`, `ButtonType(i)`, `FindButton(type)` (index, or -1 when there is no such button), getters `ButtonCaption(i)` / `ButtonVisible(i)` / `ButtonEnabled(i)` / `ButtonHint(i)`, and `SetButton{Caption,Visible,Enabled,Hint}` overloads keyed by index or by `TCamApiGeomPickerButton` (the by-role overloads do nothing when the button is not found). `AvailableEntityTypes`, `OnClose` and `Show()` have no helper — set them inside `Invoke`, as below.

### ICamApiGeomPickerOnClose

Implement this interface to receive the user's selection:

```csharp
class MyOnClose : ICamApiGeomPickerOnClose
{
    public void OnConfirm(IListString selectedItems)
    {
        // selectedItems contains the FullName strings of selected nodes
        for (int i = 0; i < selectedItems.Count(); i++)
            Console.WriteLine(selectedItems.Get(i));
    }

    public void OnCancel()
    {
        Console.WriteLine("User cancelled");
    }
}
```

### Full picker usage

```csharp
if (geomPickerCom.IsNull)
    throw new Exception("Could not create picker");

geomPickerCom.Invoke(picker =>
{
    // Allow faces and edges
    picker.AvailableEntityTypes = (ushort)(
        TGeometryEntityTypeFlag.etfFace | TGeometryEntityTypeFlag.etfEdge);

    picker.OnClose = new MyOnClose();
    picker.Show();
});

// The extension must implement IExtensionLazyUnloadable and not unload
// until OnConfirm or OnCancel has been called.
```

See full example: [`Geometry/ExtensionUtilityGeometryPickerNet/project/main/ExtensionGeometryPicker.cs`](../../Geometry/ExtensionUtilityGeometryPickerNet/project/main/ExtensionGeometryPicker.cs)

> Note: because `Show()` is non-blocking, the hosting extension must implement `IExtensionLazyUnloadable` and set `CanUnload = true` only inside the callback.

---

## 14. IExtensionGeomModelNodePopup — context menu

This extension point lets an extension add items to the right-click context menu that appears when the user right-clicks a node in the 3D model tree.

### Registration

Implement `IExtensionGeomModelNodePopup` in your extension class (namespace `CAMAPI.GeometryModelForm`) and register it under the `geom_model_node_popup` entry point — see [extension-entry-points.md](../general/extension-entry-points.md) and the example's `NodeFullNameAlert.settings.json`:

```csharp
public class MyPopupExtension : IExtension, IExtensionGeomModelNodePopup
{
    public IExtensionInfo? Info { get; set; }

    public void Build(IExtensionGeomModelNodePopupBuildContext context,
                      out TResultStatus resultStatus)
    {
        resultStatus = default;
        context.NodePopup.AddItem(
            "MyAction",          // unique identifier
            "Do something",      // visible caption (empty string = separator)
            true,                // enabled
            new MyOnClicked(),
            out resultStatus);
    }
}
```

### IExtensionGeomModelNodePopupBuildContext

| Property | Description |
|---|---|
| `SelectedNode` | The selected node in the geometry tree (`ICAMAPIGeometryTreeNode`) |
| `ActiveProject` | The currently active project (`ICamApiProject`) |
| `NodePopup` | The `ICamApiGeomModelNodePopup` to add items to |

### ICamApiGeomModelNodePopup

All methods carry an `out TResultStatus`.

| Method | Description |
|---|---|
| `AddItem(name, caption, enabled, onClicked)` | Add a visible menu item; an empty caption adds a separator |
| `GetItems()` | Returns `IListString` of item names in their original order |
| `GetItem(name)` | Find an existing item by its unique name → `ICamApiGeomModelNodePopupItem`; `null` if not found |
| `Clear()` | Remove all items |

### ICamApiGeomModelNodePopupItem

| Property | Access | Description |
|---|---|---|
| `Name` | R | Unique name of the item (for identification) |
| `Caption` | R | Caption of the item (empty string = separator) |
| `Enabled` | R | Whether the item is enabled (a disabled item can still be visible) |
| `OnClicked` | R/W | The `ICamApiGeomModelNodePopupItemOnClicked` handler |

### Handling a click

`OnItemClicked` receives an `IExtensionGeomModelNodePopupItemOnClickedContext` with `SelectedNode`, `ActiveProject` and `PopupItem` (the clicked `ICamApiGeomModelNodePopupItem` — use its `Name` when one handler serves several items).

```csharp
public class MyOnClicked : ICamApiGeomModelNodePopupItemOnClicked
{
    public void OnItemClicked(
        IExtensionGeomModelNodePopupItemOnClickedContext context,
        out TResultStatus resultStatus)
    {
        resultStatus = default;
        using var nodeCom = ComWrapper.Create(context.SelectedNode);
        Console.WriteLine("Clicked: " + nodeCom.FullName());
    }
}
```

See full example: [`GeometryModelNodePopup/NodeFullNameAlert/project/main/`](../../GeometryModelNodePopup/NodeFullNameAlert/project/main/)

---

## 15. ICMAPITurnGeneratrixExtractor — lathe generatrix

Extracts the generatrix (profile) curve from a geometry node representing a turned part. Obtained from `ICAMAPIGeomLibrary.CreateTurnGeneratrixExtractor()`.

### Properties

| Property | Type | Description |
|---|---|---|
| `Receiver` | `ICamApiAbstractCurveReceiver` | Receiver that collects the output polyline |
| `Tolerance` | `double` | Chord tolerance for generatrix approximation |
| `SewTolerance` | `double` | Tolerance for joining adjacent curve segments |
| `NeedJoinCurves` | `bool` | Whether to merge adjacent segments into one curve |
| `TurnAxis` | `TST5DPoint` | Rotation axis (position + direction) |
| `NeedCloseToAxis` | `bool` | Whether to extend the profile to the rotation axis |

### Methods

| Method | Description |
|---|---|
| `MakeGeneratrixForNode(node, out status)` | Make the turn generatrix for a geometry node; the curves go to `Receiver` |

### Usage

No helper beyond `geomLibCom.CreateTurnGeneratrixExtractor()` — set the properties and call the method through `Invoke`:

```csharp
using var extractorCom = geomLibCom.CreateTurnGeneratrixExtractor();
extractorCom.Invoke(e =>
{
    e.Tolerance = 0.01;
    e.TurnAxis = myAxis;          // TST5DPoint
    e.Receiver = myReceiver;      // your ICamApiAbstractCurveReceiver
});
geomNodeCom.Invoke(node =>
    extractorCom.Invoke(e =>
    {
        e.MakeGeneratrixForNode(node, out var status);
        if (status.Code == TResultStatusCode.rsError)
            throw new Exception(status.Description);
    }));
```

---

## 16. Export helpers

### ICamApiFacesToTriangulatedFilesConverter

Converts a `ICamApiFaceList` to STL or OSD without requiring node selection. Obtained from `ICAMAPIGeomLibrary.CreateFacesToTriangulatedFilesConverter()` (standalone).

| Member (helper) | Description |
|---|---|
| `Tolerance()` / `SetTolerance(v)` | Chord tolerance for tessellation |
| `Color()` / `SetColor(v)` | Color to embed in output file |
| `SaveFacesToSTL(facesCom, fileName)` | Write faces to STL (throws on error) |
| `SaveFacesToOSD(facesCom, fileName)` | Write faces to OSD (throws on error) |

Helper class: `FacesToTriangulatedFilesConverterHelper`.

```csharp
using var converterCom = geomLibCom.InvokeAndWrap(lib =>
    lib.CreateFacesToTriangulatedFilesConverter());

converterCom.SetTolerance(0.05);
converterCom.SaveFacesToSTL(faceListCom, @"C:\out\part.stl");
```

Inside an extension, the export example creates the converter through the class factory singleton (`ICamApiClassFactory`, namespace `CAMAPI.ResultStatus`):

```csharp
using var classFactoryCom = SystemExtensionFactory.GetSingletonExtension<ICamApiClassFactory>("Extension.Global.ClassFactory");
using var converterCom = classFactoryCom.InvokeAndWrap(factory =>
    factory.CreateObjectOfClass("TFacesToTriangulatedFilesConverter") as ICamApiFacesToTriangulatedFilesConverter);
```

See full example: [`Project/ExtensionUtilityExportInformationNet/project/main/ExtensionUtilityExportInformation.cs`](../../Project/ExtensionUtilityExportInformationNet/project/main/ExtensionUtilityExportInformation.cs)

---

## 17. Entity type reference

### TCAMAPIGeometryEntityType enum

| Value | Name | Specialised interface |
|---|---|---|
| 0 | `etGroup` | — (container node only) |
| 1 | `etPoint` | — |
| 2 | `etCurve` | `ICamApiCurveGeometryEntity` → `ICamApiCurve` |
| 3 | `etMesh` | — |
| 4 | `etFace` | `ICamApiFaceGeometryEntity` → `ICamApiFace` |
| 5 | `etVertex` | — |
| 6 | `etEdge` | — |
| 7 | `etCS` | `ICamApiCSGeometryEntity` (matrix only) |
| 8 | `etPmi` | `ICamApiPmiGeometryEntity` — PMI annotation or thread of an imported model |
| 9 | `etView` | — (view) |

### TGeometryEntityTypeFlag bitmask

Used in `ICamApiGeomPicker.AvailableEntityTypes` (type `SetOfTCAMAPIGeometryEntityType`, a WORD — cast the combined flags to `ushort`):

| Flag | Value | Meaning |
|---|---|---|
| `etfGroup` | 1 | |
| `etfPoint` | 2 | |
| `etfCurve` | 4 | |
| `etfMesh` | 8 | |
| `etfFace` | 16 | |
| `etfVertex` | 32 | |
| `etfEdge` | 64 | |
| `etfCS` | 128 | |
| `etfPmi` | 256 | |
| `etfView` | 512 | |

---

## 18. ICamApiGeometryModelSketcher — creating primitives

The sketcher creates simple geometry (points, lines, normal lines, polylines, splines, planar
curves of lines and arcs) in the **Job** geometry sub-tree — the same content a user would draw
by hand with the Point / Line / Normal / Polyline / Spline buttons of the model-window sketch
toolbar. It is not a separate object: the geometry model itself implements
`ICamApiGeometryModelSketcher`, so obtain it by QueryInterface from the model wrapper.

```csharp
using var modelCom = projectCom.CAMAPIGeomModel();
using var sketcherCom = modelCom.InvokeAndWrap(m => m as ICamApiGeometryModelSketcher);
```

Helper class: `GeometryModelSketcherHelper`. `AddPoint` / `AddLine` / `AddNormalLine` return the
created `ICAMAPIGeometryTreeNode` (dispose it); the `Start*` methods return a builder whose
`Finish()` returns the node. All of them throw on engine error.

| Helper method | Creates |
|---|---|
| `AddPoint(x, y, z)` | A single point |
| `AddLine(p1, p2)` | A line segment between two `TST3DPoint` |
| `AddNormalLine(origin, endPoint)` | A "normal line" anchored at `origin`, ending at `endPoint` — the line of the Normal toolbar button, meant to be drawn along a surface normal and shown differently from a plain line |
| `StartPolyline()` | Begins a polyline — returns an `ICamApiSpatialCurveBuilder` |
| `StartSpline()` | Begins a smooth spline through the knots — returns an `ICamApiSpatialCurveBuilder` |
| `StartPlanarCurve(startPoint, lcs)` | Begins a planar curve of lines and arcs — returns an `ICamApiPlanarCurveBuilder` (below). Always takes its CS explicitly; `TargetCS` is ignored |

### Sketching in a local coordinate system

By default all coordinates are **Global**. To sketch in a local CS instead — on a machined
face, in a workpiece CS — there are two ways:

**`TargetCS`** sets a *sticky* CS applied to every subsequent `AddPoint`, `AddLine`,
`AddNormalLine`, `StartPolyline` and `StartSpline`. The matrix maps sketch-local coordinates
to world, the same convention as `ICamApiCoordinateSystem.Matrix`; identity means Global.
`SetTargetCS` accepts either a raw `TST3DMatrix` or a `ComWrapper<ICamApiCoordinateSystem>`.

```csharp
sketcherCom.SetTargetCS(csCom);                          // everything below is CS-local
using (var ptCom = sketcherCom.AddPoint(0, 0, 0)) { }    // origin of that CS
```

**One-shot variants** — pass the CS as an extra last argument and `TargetCS` is neither read
nor changed. Each sketch method has two such overloads, taking a `TST3DMatrix` or a
`ComWrapper<ICamApiCoordinateSystem>`:

| Helper overload | Creates |
|---|---|
| `AddPoint(x, y, z, cs)` | Point in `cs` |
| `AddLine(p1, p2, cs)` | Line in `cs` |
| `AddNormalLine(origin, endPoint, cs)` | Normal line in `cs` |
| `StartPolyline(cs)` | Polyline builder whose knots are in `cs` |
| `StartSpline(cs)` | Spline builder whose knots are in `cs` |

```csharp
using var ptCom = sketcherCom.AddPoint(0, 0, 0, csCom);   // TargetCS untouched
```

> The underlying IDL methods are `AddPointInCS`, `AddLineInCS`, `AddNormalLineInCS`,
> `StartPolylineInCS`, `StartSplineInCS` — the helpers expose them as overloads of the plain
> names instead.

> `TargetCS` is **sticky state on the sketcher**, which is the geometry model itself — so it
> stays until you set it back. Prefer the one-shot overloads for occasional geometry, or
> restore the previous matrix (`GetTargetCS()`) when you are done.

### Multi-knot curves — ICamApiSpatialCurveBuilder

`StartPolyline` / `StartSpline` return a builder; append knots, then `Finish()` to commit the
curve into the tree and receive its node. Helper class: `SpatialCurveBuilderHelper`.

| Helper method | Description |
|---|---|
| `AddKnot(p)` | Append a knot `TST3DPoint` (throws on error). At least one knot is required before `Finish` |
| `Finish()` | Commit accumulated knots; returns the new node. The builder is exhausted afterwards — further calls return an error |
| `TryAddKnot(p, out status)` / `TryFinish(out status)` | Non-throwing variants exposing the raw `TResultStatus` |

```csharp
using var sketcherCom = modelCom.InvokeAndWrap(m => m as ICamApiGeometryModelSketcher);

// Simple primitives
using (var ptCom = sketcherCom.AddPoint(0, 0, 0)) { }
using (var lineCom = sketcherCom.AddLine(
    new TST3DPoint { X = 0, Y = 0, Z = 0 },
    new TST3DPoint { X = 50, Y = 0, Z = 0 })) { }

// A polyline built from several knots
using var builderCom = sketcherCom.StartPolyline();
builderCom.AddKnot(new TST3DPoint { X = 0,  Y = 0,  Z = 0 });
builderCom.AddKnot(new TST3DPoint { X = 50, Y = 0,  Z = 0 });
builderCom.AddKnot(new TST3DPoint { X = 50, Y = 50, Z = 0 });
using var polylineNodeCom = builderCom.Finish();
```

### Lines and arcs in a plane — ICamApiPlanarCurveBuilder

`StartPlanarCurve(startPoint, lcs)` begins a planar curve at `startPoint`, given in `lcs`; the
curve lies in the XY plane of `lcs` at the Z of `startPoint`. Pass `MatrixHelper.Identity()` for
Global coordinates (a second overload takes a `ComWrapper<ICamApiCoordinateSystem>`). The axes of
`lcs` must be of unit length, mutually perpendicular and right-handed within 2e-4, otherwise an
error is reported. Segment points are `TST2DPoint` X/Y in that plane, and every segment starts
where the previous one ends. Points closer than ten increments of the project precision count as
one point. `Finish()` commits the whole curve to the Job geometry sub-tree as one node; the curve
is closed when its last segment ends at the start point. Helper class: `PlanarCurveBuilderHelper`.

| Helper method | Description |
|---|---|
| `LineTo(endPoint)` | Line segment from the current point to `endPoint`, which must differ from the current point |
| `ArcTo(endPoint, center, counterClockwise)` | Circular arc from the current point to `endPoint` around `center`, counterclockwise around Z of the builder CS when `counterClockwise` is true. The radius is the distance from `center` to the current point; `endPoint` must lie on that circle and differ from the current point |
| `AddCircle(center, counterClockwise)` | Full circle around `center` from the current point back to it, counterclockwise around Z of the builder CS when `counterClockwise` is true |
| `Finish()` | Commit the segments (at least one is required); returns the new node. The builder is exhausted afterwards — further calls return an error |
| `TryLineTo`, `TryArcTo`, `TryAddCircle`, `TryFinish` | Non-throwing variants with an extra `out TResultStatus` |

```csharp
// A 40 x 20 slot with round ends, in the global XY plane at Z = 0
using var slotBuilderCom = sketcherCom.StartPlanarCurve(
    new TST3DPoint { X = 0, Y = 0, Z = 0 }, MatrixHelper.Identity());
slotBuilderCom.LineTo(new TST2DPoint { X = 40, Y = 0 });
slotBuilderCom.ArcTo(new TST2DPoint { X = 40, Y = 20 }, new TST2DPoint { X = 40, Y = 10 }, true);
slotBuilderCom.LineTo(new TST2DPoint { X = 0, Y = 20 });
slotBuilderCom.ArcTo(new TST2DPoint { X = 0, Y = 0 }, new TST2DPoint { X = 0, Y = 10 }, true);
using var slotNodeCom = slotBuilderCom.Finish();   // closed: ends at the start point
```

---

## 19. ICamApiPointSnapper — snapping points to faces

The point snapper projects measured 3D points onto the nearest position on a set of faces —
the building block for probing / measurement alignment. It is a **singleton system
extension**, obtained through its helper (no direct `CAMAPI.TechSolvers` reference needed).

```csharp
using var snapperCom = PointSnapperHelper.GetSingleton(); // ICamApiPointSnapper
```

Helper class: `PointSnapperHelper`. The snapper hands out two lightweight mutable collections:

| Helper method | Returns | Description |
|---|---|---|
| `CreateFaceList()` | `ComWrapper<ICamApiFaceListBuilder>` | An empty, mutable face list builder to fill with target faces |
| `CreatePointList()` | `ComWrapper<ICamApiPoint3DList>` | An empty point list |
| `FindNearestOnFaces(faces, points, tolerance)` | `TST3DPoint[]` | For each input point, the nearest position on any face — result `[i]` corresponds to input `[i]`. `faces` is an `ICamApiFaceList` |
| `FindNearestOnFacesRaw(...)` | `ComWrapper<ICamApiPoint3DList>` | Same, but returns the COM list (caller owns it) |

`ICamApiPoint3DList` (helper `Point3DListHelper`): `Count()`, `Item(i)`, `Add(point)`.
`ICamApiFaceListBuilder` (helper `FaceListBuilderHelper`) accumulates faces via
`AddFace(face)` / `AddRange(faceList)` and produces the immutable `ICamApiFaceList` snapshot
`FindNearestOnFaces` expects with `Build()`.

```csharp
using var snapperCom = PointSnapperHelper.GetSingleton();

using var facesBuilderCom = snapperCom.CreateFaceList();
facesBuilderCom.AddRange(selectedFacesCom);   // e.g. modelCom.GetFaceListOfSelected()
using var facesCom = facesBuilderCom.Build();  // immutable ICamApiFaceList snapshot

using var pointsCom = snapperCom.CreatePointList();
pointsCom.Add(new TST3DPoint { X = 10.2, Y = 4.8, Z = 0.1 });
pointsCom.Add(new TST3DPoint { X = 22.0, Y = 4.9, Z = 0.0 });

TST3DPoint[] snapped = snapperCom.FindNearestOnFaces(facesCom, pointsCom, tolerance: 0.5);
// snapped[i] is the closest on-surface position to the i-th measured point
```

> **Direct access (IDL):** `ICamApiPointSnapper`, `ICamApiFaceListBuilder`, and
> `ICamApiPoint3DList` live in `CAMAPI.TechSolvers`. `FindNearestOnFaces` carries an
> `out TResultStatus` that the helper checks for you.

---

## 20. ICamApiNesting — nesting of flat parts

The nesting of a geometry tree node — the same thing the nesting window edits and runs. Its parts
are closed contours (with their holes) taken from the curves of a source node; copies of them are
laid out on sheets. The result is saved with the project.

```
ICAMAPIGeometryModel.CreateNesting(sourceNode) → nesting node
  └─ node.AsNesting() → ICamApiNesting
       ├─ GetSheet(i) / AddSheet()   → ICamApiNestingSheet
       ├─ GetPart(i)                 → ICamApiNestingPart
       ├─ GetPlacement(i)            → ICamApiNestingPlacement   (a placed copy)
       └─ GetIgnoredContour(i)       → ICamApiNestingIgnoredContour
```

- **`CreateNesting(sourceNode)`** works as the nesting button: the parts are the curves of the
  source node and of the nodes under it. The new nesting node goes inside the source node and the
  active node stays; nothing is run yet. A contour the nesting cannot read is skipped — the status
  stays `rsSuccess` and its `Description` says so; `GetIgnoredContour` lists such contours.
- **`AsNesting()`** returns the nesting of a nesting node (made by the nesting window or by
  `CreateNesting`); a null wrapper for any other node.
- Changes go to the node at once; the result curves under the node are rebuilt after a run and
  after a change that drops results or sheets.
- **While the nesting window is open, every change and run is an error.** While a run is in
  progress, every call to any nesting and to the objects taken from it is an error except
  `CancelRun`, `IsRunning` and `RunProgress`.
- A sheet, part, placement or ignored contour object is valid until the nesting is changed by
  anything but that object; then every call on it is an error — take it again.

Helper class: `NestingHelper` — `modelCom.CreateNesting(sourceNodeCom)`, `nodeCom.AsNesting()`,
and on the nesting `GetSheet(i)`, `AddSheet()`, `RemoveSheet(i)`, `GetPart(i)`,
`GetIgnoredContour(i)`, `Run(autoAddSheets)`, `RunSheet(sheetIndex, keepPlaced, autoAddSheets)`,
`CancelRun()`, `GetPlacement(i)`, all throwing on error. Properties have no helpers — read and set
them inside `Invoke`.

### ICamApiNesting

| Member | Access | Description |
|---|---|---|
| `Quality` | R/W | `TCamApiNestingQuality` — the Quality row of the nesting window |
| `CopiesMultiplier` | R/W | Every part requests its `Quantity` times this, not less than 1 |
| `MakeSheetProfile` | R/W | Add the profile of each sheet to the result curves |
| `CombineParts` | R/W | Combine the contours lying inside each other into parts with holes |
| `Rotation` | R/W | `TCamApiNestingRotation` — the Rotation row of the nesting window |
| `MirrorParts` | R/W | Allow mirrored copies of the parts |
| `PartsInHoles` | R/W | Allow parts in the holes of other parts |
| `Material` | R/W | Material of the sheets, one name for the whole nesting; the nesting itself does not read it |
| `Thickness` | R/W | Thickness of the sheets, project units: setting it sets every sheet; -1 when the sheets differ |
| `SheetCount`, `GetSheet(i)` | R | Sheets |
| `AddSheet()` | | Add a sheet of the last sheet's size |
| `RemoveSheet(i)` | | Remove a sheet; its copies go back to the unnested ones. The last sheet is not removed |
| `PartCount`, `GetPart(i)` | R | Parts |
| `IgnoredContourCount`, `GetIgnoredContour(i)` | R | Contours left out of the parts |
| `PlacementCount`, `GetPlacement(i)` | R | Placed copies on all sheets |
| `AllPartsFit` | R | Every requested copy is placed |
| `UnnestedCopyCount` | R | Number of requested copies not placed |
| `Run(autoAddSheets)` | | Run the nesting, the same as the Run button: every sheet from scratch with the whole order; pinned copies stay. With `autoAddSheets` new sheets take what is left, and empty sheets are removed |
| `RunSheet(sheetIndex, keepPlaced, autoAddSheets)` | | Run one sheet: "Re-run sheet", or with `keepPlaced` "Nest the rest" (the copies on the sheet stay, the unnested ones are added). With `autoAddSheets` empty sheets are removed afterwards. Runs as `Run` does |
| `CancelRun()` | | Stop the running run from another thread; the sheets keep what was laid out |
| `IsRunning` | R | A run is in progress |
| `RunProgress` | R | Progress of the step being calculated, 0..1. A run over several sheets starts it anew on each sheet and, at the qualities with a strip pass after the sheets, on that pass; between steps it holds the last value. 0 when no run is in progress |

> **Threading of `Run` / `RunSheet`:** the call returns when the run is over. It calculates in the
> calling thread on a copy and puts the result on the node in the **main thread**. Call it from a
> background thread to keep CAM responsive, and **do not block the main thread waiting for that
> thread, or the run never ends.** A failed run, or one whose nesting was changed or removed
> meanwhile, leaves the node as it was and returns an error.

`TCamApiNestingQuality`: `nqFastest` = 0, `nqBalanced` = 1, `nqHigh` = 2 (the sheets are compacted
all together after they are laid out), `nqMaximum` = 3 (the longest run).

`TCamApiNestingRotation`: `nrOff` = 0 (parts are not rotated), `nrStep90` = 1, `nrStep180` = 2,
`nrStep45` = 3, `nrFree` = 4 (any angle).

### ICamApiNestingSheet

Changing the size, the margin or the gap drops the sheet's result and its pinned copies; a refused
value is an error. All lengths are in project units.

| Property | Access | Description |
|---|---|---|
| `Index` | R | Index of the sheet in the nesting |
| `Length`, `Width` | R/W | Sheet size |
| `Height` | R/W | Thickness of the sheet |
| `Margin` | R/W | Margin from the sheet edge |
| `TechGap` | R/W | Technological gap between parts |
| `HasResult` | R | The sheet has been run and holds its result |
| `MaterialUse` | R | Material use of the used strip of the sheet, a fraction |
| `OverallUse` | R | Material use of the whole usable sheet, a fraction; -1 when unknown |
| `UsedLength` | R | Length of the used strip of the sheet |
| `Seconds` | R | Duration of the sheet's run, seconds |
| `RemnantArea` | R | Area of the largest empty rectangle of the sheet, square project units |
| `PlacedCount` | R | Number of copies placed on the sheet |

### ICamApiNestingPart

| Property | Access | Description |
|---|---|---|
| `Index` | R | Index of the part in the nesting |
| `Caption` | R | Name of the part |
| `Quantity` | R/W | The part's own number of copies; 0 leaves the part out of the nesting |
| `RequestedQuantity` | R | Copies requested: `Quantity` times the copies multiplier of the nesting |
| `PlacedQuantity` | R | Copies placed on all sheets |
| `UnnestedQuantity` | R | Copies requested but not placed |
| `Id` | R | `long` id of the part, saved with the project: it stays when the contours of the parts are edited and is given anew when the parts are formed anew, as by `CombineParts` |

### ICamApiNestingPlacement

A placed copy: the part turned by `AngleDeg`, mirrored when `Mirrored`, and moved to (`X`, `Y`) in
the sheet's coordinates.

| Property | Access | Description |
|---|---|---|
| `PartIndex` | R | Index of the placed part |
| `SheetIndex` | R | Index of the sheet the copy lies on |
| `X`, `Y` | R | Position of the copy on the sheet, project units |
| `AngleDeg` | R | Rotation of the copy, degrees |
| `Mirrored` | R | The copy is mirrored |
| `Manual` | R/W | Pin: every run of the sheet keeps the copy where it is and nests the others around it |
| `PartId` | R | `ICamApiNestingPart.Id` of the placed part |

### ICamApiNestingIgnoredContour

`Caption` (name of the contour), `Reason` (why it was left out), `Closed` (the contour is closed).
Valid until the nesting is changed.

### Example

```csharp
using var modelCom = projectCom.CAMAPIGeomModel();
using var sourceCom = modelCom.FindByFullName(contoursFolderFullName);
using var nestingNodeCom = modelCom.CreateNesting(sourceCom);
using var nestingCom = nestingNodeCom.AsNesting();

nestingCom.Invoke(n =>
{
    n.Quality = TCamApiNestingQuality.nqBalanced;
    n.Rotation = TCamApiNestingRotation.nrStep90;
    n.CopiesMultiplier = 2;
});
using (var sheetCom = nestingCom.GetSheet(0))
    sheetCom.Invoke(s => { s.Length = 2000; s.Width = 1000; s.Margin = 10; s.TechGap = 5; });

// On a background thread — never on the main thread, and never block the main thread on it
nestingCom.Run(autoAddSheets: true);

int placedCount = nestingCom.Invoke(n => n.PlacementCount);
for (int i = 0; i < placedCount; i++)
{
    using var placementCom = nestingCom.GetPlacement(i);
    var (sheet, x, y, angle) = placementCom.Invoke(p => (p.SheetIndex, p.X, p.Y, p.AngleDeg));
}
```

---

## 21. ICAMAPIGeometryObjectsVO — node under the mouse

One visual object draws the whole geometry model of the project, so the face, curve or point
under the mouse is not a visual object of its own — it is the **highlighted node** of that object.
`ICAMAPIGeometryObjectsVO` is the geometry aspect of a visual object: query it from an
`ICamApiVisualObject` (for example `ICamApiViewManager.HighlightedObject`); other visual objects
do not implement it.

| Member | Description |
|---|---|
| `HighlightedNode` | Node of the geometry tree highlighted under the mouse, or `null` when none is |

Helpers (`ViewManagerHelper`): `visualObjectCom.AsGeometryObjects()` (`null` when the object does
not draw the geometry model) and `geometryObjectsCom.HighlightedNode()`. Viewports and the view
manager: [ui.md](ui.md).

```csharp
// appCom is a ComWrapper<ICamApiApplication>
using var mainFormCom = appCom.MainForm();
using var viewPortCom = mainFormCom.MainViewPort();
using var managerCom = viewPortCom.GetViewManager();
using var objectCom = managerCom.HighlightedObject();
using var geometryObjectsCom = objectCom.IsNull ? null : objectCom.AsGeometryObjects();
if (geometryObjectsCom != null)
{
    using var nodeCom = geometryObjectsCom.HighlightedNode();
    if (!nodeCom.IsNull)
        Console.WriteLine("Under the mouse: " + nodeCom.FullName());
}
```
