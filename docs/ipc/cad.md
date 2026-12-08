# CAD — ENCY CAM IPC

IPC variant of the CAD modelling API, for out-of-process apps.

**Read the CAMAPI CAD reference first:** [`../api/cad.md`](../api/cad.md). Lifecycle, sketch plane
axes, boolean operations, holes as cuts, the `Save()` rule, DXF / GSF import and the pitfalls are
the same. This file lists only the differences.

Interfaces: `CADIPC.Model`, `CADIPC.Feature`, `CADIPC.Body`. Helpers: `CADIPC.DotnetHelper`.

---

## 1. Getting a CAD model

```csharp
using CADIPC.DotnetHelper;   // CAD helpers: GetCadApiModel, AddSketch, AddExtrude, Save, …
using CADIPC.Feature;        // TCadIpcBooleanOperation, feature interfaces
using CADIPC.Model;          // ICadIpcModel, ICadIpcSketch, sketch faces
using CAMAPI.DotnetHelper;   // ComWrapper, ListString, MatrixHelper
using CAMIPC.DotnetHelper;   // GeomModel, AddCadGroup

using var geomCom = projectCom.GeomModel();                                       // projectCom: ComWrapper<ICamIpcProject>
using var cadNodeCom = geomCom.AddCadGroup("Profile", MatrixHelper.Identity());   // lcs is required over IPC
using var cadCom = cadNodeCom.GetCadApiModel();                                   // ICadIpcModel
```

`TCadIpcBooleanOperation` lives in `CADIPC.Feature` (CADIPC.Feature.dll): without
`using CADIPC.Feature;` a cut does not compile. Add `using CADIPC.Body;` only when the code names
`ICadIpcBody` or `ICadIpcFace`.

| CAMAPI | CAMIPC |
|---|---|
| `geomCom.AddCadGroup(name, lcs?)` | `geomCom.AddCadGroup(name, lcs)` — no default for `lcs`; the same LCS check (unit, perpendicular, right-handed axes) |
| `nodeCom.AsCadModel()` → `ICadApiModel` | `nodeCom.GetCadApiModel()` → `ICadIpcModel`; raw `ICamIpcGeometryTreeNode.GetCadApiModel(ref ctx)` |

## 2. Naming

| CAMAPI | CAMIPC |
|---|---|
| `ICadApiModel` | `ICadIpcModel` |
| `ICadApiSketch` | `ICadIpcSketch` |
| `ICadApiSketchFace` / `ICadApiSketchContour` | `ICadIpcSketchFace` / `ICadIpcSketchContour` |
| `ICadApiSegment` / `ICadApiLine` / `ICadApiArc` / `ICadApiPoint` | `ICadIpcSegment` / `ICadIpcLine` / `ICadIpcArc` / `ICadIpcPoint` |
| `ICadApiBody` | `ICadIpcBody` |
| `ICadApiFace` | `ICadIpcFace` |
| `ICadApiFeature` and `…Extrude/Revolve/Fillet/Chamfer/DraftFeature` | `ICadIpcFeature` and `…Extrude/Revolve/Fillet/Chamfer/DraftFeature` |
| `TCadApiBooleanOperation` | `TCadIpcBooleanOperation` — same values `bo_New` (0) … `bo_Auto` (4) |

Every interface adds `GetInstanceId()` (IPC routing id, no context). Raw calls take
`ref TExecuteContext` instead of `out TResultStatus`; raw names are in §4.

## 3. Helpers

Helper names and behaviour match CAMAPI ([`../api/cad.md`](../api/cad.md)): `AddSketch`, `Save`,
`AddRectangle`, `Load`, `DxfLayerNames`, `Face`, `AddExtrude`, `SetOperation`, `SetBodyId`, `Body`,
`Id`, `EdgeId`, `Feature`, `SetCaption`, `IsValid`, `AsFeature`, `AsExtrude`, … They create the
`TExecuteContext` and throw on `rsError`. Typed features have the same helper set as in CAMAPI:
`Id()`, `Caption()`, `TypeId()` on fillet, chamfer and draft; on extrude and revolve go through
`AsFeature()`.

Differences:

