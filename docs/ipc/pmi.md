# PMI — ENCY CAM IPC

This document describes the IPC (out-of-process) variant of the PMI API: a standalone `.exe` reads the annotations
(dimensions, tolerance frames, datums, roughness, notes, threads) of an imported model through a running ENCY
instance.

**Read the CAMAPI reference first:** [`../api/pmi.md`](../api/pmi.md). The behaviour, the rules and the helper
method names are the same; this document covers only the differences.

---

## 1. Overview of IPC differences

| CAMAPI interface | CAMIPC interface | Library |
|---|---|---|
| `ICamApiPmi` | `ICamIpcPmi` | `CAMIPC.Pmi` |
| `ICamApiPmiDimension` | `ICamIpcPmiDimension` — `DimensionKind` only | `CAMIPC.Pmi` |
| `ICamApiPmiThread` | `ICamIpcPmiThread` | `CAMIPC.Pmi` |
| `ICamApiPmiToleranceFrame` | `ICamIpcPmiToleranceFrame` | `CAMIPC.Pmi` |
| `ICamApiPmiDatum` | `ICamIpcPmiDatum` | `CAMIPC.Pmi` |
| `ICamApiPmiRoughness` | `ICamIpcPmiRoughness` | `CAMIPC.Pmi` |
| `ICamApiPmiGeometryEntity` | `ICamIpcPmiGeometryEntity` | `CAMIPC.GeomModel` |
| `ICamApiPmiDrawnText` | `ICamIpcPmiDrawnText` | `CAMIPC.GeomModel` |
| `ICamApiPmiAssociationList` | `ICamIpcPmiAssociationList` | `CAMIPC.GeomModel` |
| `ICamApiPmiAssociation` | `ICamIpcPmiAssociation` | `CAMIPC.GeomModel` |
| `ICamApiPmiValue`, `ICamApiPmiCallout`, `ICamApiPmiThreadDesignation` | — not in CAMIPC | |

- **Not over IPC:** the parsed values — `ICamApiPmiValue`, `ICamApiPmiCallout`, `ICamApiPmiThreadDesignation` and
  `ICamApiPmiDimension.Value` (`GetValue()`). There is no `CAMIPC.DotnetHelper.PmiParsed` namespace. The annotations of
  2.5D features of a drawing are not reachable either: `CAMAPI.Feature25D` has no IPC mirror
  ([`../api/feature25d.md`](../api/feature25d.md)).
- **Namespaces:** the interfaces are in `CAMIPC.Pmi` and `CAMIPC.GeomModel`. The enums are shared with CAMAPI and
  stay where they are: `TCamApiPmiKind`, `TCamApiPmiDimensionKind`, `TCamApiPmiToleranceCharacteristic`,
  `TCamApiPmiMaterialCondition`, `TCamApiPmiMaterialRemoval`, `TCamApiPmiSurfaceLay` in `CAMAPI.Pmi`;
  `TCamApiPmiTextRole`, `TCamApiPmiAssociationRole` and `TCAMAPIGeometryEntityType` in `CAMAPI.GeomModel`. Import both.
- **Helpers:** `CAMIPC.DotnetHelper` has `PmiHelper`, `PmiDimensionHelper`, `PmiThreadHelper`,
  `PmiToleranceFrameHelper`, `PmiDatumHelper`, `PmiRoughnessHelper`, `PmiGeometryEntityHelper`,
  `PmiDrawnTextHelper`, `PmiAssociationListHelper` and `PmiAssociationHelper` with the method names of CAMAPI.
  `AsPmiGeometryEntity()` extends `ComWrapper<ICamIpcGeometryEntity>`, `GetCurve(index)` returns
  `ComWrapper<ICamIpcCurve>`, `Node()` returns `ComWrapper<ICamIpcGeometryTreeNode>`.
- **TExecuteContext:** `GetCurve`, `GetText`, `GetAssociations` and `GetAssociation` take
  `[in, out] TExecuteContext*` instead of `out TResultStatus`; the helpers create the context and throw `Exception`
  with the ENCY message on `rsError`. The properties take no context.
- **GetInstanceId():** every interface adds `GetInstanceId(): string` for IPC routing; you do not call it.
- **Strings:** the IPC helpers return every string as it comes, `Parameter()` included: treat `null` as empty.

---

## 2. Getting the annotations of an imported model

The same path as in CAMAPI, on the IPC objects: a geometry tree node whose entity has `EntityType` `etPmi`.

```csharp
using CAMAPI.DotnetHelper;    // ComWrapper
using CAMAPI.GeomModel;       // TCAMAPIGeometryEntityType
using CAMAPI.Pmi;             // enums
using CAMIPC.DotnetHelper;

// appCom: ComWrapper<ICamIpcApplication>, see connection.md
using var projectCom = appCom.Project();          // ComWrapper<ICamIpcProject>
using var modelCom = projectCom.GeomModel();      // ComWrapper<ICamIpcGeometryModel>
foreach (var nodeCom in modelCom.EnumerateNodes())   // each node is disposed by the enumerator
{
    using var entityCom = nodeCom.GeometryEntity();
    if (entityCom.IsNull || entityCom.EntityType() != TCAMAPIGeometryEntityType.etPmi)
        continue;

    using var pmiEntityCom = entityCom.AsPmiGeometryEntity();   // ComWrapper<ICamIpcPmiGeometryEntity>
    using var pmiCom = pmiEntityCom.Pmi();                      // ComWrapper<ICamIpcPmi>
    Console.WriteLine($"{nodeCom.FullName()}: {pmiCom.Kind()} {pmiCom.Text()}");

    using var frameCom = pmiCom.AsPmiToleranceFrame();          // null wrapper when absent
    if (!frameCom.IsNull)
        Console.WriteLine($"  {frameCom.Characteristic()} {frameCom.ToleranceValueInProjectUnits()}" +
                          $" | {frameCom.PrimaryDatum()} | {frameCom.SecondaryDatum()} | {frameCom.TertiaryDatum()}");

    using var associationsCom = pmiEntityCom.GetAssociations();
    var count = associationsCom.AssociationCount();
    for (var i = 0; i < count; i++)
    {
        using var associationCom = associationsCom.GetAssociation(i);
        using var targetCom = associationCom.Node();               // ComWrapper<ICamIpcGeometryTreeNode>
        Console.WriteLine($"  {associationCom.Role()}: {targetCom.FullName()}");
    }
}
```

The casting helpers `AsPmiDimension()`, `AsPmiThread()`, `AsPmiToleranceFrame()`, `AsPmiDatum()` and
`AsPmiRoughness()` extend `ComWrapper<ICamIpcPmi>` and return a null wrapper when the object does not have the
interface, as in CAMAPI.

> **Direct access (IDL):** `pmiEntityCom.Invoke(e => { var ctx = new TExecuteContext(); var list = e.GetAssociations(ref ctx); ... })`
> — check `ctx.ResultStatus.Code` yourself after each raw call.

---

## 3. Pitfalls specific to IPC

- Each call is a round trip to ENCY. Walking the whole geometry tree and reading every text and curve of every
  annotation makes many calls: read only what you need.
- A dimension gives only its `DimensionKind` over IPC; its value with the tolerance is in `Text`.
- The association list is a snapshot, as in CAMAPI: take it again after the geometry tree changed.
- ENCY keeps the objects while your wrappers live. Dispose them before you disconnect.
