# Geometry — ENCY CAM IPC

This document describes the IPC (inter-process communication) variants of the geometry interfaces. The IPC layer mirrors the CAMAPI geometry domain but is designed for use in out-of-process extensions that communicate with the ENCY CAM host over an IPC channel.

**Read the CAMAPI geometry reference first:** [`../api/geometry.md`](../api/geometry.md). This document focuses exclusively on the differences between the IPC and API layers.

---

## Table of contents

1. [Overview of IPC differences](#1-overview-of-ipc-differences)
2. [ICamIpcGeomLibrary — factory](#2-icamipcgeomlibrary--factory)
3. [ICamIpcGeometryModel — model root](#3-icamipcgeometrymodel--model-root)
4. [ICamIpcGeometryTreeNode and iterator](#4-icamipcgeometrytreenode-and-iterator)
5. [ICamIpcGeometryEntity and subtypes](#5-icamipcgeometryentity-and-subtypes)
6. [ICamIpcFace, ICamIpcLoop, ICamIpcCoEdge](#6-icamipcface-icamipcloop-icamipccoedge)
7. [ICamIpcSurface and ICamIpcNurbsSurface](#7-icamipcsurface-and-icamipcnurbssurface)
8. [ICamIpcCurve and related interfaces](#8-icamipccurve-and-related-interfaces)
9. [ICamIpcMesh](#9-icamipcmesh)
10. [ICamIpcCoordinateSystem](#10-icamipccoordinatesystem)
11. [ICamIpcGeometryImporter](#11-icamipcgeometryimporter)
12. [ICamIpcTurnGeneratrixExtractor — lathe generatrix](#12-icamipcturngeneratrixextractor--lathe-generatrix)
13. [ICamIpcGeometryModelSketcher — creating primitives](#13-icamipcgeometrymodelsketcher--creating-primitives)
14. [ICamIpcNesting — nesting of a node](#14-icamipcnesting--nesting-of-a-node)
15. [ICamIpcPmiGeometryEntity — PMI annotations](#15-icamipcpmigeometryentity--pmi-annotations)

---

## 1. Overview of IPC differences

Most IPC interfaces have two systematic additions compared to their CAMAPI counterparts:

### GetInstanceId()

IPC interfaces expose a `GetInstanceId(): string` method. This returns a unique runtime identifier for the COM proxy object. It is used internally by the IPC transport to route calls to the correct host-side object. You do not normally need to call this from extension code. `ICamIpcCurve`, `ICamIpcCurve5D`, `ICamIpcMeshList` and the callback interface `ICamIpcHandlerSelectionChanged` do not have it.

### TExecuteContext parameter

Many methods that perform a blocking or stateful operation in the host process carry an extra `[in, out] TExecuteContext*` parameter where the CAMAPI method has an `out TResultStatus` or nothing.

**CAMAPI (in-process):**
```csharp
var iterator = model.GetNodes(out var status);
```

**CAMIPC (out-of-process):**
```csharp
var executeContext = new TExecuteContext();
var iterator = model.GetNodes(ref executeContext);
if (executeContext.ResultStatus.Code == TResultStatusCode.rsError)
    throw new Exception(executeContext.ResultStatus.Description);
```

`TExecuteContext` is passed by reference. It carries the execution settings going in and the result status coming back for the IPC round-trip — create a fresh one per call or group of calls, see [`connection.md`](connection.md#texecutecontext). The `CAMIPC.DotnetHelper` extension methods (`GeometryModelHelper`, `GeometryTreeNodeHelper`, …) create it and throw on `rsError`.

Some IPC members have no context and report a refusal by throwing — for example `AddParam`, `DeleteParam`, `SetDisplayName` and `MoveTo` of a tree node, where CAMAPI returns an `out TResultStatus`.

### Naming convention

| CAMAPI interface | CAMIPC interface |
|---|---|
| `ICAMAPIGeometryModel` | `ICamIpcGeometryModel` |
| `ICAMAPIGeometryTreeNode` | `ICamIpcGeometryTreeNode` |
| `ICAMAPIGeometryTreeNodeIterator` | `ICamIpcGeometryTreeNodeIterator` |
| `ICAMAPIGeometryEntity` | `ICamIpcGeometryEntity` |
| `ICamApiCSGeometryEntity` | `ICamIpcCSGeometryEntity` |
| `ICamApiFaceGeometryEntity` | `ICamIpcFaceGeometryEntity` |
| `ICamApiCurveGeometryEntity` | `ICamIpcCurveGeometryEntity` |
| `ICamApiPmiGeometryEntity` | `ICamIpcPmiGeometryEntity` |
| `ICamApiPmiDrawnText` / `ICamApiPmiAssociationList` / `ICamApiPmiAssociation` | `ICamIpcPmiDrawnText` / `ICamIpcPmiAssociationList` / `ICamIpcPmiAssociation` |
| `ICamApiHandlerSelectionChanged` | `ICamIpcHandlerSelectionChanged` |
| `ICAMAPIGeomLibrary` | `ICamIpcGeomLibrary` |
| `ICAMAPIGeometryImporter` | `ICamIpcGeometryImporter` |
| `ICamApiGeometryModelSketcher` | `ICamIpcGeometryModelSketcher` |
| `ICamApiSpatialCurveBuilder` | `ICamIpcSpatialCurveBuilder` |
| `ICamApiPlanarCurveBuilder` | `ICamIpcPlanarCurveBuilder` |
| `ICamApiNesting` | `ICamIpcNesting` |
| `ICamApiNestingSheet` / `ICamApiNestingPart` | `ICamIpcNestingSheet` / `ICamIpcNestingPart` |
| `ICamApiNestingPlacement` / `ICamApiNestingIgnoredContour` | `ICamIpcNestingPlacement` / `ICamIpcNestingIgnoredContour` |
| `ICamApiFace` | `ICamIpcFace` |
| `ICamApiFaceEvaluator` | `ICamIpcFaceEvaluator` |
| `ICamApiLoop` | `ICamIpcLoop` |
| `ICamApiCoEdge` | `ICamIpcCoEdge` |
| `ICamApiCoEdgeIterator` | `ICamIpcCoEdgeIterator` |
| `ICamApiEdge` | `ICamIpcEdge` |
| `ICamApiSurface` | `ICamIpcSurface` |
| `ICamApiNurbsSurface` | `ICamIpcNurbsSurface` |
| `ICamApiCurve` | `ICamIpcCurve` |
| `ICamApiCurve5D` | `ICamIpcCurve5D` |
| `ICamApiAbstractCurve` | `ICamIpcAbstractCurve` |
| `ICamApiAbstractNurbsCurve` | `ICamIpcAbstractNurbsCurve` |
| `ICamApiAbstractCurveReceiver` | `ICamIpcAbstractCurveReceiver` |
| `ICamApiCurveArcsReceiver` | `ICamIpcCurveArcsReceiver` |
| `ICamApiMesh` | `ICamIpcMesh` |
| `ICamApiMeshList` | `ICamIpcMeshList` |
| `ICamApiCoordinateSystem` | `ICamIpcCoordinateSystem` |
| `ICamApiListCoordinateSystem` | `ICamIpcListCoordinateSystem` |
| `ICMAPITurnGeneratrixExtractor` | `ICamIpcTurnGeneratrixExtractor` |
| `ICamApiFaceList` | `ICamIpcFaceList` |
| `ICamApiFaceListBuilder` | `ICamIpcFaceListBuilder` |
| `ICamApiEdgeAnalyzer` / `ICamApiEdgeFaceInfoList` / `ICamApiEdgeFaceInfo` | `ICamIpcEdgeAnalyzer` / `ICamIpcEdgeFaceInfoList` / `ICamIpcEdgeFaceInfo` |
| `ICamApiShapeAnalyzer` / `ICamApiShapeFaceInfo` / `ICamApiShapeBodyInfo` | `ICamIpcShapeAnalyzer` / `ICamIpcShapeFaceInfo` / `ICamIpcShapeBodyInfo` |
| `ICamApiSurfaceCurve` | `ICamIpcSurfaceCurve` |
| `ICamApiAbstractCurveList` | `ICamIpcAbstractCurveList` |
| `TCamApiSurfaceKind` (`skOther`, `skPlanar`, …) | `TCamIpcSurfaceKind` (`skIpcOther`, `skIpcPlanar`, …) |

No IPC counterpart: `ICamApiImportedGeometryEntity`, `ICamApiFacesToTriangulatedFilesConverter`, the etalon interfaces, `ICAMAPIGeometryObjectsVO`, `ICamApiGeomPicker`, the node popup extension interfaces, and the point snapper (`ICamApiPointSnapper`, `ICamApiPoint3DList`). `ICamIpcGeometryModelForm` exists but has no members.

Enumerations are not duplicated: the IPC interfaces use the CAMAPI types `TCAMAPIGeometryEntityType` (`EntityType`), `TCAMAPIGeomParamType` (node parameters), `TCamApiNestingQuality`, `TCamApiNestingRotation`, `TCamApiPmiTextRole` and `TCamApiPmiAssociationRole` directly. The only IPC-specific enumeration of this domain is `TCamIpcSurfaceKind`.

The IPC helper set is smaller than the CAMAPI one: the sections below name the helpers that exist; everything else is called raw through `Invoke`.

---

## 2. ICamIpcGeomLibrary — factory

Mirrors `ICAMAPIGeomLibrary`. The same properties (`HideUserMessages`, `VisTolerancePercent`, `SearchFontFolder`) are present with identical semantics.

Key differences:

| CAMAPI method | CAMIPC equivalent | Change |
|---|---|---|
| `CreateGeometryModel(out status)` | `CreateGeometryModel(ref ctx)` | `TResultStatus` replaced by `TExecuteContext` |
| `CreateGeometryImporter(out status)` | `CreateGeometryImporter(ref ctx)` | Same |
| `CreateProjectEtalonFormer(out status)` | *(not present)* | Etalon support is CAMAPI-only |
| `CreateFacesToTriangulatedFilesConverter()` | *(not present)* | CAMAPI-only |
| `CreateTurnGeneratrixExtractor()` | `CreateTurnGeneratrixExtractor()` | Unchanged — no context needed |

No CAMIPC member returns an `ICamIpcGeomLibrary`, and there are no IPC helpers for it; an IPC client works with the project's model and importer — `projectCom.GeomModel()` and `projectCom.GeomImporter()`.

---

## 3. ICamIpcGeometryModel — model root

Mirrors `ICAMAPIGeometryModel`. Obtained from the project: `projectCom.GeomModel()` (the property is `GeomModel` over IPC, `CAMAPIGeomModel` in CAMAPI). Tree-mutation and export methods carry a `TExecuteContext` parameter.

### Method signature differences

| CAMAPI | CAMIPC | Helper |
|---|---|---|
| `GetNodes(out status)` | `GetNodes(ref ctx)` | `EnumerateNodes()` |
| `FindByFullName(name, out status)` | `FindByFullName(name, ref ctx)` | `FindByFullName(name)` |
| `Transform(node, matrix): TResultStatus` | `Transform(node, matrix, ref ctx)` | — |
| `ExportSelectedToSTL(fileName, out status)` | `ExportSelectedToSTL(fileName, ref ctx)` | — |
| `ExportSelectedToOSD(fileName, out status)` | `ExportSelectedToOSD(fileName, ref ctx)` | — |
| `ExportSelectedToDXF(fileName, out status)` | `ExportSelectedToDXF(fileName, ref ctx)` | — |
| `ExportSelectedToStep(fileName, out status)` | `ExportSelectedToStep(fileName, ref ctx)` | — |
| `DeleteNode(node, out status)` | `DeleteNode(node, ref ctx)` | `DeleteNode(nodeCom)` |
| `AddGroup(node, out status)` | `AddGroup(node, ref ctx)` | `AddGroup(nodeCom = null)` |
| `AddCadGroup(name, lcs, out status)` | `AddCadGroup(name, lcs, ref ctx)` | `AddCadGroup(name, lcs)` — no default for `lcs`, see [`cad.md`](cad.md) |
| `AddScadDrawing(parent, name, matrix, out status)` | `AddScadDrawing(parent, name, matrix, ref ctx)` | — |
| `CreateNesting(sourceNode, out status)` | `CreateNesting(sourceNode, ref ctx)` | `NestingHelper.CreateNesting(sourceNodeCom)` — see [§14](#14-icamipcnesting--nesting-of-a-node) |
| `SetVisibleByFullNames(fullNames, visible, out status)` | `SetVisibleByFullNames(fullNames, visible, ref ctx)` | `SetVisibleByFullNames(names, visible)` (takes `IEnumerable<string>`) |
| `RegisterHandler(handlerIdent, handler, events, out status)` — `ICamApiEventHandler`, `events` filters the event names | `RegisterHandler(handlerIdent, handler, listener, ref ctx)` — `ICamIpcEventHandler` and the `ICamIpcEventListener` that delivers the events; no event filter | `RegisterHandler(handlerIdent, handler, listener)` — see [below](#observing-selection-changes) |
| `UnregisterHandler(handlerIdent, out status)` | `UnregisterHandler(handlerIdent, ref ctx)` | `UnregisterHandler(handlerIdent)` |

Methods that are **identical** between CAMAPI and CAMIPC: `DeselectAll()`.

Properties `RootNode` (R) and `ActiveNode` (RW) have the same semantics; helpers `ActiveNode()` and `SetActiveNode(nodeCom)` (throws if the node is not a folder) — `RootNode` has no IPC helper. `GetFaceListOfSelected` and `SaveToEtalonReceiver` are **not present** on `ICamIpcGeometryModel`.

`AddScadDrawing` creates a SCAD drawing with one plane under `parent` (null means the model root) and returns its node; `AsScadModel(ctx)` of that node gives the SCAD model (`IScadIpcModel`). For a node that is not a SCAD drawing `AsScadModel` returns nil with a successful status; it reports an error when SCAD is not available.

`AddCadGroup` names the new node as in CAMAPI: `name` becomes its `DisplayName` and is not checked against the siblings, while the `Name` used in full paths is generated as "Design" plus a number — find the group by the `Name` or `FullName` of the returned node ([`../api/geometry.md`](../api/geometry.md#3-icamapigeometrymodel--model-root)).

### Observing selection changes

`ICamIpcGeometryModel` has `RegisterHandler(handlerIdent, handler, listener, ref ctx)` / `UnregisterHandler(handlerIdent, ref ctx)` (helpers `RegisterHandler(handlerIdent, handler, listener)` / `UnregisterHandler(handlerIdent)`). The handler implements `ICamIpcEventHandler` and `ICamIpcHandlerSelectionChanged` — `SelectionChanged(handlerIdent, addedNodes, removedNodes)` with the added/removed node full names as `IListString`. This mirrors the CAMAPI selection-change subscription (see [`../api/geometry.md`](../api/geometry.md#observing-selection-changes)); over IPC the callback is delivered through the standard event-listener mechanism (`ICamIpcEventListener`), like other IPC events. Setting `Selected` of a node and `DeselectAll()` report the change too.

```csharp
class SelectionWatcher : ICamIpcEventHandler, ICamIpcHandlerSelectionChanged
{
    public int GetTimeOut(string interfaceUid) => -1;   // asynchronous

    public void SelectionChanged(string handlerIdent, IListString addedNodes, IListString removedNodes)
    {
        for (int i = 0; i < addedNodes.Count(); i++)
            Console.WriteLine("selected: " + addedNodes.Get(i));
    }
}

using var listenerCom = applicationCom.GetDefaultListener();
using var modelCom = projectCom.GeomModel();
modelCom.RegisterHandler("my-watcher", new SelectionWatcher(), listenerCom.It);
// ... later
modelCom.UnregisterHandler("my-watcher");
```

---

## 4. ICamIpcGeometryTreeNode and iterator

### ICamIpcGeometryTreeNode

Same members as `ICAMAPIGeometryTreeNode`, plus `GetInstanceId()`:

- Navigation and state: `Name`, `FullName`, `DisplayName`, `Selected` (RW), `Visible` (RW), `Parent`, `Child`, `Sibling`, `GeometryEntity`.
- Rendering: `DoubleNormal`, `VisTol`, `VisMeshU`, `VisMeshV` (RW) — see [`../api/geometry.md`](../api/geometry.md#rendering-and-tessellation).
- User parameters: `ParamsCount`, `GetParamName(i)`, `GetParamValue(i)`, `GetParamType(i)`, `AddParam(name, paramType, value)`, `DeleteParam(name)` — see [`../api/geometry.md`](../api/geometry.md#user-parameters-on-a-node).
- `SetDisplayName(value)`, `MoveTo(targetFolder, asCopy)` → the moved node or its copy.

Differences:

| CAMAPI | CAMIPC |
|---|---|
| `GetParamName(i, out status)`, `GetParamValue`, `GetParamType`, `AddParam(…, out status)`, `DeleteParam(name, out status)` | No status and no context. `AddParam` throws when the name is reserved for system use; `DeleteParam` throws on a system parameter and returns false when the parameter is not found |
| `SetDisplayName(value, out status)`, `MoveTo(folder, asCopy, out status)` | No status: throw when the name is taken by a sibling / the move is not allowed |
| `GetDrawingFolder(out status)` | `GetDrawingFolder(ref ctx)` |
| `AsCadModel(out status)` → `ICadApiModel` | `GetCadApiModel(ref ctx)` → `ICadIpcModel`, helper `nodeCom.GetCadApiModel()` from CADIPC.DotnetHelper — see [`cad.md`](cad.md) |
| `AsScadModel(out status)` → `IScadApiModel` | `AsScadModel(ref ctx)` → `IScadIpcModel` (no helper) |
| `AsNesting(out status)` → `ICamApiNesting` | `AsNesting(ref ctx)` → `ICamIpcNesting` |

Helper class `GeometryTreeNodeHelper`: `Name()`, `DisplayName()`, `SetDisplayName(v)`, `FullName()`, `Selected()`/`SetSelected(v)`, `Visible()`/`SetVisible(v)`, `Parent()`, `Child()`, `Sibling()`, `GeometryEntity()`, `DoubleNormal()`/`SetDoubleNormal(v)`, `VisTol()`/`SetVisTol(v)`, `VisMeshU()`/`SetVisMeshU(v)`, `VisMeshV()`/`SetVisMeshV(v)`, `ParamsCount()`, `GetParamName(i)`, `GetParamValue(i)`, `GetParamType(i)`, `AddParam(name, type, value)`, `DeleteParam(name)`, `MoveTo(targetFolderCom, asCopy = false)`, `GetDrawingFolder()`, `EnumerateChildren()` (each item is disposed by the enumerator — do not dispose it yourself). `NestingHelper.AsNesting()` gives the nesting of the node.

### ICamIpcGeometryTreeNodeIterator

Identical navigation methods (`MoveToChild`, `MoveToSibling`, `MoveToParent`, `Current`, `Reset`, no context) as `ICAMAPIGeometryTreeNodeIterator`, plus `GetInstanceId()`.

The iterator pattern and depth-first traversal described in [`../api/geometry.md §5`](../api/geometry.md#5-traversing-the-geometry-tree) applies without change. The iterator is obtained from `ICamIpcGeometryModel.GetNodes(ref ctx)`; helpers `modelCom.EnumerateNodes()` and `iteratorCom.AsEnumerable()`.

---

## 5. ICamIpcGeometryEntity and subtypes

### ICamIpcGeometryEntity

Same properties as `ICAMAPIGeometryEntity` (`EntityClass`, `EntityType`, `Color`, `ParentColor`, `UpdateStamp`), plus `GetInstanceId()`.

Difference in `GetBoundBox`:

| CAMAPI | CAMIPC |
|---|---|
| `GetBoundBox(lcs, out status): TST3DBox` | `GetBoundBox(lcs, ref ctx): TST3DBox` |

Helpers: `EntityType()`, `GetBoundBox(lcs)`.

### Specialised entity subtypes

The specialised entity interfaces exist in IPC form with the same typed properties, plus `GetInstanceId()`. Cast the entity to them (`AsInstanceOf<T>()`):

| Interface | Property | Type |
|---|---|---|
| `ICamIpcCSGeometryEntity` | `Matrix` | `TST3DMatrix` |
| `ICamIpcFaceGeometryEntity` | `Face` | `ICamIpcFace` |
| `ICamIpcCurveGeometryEntity` | `Curve` | `ICamIpcCurve` |
| `ICamIpcPmiGeometryEntity` | `Pmi`, `PlaneMatrix`, … | see [§15](#15-icamipcpmigeometryentity--pmi-annotations) |

`Matrix`, `Face` and `Curve` have no IPC helpers — read them inside `Invoke`:

```csharp
using var faceEntityCom = entityCom.AsInstanceOf<ICamIpcFaceGeometryEntity>();
if (faceEntityCom != null)
{
    using var faceCom = faceEntityCom.InvokeAndWrap(e => e.Face);   // ComWrapper<ICamIpcFace>
    var kind = faceCom.SurfaceKind();
}
```

`ICamApiImportedGeometryEntity` (imported folder metadata) has no IPC counterpart.

---

## 6. ICamIpcFace, ICamIpcLoop, ICamIpcCoEdge

All members are identical to the CAMAPI equivalents described in [`../api/geometry.md §7`](../api/geometry.md#7-b-rep-structure-face-loop-coedge), with IPC types in place of CAMAPI ones. `ICamIpcFace`, `ICamIpcLoop`, `ICamIpcCoEdge`, `ICamIpcCoEdgeIterator`, `ICamIpcEdge`, `ICamIpcSurfaceCurve` and `ICamIpcFaceList` add `GetInstanceId()`. None of their members takes a context.

`ICamIpcSurfaceCurve.SaveToReceiver` takes an `ICamIpcAbstractCurveReceiver` instead of `ICamApiAbstractCurveReceiver`, but the method signature is otherwise the same (no `TExecuteContext`).

`ICamIpcFaceList.GetMesh` has the same four parameters (`i`, `tol`, `holeCappingSize`, `fromThread`) as `ICamApiFaceList.GetMesh`.

Helpers: `FaceHelper.GetLoops()`, `LoopHelper.GetCoEdges()`, `CoEdgeIteratorHelper.AsEnumerable()`, `CoEdgeHelper.Orientation()` / `Edge()`, `EdgeHelper.StartPoint()` / `EndPoint()` / `Length()`, `FaceListHelper.Count()` / `Face(i)`. The rest — `ICamIpcFace.GetFirstLoop`, `GetMesh`, `GetNurbsForm`, `Orientation`, `IsCylindricalHole`; `ICamIpcLoop.IsOuter`, `GetNext`, `GetNurbsForm`; `ICamIpcCoEdge.Geometry`; `ICamIpcFaceList.GetMesh`; every member of `ICamIpcSurfaceCurve` — has no IPC helper: call it inside `Invoke`.

### Analytic surface recognition and edges

Mirrors the CAMAPI additions in [`../api/geometry.md`](../api/geometry.md#analytic-surface-recognition):

- `ICamIpcFace` has `SurfaceKind` (`TCamIpcSurfaceKind`: `skIpcOther`, `skIpcPlanar`, `skIpcCylindrical`, `skIpcConical`, `skIpcSpherical`, `skIpcToroidal`), `GetMinCurvatureRadius(tol)`, `GetMaxCurvatureRadius(tol)`, `GetPlane`, `GetCylinder`, `GetCone`, `GetSphere`, `GetTorus` — same out-parameters and boolean returns as CAMAPI. Helpers of the same names in `FaceHelper`, plus `Surface()` and `SurfaceKind()`.
- `ICamIpcFace.CreateEvaluator()` → `ICamIpcFaceEvaluator` (`FindNearestPoint(point, tol, out uv)`, `GetNormalAt(uv)`), as `ICamApiFaceEvaluator` ([`../api/geometry.md`](../api/geometry.md#nearest-point-and-normal--icamapifaceevaluator)). The evaluator holds its own copy of the face geometry, taken at creation: later changes of the face are not seen, and it stays usable after the face is gone. Helpers: `faceCom.CreateEvaluator()` (null wrapper for a face whose geometry cannot be copied), `evaluatorCom.FindNearestPoint(point, tol)` → `(Found, UV)`, `evaluatorCom.GetNormalAt(uv)`.
- `ICamIpcCoEdge` has `Edge` → `ICamIpcEdge` (`StartPoint`, `EndPoint`, `Length`). `Length` is the straight-line distance between the end points, not the length of the curve.

### Edge adjacency — ICamIpcEdgeAnalyzer

IPC mirror of `ICamApiEdgeAnalyzer` ([`../api/geometry.md`](../api/geometry.md#edge-adjacency-and-convexity--icamapiedgeanalyzer)) — reconstructs which two faces meet at each edge and classifies it. Same singleton lookup: `GetSingletonExtension` of the IPC extension manager with the type id `Extension.Helper.EdgeAnalyzer`, cast to `ICamIpcEdgeAnalyzer` — helper `EdgeAnalyzerHelper.GetSingleton(applicationCom)`.

- `ICamIpcFaceListBuilder` — `Add(face)`, `Build()`, `Count`, `Face[i]` (no `AddRange` / `AddFace` over IPC).
- `ICamIpcEdgeAnalyzer` — `CreateFaceList()`, `Build(faces, tolerance)` → `ICamIpcEdgeFaceInfoList`. Pass all faces of a solid so boundary edges are detected correctly.
- `ICamIpcEdgeFaceInfoList` — `Count`, `Item[i]`, `GetByEdge(edge)`.
- `ICamIpcEdgeFaceInfo` — `FaceA`, `FaceB` (nil for a boundary edge), `IsConvex`, `IsConcave`, `IsSmooth`, `IsBoundary`.

All add `GetInstanceId()`. Helpers: `EdgeAnalyzerHelper` (`CreateFaceList()`, `Build(facesCom, tolerance)`), `FaceListBuilderHelper` (`Add(faceCom)`, `Build()`, `Count()`), `EdgeFaceInfoListHelper` (`Count()`, `Item(i)`, `GetByEdge(edgeCom)`, `AsEnumerable()`), `EdgeFaceInfoHelper`.

### Shape descriptors — ICamIpcShapeAnalyzer

IPC mirror of `ICamApiShapeAnalyzer` ([`../api/geometry.md`](../api/geometry.md#shape-descriptors--icamapishapeanalyzer)), a singleton extension with the type id `Extension.Helper.ShapeAnalyzer` — helper `ShapeAnalyzerHelper.GetSingleton(applicationCom)`.

- `ICamIpcShapeAnalyzer` — `CreateFaceList()`, `BuildFaceInfo(face, tolerance)` → `ICamIpcShapeFaceInfo`, `BuildBodyInfo(faces, tolerance)` → `ICamIpcShapeBodyInfo` (pass all faces of a solid).
- `ICamIpcShapeFaceInfo` and `ICamIpcShapeBodyInfo` have the members of their CAMAPI counterparts; the surface kind is `TCamIpcSurfaceKind`.

All add `GetInstanceId()`. Helpers: `ShapeAnalyzerHelper` (`CreateFaceList()`, `BuildFaceInfo(faceCom, tolerance)`, `BuildBodyInfo(facesCom, tolerance)`), `ShapeFaceInfoHelper` and `ShapeBodyInfoHelper` (one helper per scalar property, `GetNormalizedInertia()` returning the moments and, for a body, `GetPrincipalInertia(…)` and `GetFaceCountByKind(kind)`). `VectorSize`/`VectorValue[i]` and, for a body, `DistanceHistogramBinCount`/`DistanceHistogramBin[i]` have no helpers of their own: `GetVector()` and `GetDistanceHistogram()` return them as a `double[]`.

> `EdgeAnalyzerHelper.GetSingleton` and `ShapeAnalyzerHelper.GetSingleton` are both extension methods of `ComWrapper<ICamIpcApplication>`; with both helper classes in scope, `applicationCom.GetSingleton()` is ambiguous — call them as static methods.

---

## 7. ICamIpcSurface and ICamIpcNurbsSurface

`ICamIpcSurface.GetNurbsForm()` returns `ICamIpcNurbsSurface` (no context parameter). `ICamIpcNurbsSurface` has the same indexed properties as `ICamApiNurbsSurface` (`Degree[i]`, `IsClosed[i]`, `IsRational`, `KnotCount[i]`, `Knot[i, j]`, `CPCount[i]`, `ControlPoint[i, j]`, `ControlWeight[i, j]`), plus `GetInstanceId()`. The properties are declared read-write, but the IPC NURBS form is read-only: writing any property is an error, as is an index out of range. Control points are in model coordinates.

Helpers: `SurfaceHelper.GetNurbsForm()`; `NurbsSurfaceHelper` — `Degree(direction)`, `IsClosed(direction)`, `IsRational()`, `KnotCount(direction)`, `Knot(direction, index)`, `CPCount(direction)`, `ControlPoint(uIndex, vIndex)`, `ControlWeight(uIndex, vIndex)` (direction 0 = U, 1 = V).

---

## 8. ICamIpcCurve and related interfaces

### ICamIpcCurve

Same properties and methods as `ICamApiCurve` (`QntP`, `KnotPoint[i]`, `TMin`, `TMax`, `FullLen`, `IsClosed`, `Box`, `Get_Point`, `Get_UnitTangent`, `Get_Len`, `LenToParameter`), with these differences:

| Method | CAMAPI | CAMIPC |
|---|---|---|
| `MakeStepByLen(t, step, out residual, …)` | `out ResultStatus` | `ref ctx` |
| `SavePartToReceiver(receiver, t1, t2, tol, …)` | takes `ICamApiAbstractCurveReceiver` | takes `ICamIpcAbstractCurveReceiver`, plus `ref ctx` |
| `FindNearestPoint` | present | **not present** in IPC |
| `Inverse()` | present | **not present** in IPC |

`ICamIpcCurve` has no `GetInstanceId()`. There is no IPC `CurveHelper`: read the curve inside `Invoke`.

```csharp
// curveCom is a ComWrapper<ICamIpcCurve>, e.g. from ICamIpcCurveGeometryEntity.Curve
var (tMin, tMax, length) = curveCom.Invoke(c => (c.TMin, c.TMax, c.FullLen));
var startPoint = curveCom.Invoke(c => c.Get_Point(c.TMin));
```

### ICamIpcAbstractCurveReceiver

Methods `StartCurve3D`, `StopCurve`, `CutTo3D` all take an additional `ref TExecuteContext` because the receiver implementation lives in the out-of-process extension and each call crosses the IPC boundary. The interface also declares `GetInstanceId()`, so a class implementing it must implement that method too (the same holds for `ICamIpcCurveArcsReceiver`).

### ICamIpcCurveArcsReceiver

`ArcTo3D(pc, ep, R, ref ctx)` and `AddCircle(pc, R, ref ctx)` both take an additional `ref TExecuteContext` for the same reason. `R` is the signed radius: positive counterclockwise, negative clockwise.

### ICamIpcAbstractCurve and ICamIpcAbstractNurbsCurve

`GetNurbsForm` takes `ref ctx`. `ICamIpcAbstractNurbsCurve` has the same indexed properties as `ICamApiAbstractNurbsCurve` (`Degree`, `Is3d`, `IsRational`, `KnotCount`, `Knot[i]`, `CPCount`, `CP[i]`, `CW[i]`), plus `GetInstanceId()`. `ICamIpcAbstractCurveList` (`Count`, `Curve[i]`) adds `GetInstanceId()`. No IPC helpers.

### ICamIpcCurve5D

Identical to `ICamApiCurve5D`: `Get_Point5D(t)` with no context parameter, and no `GetInstanceId()`. No IPC helper.

---

## 9. ICamIpcMesh

Same five methods as `ICamApiMesh` (`GetVertexCount`, `GetTriangleCount`, `GetVertex`, `GetTriangle`, `GetTriangleNormal`), plus `GetInstanceId()`. No context parameter on any method.

`ICamIpcMeshList` (`Count`, `Mesh[i]`) has no `GetInstanceId()`. Neither has an IPC helper — call the methods inside `Invoke`:

```csharp
// faceCom is a ComWrapper<ICamIpcFace>
using var meshCom = faceCom.InvokeAndWrap(f => f.GetMesh(0.05));
int triangleCount = meshCom.Invoke(m => m.GetTriangleCount());
```

---

## 10. ICamIpcCoordinateSystem

### ICamIpcCoordinateSystem

Same four properties as `ICamApiCoordinateSystem` (`Name`, `Parent`, `Matrix` (RW), `Color` (RW)), plus `GetInstanceId()`. The axes of a `Matrix` you set must be of unit length, mutually perpendicular and right-handed within 2e-4; they are then stored made exact, otherwise an error is reported and the matrix is not changed.

### ICamIpcListCoordinateSystem

The list of the project is `ICamIpcProject.CoordinateSystems`. Same management API as `ICamApiListCoordinateSystem` (`Count`, `CoordinateSystem[i]`), but the mutating/querying methods take `ref TExecuteContext`:

| Method | CAMAPI | CAMIPC |
|---|---|---|
| `Add(name, matrix, parentName, ...)` | `out ResultStatus` | `ref ctx` |
| `Remove(name, ...)` | `out ResultStatus` | `ref ctx` |
| `GetByName(name, ...)` | `out ResultStatus` | `ref ctx` |
| `SetActive(name, ...)` | `out ResultStatus` | `ref ctx` |

`Add` checks the matrix the same way as `Matrix` above; nothing is added when it fails.

Property name difference: CAMAPI uses `GetActive` (property getter named `GetActive`), CAMIPC uses `Active`.

There are no IPC helpers for coordinate systems (and no `projectCom.CoordinateSystems()` helper): read the project property and call the list inside `Invoke`.

```csharp
// projectCom is a ComWrapper<ICamIpcProject>
using var listCsCom = projectCom.InvokeAndWrap(p => p.CoordinateSystems);
var matrix = MatrixHelper.Identity();
matrix.vT = new TST3DPoint { X = 0, Y = 0, Z = 50 };
using var csCom = listCsCom.InvokeAndWrap(list =>
{
    var ctx = new TExecuteContext();
    return (list.Add("MyCS", matrix, "", ref ctx), ctx.ResultStatus);   // throws on rsError
});
```

---

## 11. ICamIpcGeometryImporter

Obtained from the project: `projectCom.GeomImporter()` (raw `GetGeomImporter(ref ctx)`). Mirrors `ICAMAPIGeometryImporter` with these differences:

| CAMAPI | CAMIPC |
|---|---|
| `GeometryModel` (R/W property) | `GetGeometryModel(ref ctx)` — read-only |
| `ImportFile(path, folder, dialog): TResultStatus` | `ImportFile(path, folder, dialog, ref ctx)` |
| `ImportFileAsNode(path, folder, dialog, out status)` | `ImportFileAsNode(path, folder, dialog, ref ctx)` → `ICamIpcGeometryTreeNode` |
| `ImportDxfAsDrawing(dxfPath, targetFolder, out status)` | `ImportDxfAsDrawing(dxfPath, targetFolder, ref ctx)` → `ICamIpcGeometryTreeNode` |

- `ImportFile` is deprecated: use `ImportFileAsNode`, which returns the node of the imported file. An empty target folder imports into the current folder. With `showDialog` false the errors come back in the context instead of message boxes. Importing a file into its own node again refreshes that node, so the same node is returned.
- In a windowed ENCY call `ICamIpcApplicationMainForm.RefreshGeomModelView` afterwards to show the result (helper `mainFormCom.RefreshGeomModelView()`, see [`ui.md`](ui.md#icamipcapplicationmainform)).
- `ImportDxfAsDrawing` imports a DXF file as a new SCAD drawing, as the Import button of the geometry panel does; `targetFolder` null means the model root. `GetDrawingFolder()` of the active node gives the folder the Import button would use. See [`../api/geometry.md`](../api/geometry.md#dxf-as-a-scad-drawing).

Helpers: `ImportFileAsNode(path, targetFolder, showDialog)`, `ImportDxfAsDrawing(dxfPath, targetFolderCom = null)`.

Example: [`../../ApplicationNet/GeometryImporter/project/main/MainWindow.xaml.cs`](../../ApplicationNet/GeometryImporter/project/main/MainWindow.xaml.cs) (it still calls the deprecated `ImportFile`).

---

## 12. ICamIpcTurnGeneratrixExtractor — lathe generatrix

IPC mirror of `ICMAPITurnGeneratrixExtractor`, obtained from `ICamIpcGeomLibrary.CreateTurnGeneratrixExtractor()` (no context parameter on the factory method itself). No CAMIPC member returns the library ([§2](#2-icamipcgeomlibrary--factory)), and there are no IPC helpers for the extractor.

The IPC version differs in:

- `Receiver` property type is `ICamIpcAbstractCurveReceiver` instead of `ICamApiAbstractCurveReceiver`.
- `MakeGeneratrixForNode(node, ref ctx)` — the context parameter replaces the `out` status.

All other properties (`Tolerance`, `SewTolerance`, `NeedJoinCurves`, `TurnAxis`, `NeedCloseToAxis`) have identical types and semantics to the CAMAPI version described in [`../api/geometry.md §15`](../api/geometry.md#15-icmapiturngeneratrixextractor--lathe-generatrix).

---

## 13. ICamIpcGeometryModelSketcher — creating primitives

IPC mirror of `ICamApiGeometryModelSketcher`
([`../api/geometry.md §18`](../api/geometry.md#18-icamapigeometrymodelsketcher--creating-primitives)).
Cast the geometry model to it: `modelCom.AsInstanceOfOrThrow<ICamIpcGeometryModelSketcher>()`.
The new geometry goes into the Job geometry sub-tree. Every method takes `ctx`.

| Method | Creates | Helper |
|---|---|---|
| `AddPoint(x, y, z, ctx)` | A single point | `AddPoint(x, y, z)` |
| `AddLine(p1, p2, ctx)` | A line segment | `AddLine(p1, p2)` |
| `AddNormalLine(origin, endPoint, ctx)` | A "normal line" | `AddNormalLine(origin, endPoint)` |
| `StartPolyline(ctx)` | Polyline → `ICamIpcSpatialCurveBuilder` | `StartPolyline()` |
| `StartSpline(ctx)` | Smooth spline → `ICamIpcSpatialCurveBuilder` | `StartSpline()` |
| `StartPlanarCurve(startPoint, lcs, ctx)` | Planar curve of lines and arcs → `ICamIpcPlanarCurveBuilder` | `StartPlanarCurve(startPoint, lcs)` |

The `Add…` methods return the new `ICamIpcGeometryTreeNode`.

### Sketching in a local coordinate system

Coordinates are **Global** by default. Two ways to change that, same model as CAMAPI:

**Sticky** — `GetTargetCS(ctx)` / `SetTargetCS(matrix, ctx)` set the CS applied to every
subsequent `AddPoint`, `AddLine`, `AddNormalLine`, `StartPolyline` and `StartSpline`. The
matrix maps sketch-local coordinates to world, the same convention as
`ICamIpcCoordinateSystem.Matrix`; identity means Global.

**One-shot** — these take the CS explicitly and neither read nor modify `TargetCS`:

| Method | Creates |
|---|---|
| `AddPointInCS(x, y, z, lcs, ctx)` | Point in `lcs` |
| `AddLineInCS(p1, p2, lcs, ctx)` | Line in `lcs` |
| `AddNormalLineInCS(origin, endPoint, lcs, ctx)` | Normal line in `lcs` |
| `StartPolylineInCS(lcs, ctx)` | Polyline builder in `lcs` |
| `StartSplineInCS(lcs, ctx)` | Spline builder in `lcs` |

> Unlike the CAMAPI helpers — which expose these as overloads of the plain names — the IPC
> interface keeps the explicit `…InCS` method names, and the IPC helpers do not wrap them nor
> `TargetCS`: call them raw.

> `TargetCS` is sticky server-side state on the geometry model, shared by every IPC client.
> Prefer the `…InCS` variants, or restore the previous matrix when done.

### Curve builders

- `ICamIpcSpatialCurveBuilder` — `AddKnot(p, ctx)` for each knot (at least one), then
  `Finish(ctx)` → the new tree node. Helpers `AddKnot(p)`, `Finish()`.
- `ICamIpcPlanarCurveBuilder` ([`../api/geometry.md`](../api/geometry.md#lines-and-arcs-in-a-plane--icamapiplanarcurvebuilder)) — the curve lies in the XY plane of `lcs` at the Z of the start
  point; segment points are X/Y in that plane and every segment starts where the previous one
  ends. `LineTo(endPoint, ctx)`, `ArcTo(endPoint, center, counterClockwise, ctx)`,
  `AddCircle(center, counterClockwise, ctx)` (all `TST2DPoint`), then `Finish(ctx)`; the curve is
  closed when its last segment ends at the start point. Points closer than ten increments of the
  project precision count as one point. The axes of `lcs` must be of unit length, mutually
  perpendicular and right-handed within 2e-4. Helpers `LineTo`, `ArcTo`, `AddCircle`, `Finish`.

After `Finish` a builder is exhausted — further calls raise an exception on the server.

```csharp
using var sketcherCom = modelCom.AsInstanceOfOrThrow<ICamIpcGeometryModelSketcher>();
using var builderCom = sketcherCom.StartPlanarCurve(new TST3DPoint { X = 0, Y = 0, Z = 0 }, MatrixHelper.Identity());
builderCom.LineTo(new TST2DPoint { X = 100, Y = 0 });
builderCom.ArcTo(new TST2DPoint { X = 100, Y = 50 }, new TST2DPoint { X = 100, Y = 25 }, true);
builderCom.LineTo(new TST2DPoint { X = 0, Y = 0 });
using var curveNodeCom = builderCom.Finish();
```

---

## 14. ICamIpcNesting — nesting of a node

IPC mirror of `ICamApiNesting` ([`../api/geometry.md §20`](../api/geometry.md#20-icamapinesting--nesting-of-flat-parts)). A nesting lives on a geometry tree node: create one with
`ICamIpcGeometryModel.CreateNesting(sourceNode, ctx)` (its parts are the curves of the source node
and the nodes under it; the new nesting node goes inside the source node; nothing is run yet),
then take it with `ICamIpcGeometryTreeNode.AsNesting(ctx)` (nil for a node that is not a
nesting). A contour the nesting cannot read is skipped without an error, with a note in the
context description; `GetIgnoredContour` lists such contours. While the nesting window is open,
every change and run is an error.

| Members | Description |
|---|---|
| `Quality` (`TCamApiNestingQuality`), `CopiesMultiplier`, `MakeSheetProfile`, `CombineParts`, `Rotation` (`TCamApiNestingRotation`), `MirrorParts`, `PartsInHoles`, `Material`, `Thickness` | Settings (RW, no context) |
| `SheetCount`, `GetSheet(i, ctx)`, `AddSheet(ctx)`, `RemoveSheet(i, ctx)` | Sheets → `ICamIpcNestingSheet`; `AddSheet` takes the last sheet's size, the last sheet is not removed |
| `PartCount`, `GetPart(i, ctx)` | Parts → `ICamIpcNestingPart` |
| `IgnoredContourCount`, `GetIgnoredContour(i, ctx)` | Contours left out → `ICamIpcNestingIgnoredContour` |
| `Run(autoAddSheets, ctx)`, `RunSheet(sheetIndex, keepPlaced, autoAddSheets, ctx)`, `CancelRun(ctx)` | Run all sheets / one sheet ("Re-run sheet", or "Nest the rest" with `keepPlaced`), stop the run |
| `IsRunning`, `RunProgress` | Run state; progress 0..1 of the step being calculated |
| `AllPartsFit`, `UnnestedCopyCount`, `PlacementCount`, `GetPlacement(i, ctx)` | Result → `ICamIpcNestingPlacement` |

The objects taken from a nesting have the members of their CAMAPI counterparts, without a context,
plus `GetInstanceId()`; they have no helpers, read them inside `Invoke`:

| Interface | Members |
|---|---|
| `ICamIpcNestingSheet` | `Index` (R); `Length`, `Width`, `Height` (the thickness), `Margin`, `TechGap` (RW, project units); `HasResult`, `MaterialUse`, `OverallUse` (-1 when unknown), `UsedLength`, `Seconds`, `RemnantArea`, `PlacedCount` (R). Changing the size, the margin or the gap drops the result of the sheet and its pinned copies; a refused value is an error |
| `ICamIpcNestingPart` | `Index`, `Caption` (R); `Quantity` (RW, 0 leaves the part out); `RequestedQuantity`, `PlacedQuantity`, `UnnestedQuantity`, `Id` (R, `Int64`, saved with the project) |
| `ICamIpcNestingPlacement` | `PartIndex`, `SheetIndex`, `X`, `Y`, `AngleDeg`, `Mirrored` (R); `Manual` (RW — pin the copy: every run of the sheet keeps it where it is); `PartId` (R, `ICamIpcNestingPart.Id`) |
| `ICamIpcNestingIgnoredContour` | `Caption`, `Reason`, `Closed` (R) |

The objects taken from a nesting (sheet, part, placement, ignored contour) are valid until the
nesting is changed by anything but that object; after that every call is an error — take them
again. Changes go to the node at once and the result is saved with the project.

**Runs over IPC.** `Run` and `RunSheet` calculate outside the main thread of ENCY but hold the
IPC connection of the caller until they are over. While a run is in progress, every call to any
nesting and to the objects taken from it is an error except `CancelRun`, `IsRunning` and
`RunProgress`; to call them meanwhile, send the run asynchronously
(`ExecuteSettings.Timeout = -1`): the answer comes while the run is still queued, so wait until
`IsRunning` is true or `ICamIpcApplication.IsBusy` is false, and only then wait until
`IsRunning` is false. A `CancelRun` sent before the run started does nothing. A failed run, or
one whose nesting was changed or removed meanwhile, leaves the node as it was and returns an
error.

Helpers (`NestingHelper`): `CreateNesting(sourceNodeCom)`, `AsNesting()`, `GetSheet(i)`,
`AddSheet()`, `RemoveSheet(i)`, `GetPart(i)`, `GetIgnoredContour(i)`, `GetPlacement(i)`,
`CancelRun()`, `Run(autoAddSheets, timeoutMs = 600000)` and `RunSheet(…, timeoutMs)` (blocking,
with that timeout), `RunAsync(applicationCom, autoAddSheets, startTimeoutMs)` and
`RunSheetAsync(…)` (send the run asynchronously and return once ENCY has started it or already
finished it; the error of such a run reaches the application only through the asynchronous
verdict — `StartAsyncWork` before, `WaitForAsyncWork` after; throw `TimeoutException` when ENCY
did not start the run in time).

---

## 15. ICamIpcPmiGeometryEntity — PMI annotations

IPC mirror of `ICamApiPmiGeometryEntity` ([`../api/geometry.md`](../api/geometry.md#icamapipmigeometryentity-etpmi)): the geometry entity of a PMI annotation or a thread
of an imported model (`etPmi`). Cast the entity — helper `entityCom.AsPmiGeometryEntity()`. The annotations themselves over IPC: [`pmi.md`](pmi.md).

- `ICamIpcPmiGeometryEntity` — `Pmi` (`ICamIpcPmi`), `PlaneMatrix`, `CurveCount`,
  `GetCurve(i, ctx)` → `ICamIpcCurve`, `TextCount`, `GetText(i, ctx)` → `ICamIpcPmiDrawnText`,
  `GetAssociations(ctx)` → `ICamIpcPmiAssociationList`.
- `ICamIpcPmiDrawnText` — `Role` (`TCamApiPmiTextRole`), `Lines`, `Position`, `Angle`, `Height`.
- `ICamIpcPmiAssociationList` — `Count`, `GetAssociation(i, ctx)` → `ICamIpcPmiAssociation`
  (`Node` → `ICamIpcGeometryTreeNode`, `Role` → `TCamApiPmiAssociationRole`).

All add `GetInstanceId()`. Helpers: `PmiGeometryEntityHelper` (`Pmi()`, `PlaneMatrix()`,
`CurveCount()`, `GetCurve(i)`, `TextCount()`, `GetText(i)`, `GetAssociations()`),
`PmiDrawnTextHelper`, `PmiAssociationListHelper` (`AssociationCount()`, `GetAssociation(i)`),
`PmiAssociationHelper` (`Node()`, `Role()`).