| CAMAPI helper | CAMIPC helper |
|---|---|
| `AddFillet / AddChamfer / AddDraft(IEnumerable<string> ids, …)` | Take `IListString ids` — fill a `ListString` (`CAMAPI.DotnetHelper`) |
| `bodyCom.GetBoxMin()` / `GetBoxMax()` → `(X, Y, Z)` tuple | → `TST3DPoint` (`.X`, `.Y`, `.Z`) |
| `revCom.GetAxisPoint()` / `GetAxisDirection()` → `(X, Y, Z)` tuple | → `TST3DPoint` |
| `EnumerateSegments()` disposes each item after the loop step | Does not: dispose each item yourself |

`AddLine`, `AddArc`, `AddArcFromCenter`, `AddCircle` and `AddPoint` return a snapshot of the new
entity's properties (`ICadIpcLine`, `ICadIpcArc`, `ICadIpcPoint`); pass `id` to identify it, and
dispose the wrapper.

`Load` and `DxfLayerNames` take a path that the ENCY process opens, not the client: over IPC the
file must be reachable from the ENCY side.

```csharp
var edgeIds = new ListString();
using (var bodyCom = cadCom.Body(0))
    for (var i = 0; i < bodyCom.EdgeCount(); i++)
        edgeIds.Add(bodyCom.EdgeId(i));
using var filletCom = cadCom.AddFillet(edgeIds, 2);
cadCom.Save();
```

## 4. Raw IPC names

Raw names follow one rule. Every read becomes `GetX(…, ref ctx)`: properties (`Area` → `GetArea`,
`IsValid` → `GetIsValid`, `Depth` → `GetDepth`) and lookups by index or id (`Body(i)` → `GetBody`,
`Sketch(i)` → `GetSketch`, `EdgeId(i)` → `GetEdgeId`, model `Face(faceId)` → `GetFace`, sketch
`Feature()` → `GetFeature`). Every write becomes `SetX(value, ref ctx)` (`SetCaption`, `SetDepth`,
`SetBodyId`, …). Actions keep their names: `AddSketch`, `AddSketchOnFace`, `Save`, `AddExtrude`,
`AddRevolve`, `AddFillet`, `AddChamfer`, `AddDraft`, the sketch `Add*` calls, `Load`,
`DxfLayerNames`, `GetCamFaceFullNames`, `GetAxisPoint` / `SetAxisPoint`, `GetAxisDirection` /
`SetAxisDirection`.

| Raw CAMIPC call | Note |
|---|---|
| `ICadIpcBody.GetBoxMin / GetBoxMax`, `ICadIpcRevolveFeature.GetAxisPoint / GetAxisDirection` | Return `TST3DPoint` instead of three `out` doubles |
| `ICadIpcModel.GetCamFaceFullNames`, `ICadIpcSketch.DxfLayerNames` | Return `IListString`, as in CAMAPI; the helpers return `string[]` |
| `ICadIpcSketch.Load(fileName, layers, ref ctx)`, `ICadIpcModel.AddFillet / AddChamfer / AddDraft(ids, …)` | Take `IListString`, as in CAMAPI |
| Typed feature → `ICadIpcFeature`, `ICadIpcSegment` → `ICadIpcLine` / `ICadIpcArc` | Cast through IPC (`as`); helpers `AsFeature()`, `AsExtrude()`, …, `AsLine()`, `AsArc()` |

## 5. Cut example

```csharp
using var baseSketchCom = cadCom.AddSketch(3, 0);
baseSketchCom.AddRectangle(0, 0, 100, 40);
using var baseFaceCom = baseSketchCom.Face(0);
using var baseExtCom = cadCom.AddExtrude(baseFaceCom, 20);
cadCom.Save();

string baseBodyId;
using (var bodyCom = cadCom.Body(0))
    baseBodyId = bodyCom.Id();

using var holeSketchCom = cadCom.AddSketch(3, 20);
holeSketchCom.AddCircle(50, 20, 4).Dispose();           // the returned ICadIpcArc is not needed
using var holeFaceCom = holeSketchCom.Face(0);
using var holeExtCom = cadCom.AddExtrude(holeFaceCom, -20);
holeExtCom.SetOperation(TCadIpcBooleanOperation.bo_Sub);
holeExtCom.SetBodyId(baseBodyId);
cadCom.Save();                                          // one body, 7 faces
```
