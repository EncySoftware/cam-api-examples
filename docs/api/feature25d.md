# 2.5D Features of Drawings — CAMAPI Reference

> Read the 2.5D features of the drawings (SCAD drawings) in the geometry tree: the outline of the part, holes, pockets, windows, slots, bosses and turned features — their levels, section loops, wall and edge attributes, array members, shapes — plus the part itself with its stock thickness and the views of the sheet, and the annotations (PMI) bound to each of them. You need it to build machining from a drawing: the feature gives the geometry in its own LCS, the bound annotations give tolerances, threads and roughness. Where the analysis of the drawing got a feature wrong, the part takes edits of it: bind or unbind an annotation, set a level, change the kind of a feature, add or delete a feature ([§8](#edits-of-the-drawing-analysis)).

**Namespace:** `CAMAPI.Feature25D`; the feature types are in `CAMAPI.FeatureFinder`, the annotations in `CAMAPI.Pmi`
**Helpers:** `Feature25DHelper`, `Feature25DViewHelper` and `Feature25DEditHelper` in `CAMAPI.DotnetHelper.Feature25D` (a namespace of its own, add the `using`); `GetFeaturesByType` in `FeatureFinderHelper`; the annotations — the Pmi helpers ([pmi.md](pmi.md))
**Over IPC:** not available. These interfaces are in process only: CAMIPC does not give them, and there is no `CAMIPC.Feature25D` library
**Related:** [feature-finder.md](feature-finder.md) (`ICamApiFeature`, `ICamApiFeatureFinder`), [pmi.md](pmi.md) (`ICamApiPmi`, `ICamApiPmiCallout`), [geometry.md §9](geometry.md#9-icamapicurve-and-icamapicurve5d) (`ICamApiCurve`)

---

## Table of Contents

1. [Concepts and conventions](#1-concepts-and-conventions)
2. [Getting the features](#2-getting-the-features)
3. [ICamApi25DFeature](#3-icamapi25dfeature)
4. [Levels and loops](#4-levels-and-loops)
5. [Shapes: ICamApi25DRectangle, ICamApi25DSlot](#5-shapes-icamapi25drectangle-icamapi25dslot)
6. [Turned features: ICamApi25DTurned, ICamApi25DSpan](#6-turned-features-icamapi25dturned-icamapi25dspan)
7. [Annotations: ICamApi25DPmiBinding](#7-annotations-icamapi25dpmibinding)
8. [ICamApi25DPart](#8-icamapi25dpart) — views of the sheet, [unbound annotations](#unbound-annotations), [edits of the drawing analysis](#edits-of-the-drawing-analysis)
9. [Enum reference](#9-enum-reference)
10. [Full example](#10-full-example)
11. [Pitfalls](#11-pitfalls)

---

## 1. Concepts and conventions

```
ICamApiFeatureFinder.GetFeaturesByType(caft25D…)
  ├─ ICamApiFeature  (FeatureType caft25DOutline..caft25DTurned)
  │    └─ (QI) ICamApi25DFeature
  │         ├─ Level[i]   → ICamApi25DLevel
  │         │                 ├─ Outer      → ICamApi25DLoop → GetCurve() → ICamApiCurve
  │         │                 └─ Island[j]  → ICamApi25DLoop
  │         ├─ Rectangle  → ICamApi25DRectangle   (ca25shRectangle, ca25shRoundedRectangle)
  │         ├─ Slot       → ICamApi25DSlot        (ca25shSlot)
  │         ├─ Turned     → ICamApi25DTurned → Span[i] → ICamApi25DSpan   (caft25DTurned)
  │         ├─ Callout    → ICamApiPmiCallout (+ ICamApiPmiThreadDesignation)
  │         └─ Pmi[i]     → ICamApi25DPmiBinding → Pmi → ICamApiPmi
  └─ ICamApiFeature  (FeatureType caft25DPart)
       └─ (QI) ICamApi25DPart
            ├─ Pmi[i]         → ICamApi25DPmiBinding
            ├─ View[i]        → ICamApi25DView        (views of the sheet)
            ├─ UnboundPmi[i]  → ICamApi25DPmiBinding  (annotations bound nowhere)
            ├─ Edit[i]        → ICamApi25DEdit        (edits of the drawing analysis)
            └─ BindPmi, UnbindPmi, SetLevel, SetFeatureKind, AddFeature, DeleteFeature, RemoveEdit
```

- **Feature types.** `caft25DOutline` — the outer contour of the part (the material inside). `caft25DHole`, `caft25DPocket`, `caft25DSlot`, `caft25DWindow` — cuts: the material inside the loops is removed between the levels. `caft25DBoss` — a body: the material inside stays. `caft25DTurned` — a turned feature ([§6](#6-turned-features-icamapi25dturned-icamapi25dspan)). `caft25DPart` — the part of the drawing: thickness, size and general annotations ([§8](#8-icamapi25dpart)).
- **A copy, not the drawing.** The features are a copy taken when the drawing was exported, not the drawing itself. The feature finder does not recognize them.
- **Geometry** is in the feature LCS (`ICamApiFeature.Lcs`, helper `Lcs()`): Z is the tool access direction, out of the material. Lengths are in project units, angles in degrees.
- **Indexes** are `0..Count-1`; an index outside is an error.
- **Absent items.** An interface property or result is nil when the item is absent: the helper returns a null wrapper — check `.IsNull`. A string is empty when absent; COM interop gives `null` for it, the helpers return `""`.
- **Texts "for the log"** (`Assumption`, `Note`, `Title`) explain the analysis: they come in English, are not localized, and are not for the user interface and not for parsing.
- **Live objects and copies.** `ICamApi25DFeature` and `ICamApi25DPart` are one object per feature and give its current data. The objects got from them — levels, loops, annotations, the shape, the turned surfaces, the views, the edits — are copies taken at the call and do not change.
- **Change.** The data change when the drawing is exported again or an edit is made ([§8](#edits-of-the-drawing-analysis)), and so does `ICamApiFeatureFinder.UpdateStamp`. Read a feature in one pass on the main thread (the export runs there too); read it again when `UpdateStamp` changes.

---

## 2. Getting the features

The features are listed by `ICamApiFeatureFinder.GetFeaturesByType` with a `caft25D…` type; each item is an `ICamApiFeature` that you cast to `ICamApi25DFeature` (or `ICamApi25DPart` for `caft25DPart`). The cast back to `ICamApiFeature` works too.

```csharp
using CAMAPI.DotnetHelper;
using CAMAPI.DotnetHelper.Feature25D;
using CAMAPI.FeatureFinder;

using var applicationCom = ComWrapper.Create(context.CamApplication);
using var projectCom = applicationCom.GetActiveProject();
using var finderCom = projectCom.FeatureFinder();             // ComWrapper<ICamApiFeatureFinder>
if (!finderCom.IsUpdating())
{
    using var listCom = finderCom.GetFeaturesByType(TCamApiFeatureType.caft25DHole);
    foreach (var featureCom in listCom.Enumerate())             // each item is disposed by the enumerator
    {
        using var featureCom25 = featureCom.As25DFeature();     // ComWrapper<ICamApi25DFeature>
        if (featureCom25.IsNull)
            continue;
        Console.WriteLine($"{featureCom.Caption()}: {featureCom25.Shape()}, {featureCom25.LevelCount()} levels");
    }
}
```

The snippets below use `featureCom25`, a `ComWrapper<ICamApi25DFeature>` got this way, and `using CAMAPI.Feature25D;` for the enums.

| Helper method | Returns | Description |
|---|---|---|
| `GetFeaturesByType(featureType)` on `ComWrapper<ICamApiFeatureFinder>` | `ComWrapper<ICamApiFeatureList>` | With `caft25DOutline..caft25DPart`: the features of the drawings in the geometry tree. While recognition is running (`IsUpdating()` is `true`) the call fails with `rsError` — the helper throws; ask again when `IsUpdating()` is `false` |
| `As25DFeature()` on `ComWrapper<ICamApiFeature>` | `ComWrapper<ICamApi25DFeature>` | The feature of a drawing; null wrapper when it is not one (`caft25DOutline..caft25DTurned`) |
| `As25DPart()` on `ComWrapper<ICamApiFeature>` | `ComWrapper<ICamApi25DPart>` | The part of a drawing; null wrapper when it is not one (`caft25DPart`) |
| `AsInstanceOf<ICamApiFeature>()` on `ComWrapper<ICamApi25DFeature>` or `ComWrapper<ICamApi25DPart>` | `ComWrapper<ICamApiFeature>?` | Back to the feature: `Id()`, `Caption()`, `FeatureType()`, `Lcs()` — see [feature-finder.md §6](feature-finder.md#6-icamapifeature--the-base-feature) |

Call `GetFeaturesByType` on the main thread only: there the list is checked against the geometry tree (a drawing removed from the tree, also to the undo bin, leaves it and `UpdateStamp` changes), and there it changes (the tree, an export of a drawing). From another thread the list is read without synchronization and may change during the call.

> **Direct access (IDL):** `ICamApiFeatureFinder.GetFeaturesByType(FeatureType, out TResultStatus)` → `ICamApiFeatureList`; QI `ICamApiFeature` → `ICamApi25DFeature` / `ICamApi25DPart`.

---

## 3. ICamApi25DFeature

| Helper method | Returns | Description |
|---|---|---|
| `DrawingNode()` | `string` | Full name of the drawing node in the geometry tree; the same at the part of the drawing (`ICamApi25DPart`) |
| `PlaneId()` | `long` | Drawing plane in SCAD |
| `DrawingFeatureId()` | `int` | Number of the feature in the drawing model; kept on repeated analysis, as `ICamApiFeature.Id` |
| `Shape()` | `TCamApi25DShape` | Shape of the section |
| `GetRectangle()` | `ComWrapper<ICamApi25DRectangle>` | Shape `ca25shRectangle`, `ca25shRoundedRectangle`: its sizes; null wrapper otherwise |
| `GetSlot()` | `ComWrapper<ICamApi25DSlot>` | Shape `ca25shSlot`: its sizes; null wrapper otherwise |
| `GetTurned()` | `ComWrapper<ICamApi25DTurned>` | Turned feature (`caft25DTurned`): title and surfaces; null wrapper otherwise |
| `IsIncomplete()` | `bool` | Some level is an assumption (see `Assumption`) |
| `IsAmbiguous()` | `bool` | The views of the drawing disagree about some level |
| `GetCallout()` | `ComWrapper<ICamApiPmiCallout>` | Summary of the callouts of the feature as the drawing analysis resolved them: the thread (an assumed one too, without a designation on the drawing — see `Assumption`), the screw, the depth, through, counterbore, countersink, chamfer, the diameter with its fit; values as written. The thread is `ICamApiPmiThreadDesignation` on the same object (`AsPmiThreadDesignation()`). The annotations it is made from are `Pmi`. Null wrapper when the drawing gives nothing; the outer contour of the part gives only its chamfer |
| `ThreadStart()` | `double` | Depth from the entry along Z where the thread begins: the thread is on a lower step of the hole, the steps above it are wider than the thread (a counterbore, a clearance hole above a slit across the hole). 0 — from the entry, or no thread |
| `ThreadLength()` | `double` | Length of the thread along Z by the drawing geometry, from its start (`ThreadStart`); 0 — no thread, or it goes to the bottom |
| `LevelCount()` | `int` | Levels from the top, heights decrease; the section of level `i` lies between levels `i` and `i+1` |
| `GetLevel(index)` | `ComWrapper<ICamApi25DLevel>` | Level `index` |
| `PlaceCount()` | `int` | Members of the feature: an array (`4X…`); one member — a single feature |
| `PlaceOffsetX(index)` | `double` | Offset of member `index` along LCS X |
| `PlaceOffsetY(index)` | `double` | Offset of member `index` along LCS Y |
| `PlaceRotation(index)` | `double` | Rotation of member `index` |
| `AssumptionCount()` | `int` | Assumptions made by the analysis |
| `Assumption(index)` | `string` | Assumption `index`, for the log |
| `SourceObjectCount()` | `int` | Drawing objects the feature was found from: edges and annotations |
| `SourceObjectId(index)` | `long` | Drawing object `index` |
| `PmiCount()` | `int` | Annotations of the feature with their roles |
| `GetPmi(index)` | `ComWrapper<ICamApi25DPmiBinding>` | Annotation `index` ([§7](#7-annotations-icamapi25dpmibinding)) |
| `IsEdited()` | `bool` | The feature has an edit of the user or an agent ([§8](#edits-of-the-drawing-analysis)): its kind, a level, an annotation, or it is added by an edit |
| `DiffersFromDrawing()` | `bool` | An edit of the feature is kept against the drawing: a level the drawing defines differently, the curves of an added feature changed (see `Assumption`) |

The callout summary is an `ICamApiPmiCallout` on an object of its own, without `ICamApiPmi`; read it with the helpers of [pmi.md §5](pmi.md#5-parsed-callouts-values-and-thread-designations) (`using CAMAPI.DotnetHelper.PmiParsed;`).

The thread of a hole begins `ThreadStart` deep from the entry along Z and goes on for `ThreadLength`; `ThreadLength` 0 — to the bottom. Whether there is a thread at all, and which, is in the callout summary (`GetCallout()`, its `ICamApiPmiThreadDesignation`).

### Array members

A point `p` of the loops goes to `R(PlaceRotation[i]) p + (PlaceOffsetX[i], PlaceOffsetY[i])` in the LCS XY plane: the rotation about the LCS origin, counterclockwise looking from +Z, then the offset. Member 0 has zero rotation and offset.

```csharp
using var levelCom = featureCom25.GetLevel(0);
using var outerCom = levelCom.GetOuter();
if (!outerCom.IsNull)
{
    using var curveCom = outerCom.GetCurve();
    if (!curveCom.IsNull)
    {
        var p = curveCom.GetPoint(curveCom.TMin());              // a point of the loop, feature LCS
        var placeCount = featureCom25.PlaceCount();
        for (var i = 0; i < placeCount; i++)
        {
            var a = featureCom25.PlaceRotation(i) * Math.PI / 180;   // degrees
            var x = p.X * Math.Cos(a) - p.Y * Math.Sin(a) + featureCom25.PlaceOffsetX(i);
            var y = p.X * Math.Sin(a) + p.Y * Math.Cos(a) + featureCom25.PlaceOffsetY(i);
            Console.WriteLine($"member {i}: ({x:0.###}, {y:0.###}, {p.Z:0.###})");
        }
    }
}
```

---

## 4. Levels and loops

### ICamApi25DLevel

A level of a feature and its section down to the next level.

| Helper method | Returns | Description |
|---|---|---|
| `Height()` | `double` | Height along the LCS Z axis, resolved: stock levels by the stock of the drawing (`ICamApi25DPart.Thickness`). You may recompute it by your own stock with `Reference` and `Offset` (the reference is taken along this feature's Z axis) |
| `Reference()` | `TCamApi25DLevelReference` | What the height is measured from |
| `Offset()` | `double` | Offset from the reference; for `ca25lrValue` the same as `Height` |
| `ReferenceFeatureId()` | `string` | For `ca25lrFeature`: `Id` of that feature (`ICamApiFeature.Id`); empty otherwise, and — for a feature read from an old file — while its SCAD project is not known |
| `ReferenceLevel()` | `int` | For `ca25lrFeature`: index of its level; -1 otherwise |
| `IsKnown()` | `bool` | `false` — the drawing does not define the level, the height is an assumption |
| `IsAmbiguous()` | `bool` | The views of the drawing disagree about the level |
| `GetOuter()` | `ComWrapper<ICamApi25DLoop>` | Outer loop of the section down to the next level (the same as above, if the walls go on); null wrapper — no section (the last level) |
| `IslandCount()` | `int` | Islands of the section; none without `Outer` |
| `GetIsland(index)` | `ComWrapper<ICamApi25DLoop>` | Island `index` of the section |

How `Height` follows from `Reference` and `Offset` — see [`TCamApi25DLevelReference`](#tcamapi25dlevelreference).

### ICamApi25DLoop

A closed loop of a section (`Outer`, `Island`): a curve and the attributes of its segments.

Direction: the material is on the left looking from +Z of the LCS. The outer loop of a body (`caft25DOutline`, `caft25DBoss`) goes counterclockwise, of a cut (`caft25DHole`, `caft25DPocket`, `caft25DSlot`, `caft25DWindow`) clockwise; islands go the other way.

| Helper method | Returns | Description |
|---|---|---|
| `GetCurve()` | `ComWrapper<ICamApiCurve>` | The loop in the feature LCS, at Z = `Height` of its level: lines and arcs. A new copy on every call — you may change it, for example `Inverse()`. Null wrapper — the loop could not be built; `SegmentCount` is 0 then |
| `SegmentCount()` | `int` | Segments of the loop as in the drawing (a full circle is one segment) |
| `SegmentStartParameter(index)` | `double` | Curve parameter where segment `index` starts |
| `SegmentEndParameter(index)` | `double` | Curve parameter where segment `index` ends |
| `SegmentIsOpen(index)` | `bool` | Open side: no wall, the tool enters from outside |
| `SegmentDraftAngle(index)` | `double` | Wall draft from the Z axis: 0 — vertical, > 0 — the section narrows with depth |
| `SegmentTopEdgeTreatment(index)` | `TCamApi25DEdgeTreatment` | Treatment of the upper edge of the wall |
| `SegmentTopEdgeSize(index)` | `double` | Size of the upper edge treatment: chamfer leg or fillet radius; 0 — none |
| `SegmentBottomEdgeTreatment(index)` | `TCamApi25DEdgeTreatment` | Treatment of the lower edge of the wall |
| `SegmentBottomEdgeSize(index)` | `double` | Size of the lower edge treatment; 0 — none |
| `CircleDiameter()` | `double` | The loop, outer or an island, is one full circle: its diameter (a step of a hole, a round island); otherwise 0 |

Segment `i` is the part of the curve — as `GetCurve` gives it, before any change of yours — from `SegmentStartParameter(i)` to `SegmentEndParameter(i)` along the curve. A segment may cross the seam of the curve (the seam is not always at a segment end): `End < Start` means `Start..TMax`, then `TMin..End`. A one-segment loop (a circle) is `TMin..TMax` or, when `End = Start`, the whole curve from `Start`.

```csharp
using var outerCom = levelCom.GetOuter();
if (!outerCom.IsNull)
{
    var segmentCount = outerCom.SegmentCount();
    for (var s = 0; s < segmentCount; s++)
    {
        Console.WriteLine($"segment {s}: t {outerCom.SegmentStartParameter(s):0.###}..{outerCom.SegmentEndParameter(s):0.###}" +
                          (outerCom.SegmentIsOpen(s) ? ", open" : "") +
                          $", draft {outerCom.SegmentDraftAngle(s)}" +
                          $", top {outerCom.SegmentTopEdgeTreatment(s)} {outerCom.SegmentTopEdgeSize(s)}" +
                          $", bottom {outerCom.SegmentBottomEdgeTreatment(s)} {outerCom.SegmentBottomEdgeSize(s)}");
    }
}
```

---

## 5. Shapes: ICamApi25DRectangle, ICamApi25DSlot

A copy taken at the call. A circle (`ca25shCircle`) has no shape object: its diameter is `CircleDiameter` of the loops of the levels.

### ICamApi25DRectangle (`ca25shRectangle`, `ca25shRoundedRectangle`)

| Helper method | Returns | Description |
|---|---|---|
| `Width()` | `double` | Width: the shorter side |
| `Length()` | `double` | Length: the longer side |
| `CornerRadius()` | `double` | Corner radius; 0 for `ca25shRectangle` |
| `Direction()` | `double` | Direction of the length from LCS X, counterclockwise looking from +Z, 0..180 |

### ICamApi25DSlot (`ca25shSlot`)

A slot with rounded ends.

| Helper method | Returns | Description |
|---|---|---|
| `Width()` | `double` | Width: the diameter of the ends |
| `Length()` | `double` | Length from end to end |
| `Direction()` | `double` | Direction of the length from LCS X, counterclockwise looking from +Z, 0..180 |

```csharp
switch (featureCom25.Shape())
{
    case TCamApi25DShape.ca25shRectangle:
    case TCamApi25DShape.ca25shRoundedRectangle:
    {
        using var rectangleCom = featureCom25.GetRectangle();
        Console.WriteLine($"{rectangleCom.Length()} x {rectangleCom.Width()} R{rectangleCom.CornerRadius()} at {rectangleCom.Direction()} deg");
        break;
    }
    case TCamApi25DShape.ca25shSlot:
    {
        using var slotCom = featureCom25.GetSlot();
        Console.WriteLine($"slot {slotCom.Length()} x {slotCom.Width()} at {slotCom.Direction()} deg");
        break;
    }
}
```

---

## 6. Turned features: ICamApi25DTurned, ICamApi25DSpan

A turned feature (`caft25DTurned`) has no levels; `GetTurned()` gives its surfaces, a copy taken at the call. Its LCS: the origin on the axis at the left end, Z — the axis.

| Helper method | Returns | Description |
|---|---|---|
| `Title()` | `string` | Title made by the drawing analysis, for the log |
| `SpanCount()` | `int` | Surfaces along the axis |
| `GetSpan(index)` | `ComWrapper<ICamApi25DSpan>` | Surface `index` |

`ICamApi25DSpan` is a surface from `StartZ` to `EndZ` along the axis, radius `StartRadius` at `StartZ` to `EndRadius` at `EndZ`: a cylinder, a cone, or — when `StartZ = EndZ` — a ring face.

| Helper method | Returns | Description |
|---|---|---|
| `StartZ()` | `double` | Start along the axis |
| `EndZ()` | `double` | End along the axis |
| `StartRadius()` | `double` | Radius at `StartZ` |
| `EndRadius()` | `double` | Radius at `EndZ` |
| `IsInner()` | `bool` | Inner surface (a bore) |

```csharp
using var turnedCom = featureCom25.GetTurned();
if (!turnedCom.IsNull)
{
    var spanCount = turnedCom.SpanCount();
    for (var i = 0; i < spanCount; i++)
    {
        using var spanCom = turnedCom.GetSpan(i);
        Console.WriteLine($"{(spanCom.IsInner() ? "bore" : "outside")} Z {spanCom.StartZ()}..{spanCom.EndZ()}" +
                          $" R {spanCom.StartRadius()}..{spanCom.EndRadius()}");
    }
}
```

---

## 7. Annotations: ICamApi25DPmiBinding

An annotation of a feature (`ICamApi25DFeature.GetPmi(i)`) or of the part (`ICamApi25DPart.GetPmi(i)`) and how it is bound to it; an annotation bound nowhere comes the same way from `ICamApi25DPart.GetUnboundPmi(i)` ([§8](#unbound-annotations)).

| Helper method | Returns | Description |
|---|---|---|
| `GetPmi()` | `ComWrapper<ICamApiPmi>` | The annotation as it was when the drawing was exported; never null. The interface of its `Kind` and `ICamApiPmiCallout`, `ICamApiPmiThreadDesignation` are on the same object when the drawing gives them — see [pmi.md](pmi.md#3-icamapipmi--what-an-annotation-is) |
| `Role()` | `TCamApi25DPmiRole` | What the annotation gives to the feature |
| `Parameter()` | `TCamApi25DPmiParameter` | What the annotation defines |
| `ParameterIndex()` | `int` | For `ca25ppDiameter` — the level whose loop is the circle of that diameter; for `ca25ppDepth`, `ca25ppHeight` — the level (`GetLevel`); for `ca25ppDimensionSurface` — the dimension in the `Pmi` of the feature; -1 otherwise or not known |
| `TitleBlockField()` | `string` | For `ca25ppTitleBlock` — the name of the field of the title block (material, mass…); empty otherwise |
| `Note()` | `string` | Mismatch with the geometry or with the count, for the log; empty — none |
| `Confidence()` | `double` | Confidence of the binding, 0..1 |
| `BindMethod()` | `TCamApi25DBindMethod` | How the annotation was bound |
| `SourceObjectId()` | `long` | Drawing object of the annotation; -1 — none (a hole table row without a tag) |
| `Author()` | `TCamApi25DEditAuthor` | Who bound it: the analysis, the user or an agent (an edit, [§8](#edits-of-the-drawing-analysis)) |

```csharp
using CAMAPI.DotnetHelper.PmiParsed;

var pmiCount = featureCom25.PmiCount();
for (var i = 0; i < pmiCount; i++)
{
    using var bindingCom = featureCom25.GetPmi(i);
    using var pmiCom = bindingCom.GetPmi();
    Console.WriteLine($"{bindingCom.Role()} / {bindingCom.Parameter()} [{bindingCom.ParameterIndex()}]" +
                      $" ({bindingCom.Confidence():0.##}): {pmiCom.Text()}");

    using var threadCom = pmiCom.AsPmiThreadDesignation();   // a hole callout that names a thread
    if (!threadCom.IsNull)
        Console.WriteLine($"  thread {threadCom.Designation()}, P {threadCom.Pitch()}, class {threadCom.ToleranceClass()}");
}
```

---

## 8. ICamApi25DPart

The part of a drawing: the feature of type `caft25DPart` cast with `As25DPart()`. LCS: X, Y — the main view from the lower left corner of its extents, Z up from the back face; the stock is `0..Thickness` along Z. A feature belongs to the part with the same `DrawingNode`.

| Helper method | Returns | Description |
|---|---|---|
| `DrawingNode()` | `string` | Full name of the drawing node in the geometry tree; the same at the features of the drawing |
| `PlaneId()` | `long` | Drawing plane in SCAD |
| `IsAnalyzed()` | `bool` | The drawing was analyzed |
| `Thickness()` | `double` | Stock thickness along Z; 0 — not defined |
| `Size()` | `TST3DPoint` | Part extents: X, Y — of the main view, Z — the same as `Thickness` |
| `PmiCount()` | `int` | General annotations of the part: general roughness, technical requirements, fields of the title block (`BindMethod` `ca25bmGeneral`). A field of the title block with the material, the surface treatment or the heat treatment comes twice, as two bindings of the same annotation: the field (`ca25ppTitleBlock`) and its meaning (`ca25ppMaterial`, `ca25ppSurfaceTreatment`, `ca25ppHeatTreatment`) |
| `GetPmi(index)` | `ComWrapper<ICamApi25DPmiBinding>` | Annotation `index` |
| `TextUnits()` | `TCamApiPmiWrittenUnits` | Units of the drawing text: what a number written without a unit is in — the units of the file the drawing was imported from. `pwuNone` — not known (a drawing made in SCAD: project units) or neither mm nor inches. Values in project units: `ICamApiPmiValue.NominalInProjectUnits` |
| `ViewCount()` | `int` | Views of the sheet the drawing analysis tied to the part: the main view and the views projected from it (side views, sections, details); a view it could not tie (an isometric view) or a view without a scale is not here. 0 — the drawing was not analyzed, or the part was read from a file written before the views were kept: export the drawing again |
| `GetView(index)` | `ComWrapper<ICamApi25DView>` | View `index` ([below](#views-of-the-sheet-icamapi25dview)) |
| `UnboundPmiCount()` | `int` | Annotations of the drawing bound neither to a feature nor to the part ([below](#unbound-annotations)) |
| `GetUnboundPmi(index)` | `ComWrapper<ICamApi25DPmiBinding>` | Unbound annotation `index` |
| `EditCount()` | `int` | Edits of the drawing analysis by the user and agents, in their order ([below](#edits-of-the-drawing-analysis)) |
| `GetEdit(index)` | `ComWrapper<ICamApi25DEdit>` | Edit `index` ([below](#icamapi25dedit)) |
| `BindPmi`, `UnbindPmi`, `SetLevel`, `SetFeatureKind`, `AddFeature`, `DeleteFeature` | `TCamApi25DEditStatus` | Edits of the drawing analysis ([below](#edits-of-the-drawing-analysis)) |
| `RemoveEdit(index)` | `bool` | Remove edit `index` of the list, as if it was not made; `false` — the index is out of the list |

The material, the surface treatment and the heat treatment are the `Text` of the annotation bound with that parameter:

```csharp
using CAMAPI.DotnetHelper;
using CAMAPI.DotnetHelper.Feature25D;
using CAMAPI.Feature25D;

// partCom: ComWrapper<ICamApi25DPart>
var pmiCount = partCom.PmiCount();
for (var i = 0; i < pmiCount; i++)
{
    using var bindingCom = partCom.GetPmi(i);
    if (bindingCom.Parameter() != TCamApi25DPmiParameter.ca25ppMaterial)
        continue;
    using var pmiCom = bindingCom.GetPmi();
    Console.WriteLine($"material: {pmiCom.Text()}");
}
```

The general edge break of the part (`ca25ppEdgeBreak`) gives the size of its chamfer or round in the callout of the annotation: `AsPmiCallout()` of `bindingCom.GetPmi()` ([pmi.md §5](pmi.md#5-parsed-callouts-values-and-thread-designations)).

### Views of the sheet: ICamApi25DView

A view of the drawing sheet tied to the part (`GetView(index)`): where it lies on the sheet and how it shows the part — a copy taken at the call. Helper: `Feature25DViewHelper` (`CAMAPI.DotnetHelper.Feature25D`).

| Helper method | Returns | Description |
|---|---|---|
| `IsMain()` | `bool` | The main view: the X and Y of the part are taken from it |
| `SheetMin()` | `TST2DPoint` | Corner of the extents of the view on the sheet with the least X and Y |
| `SheetMax()` | `TST2DPoint` | Corner of the extents of the view on the sheet with the greatest X and Y |
| `SheetOrigin()` | `TST2DPoint` | Point of the sheet where the view shows `PartOrigin` |
| `PartOrigin()` | `TST3DPoint` | Point of the part shown at `SheetOrigin`; along `N` (below) it lies on the cutting plane when the view is a section |
| `PartDirectionAlongSheetX()` | `TST3DPoint` | Direction of the part the view shows along the X of the sheet: a unit vector, perpendicular to `PartDirectionAlongSheetY` |
| `PartDirectionAlongSheetY()` | `TST3DPoint` | Direction of the part the view shows along the Y of the sheet: a unit vector |
| `Scale()` | `double` | Scale of the view as written on the drawing: length on the sheet per length of the part, 1 — natural size, 0.5 — 1:2; always greater than 0 |

- **Coordinates.** The sheet points (`SheetMin`, `SheetMax`, `SheetOrigin`) are in the coordinates of the drawing plane, as the objects of the plane in the drawing API (SCADAPI); to the model they go by the matrix of the plane (`IScadApiPlane.Matrix`), then by `IScadApiModel.GetDrawingToModelMatrix`. The part points and directions (`PartOrigin`, `PartDirectionAlongSheetX`, `PartDirectionAlongSheetY`) are in the LCS of the part (`Lcs()` of the `caft25DPart` feature).
- **Part to sheet.** A part point `P` is drawn at the sheet point `SheetOrigin + Scale * (D * PartDirectionAlongSheetX, D * PartDirectionAlongSheetY)`, `D = P - PartOrigin`; `*` between two vectors is the dot product.
- **Sheet to part.** A sheet point `S` of the view shows the part points `PartOrigin + ((S - SheetOrigin).X * PartDirectionAlongSheetX + (S - SheetOrigin).Y * PartDirectionAlongSheetY) / Scale + t * N`, `N = PartDirectionAlongSheetX x PartDirectionAlongSheetY` (the cross product) — the direction to the viewer: the view looks at the part along `-N`.

```csharp
// partCom: ComWrapper<ICamApi25DPart>; p: TST3DPoint in the LCS of the part
var viewCount = partCom.ViewCount();
for (var i = 0; i < viewCount; i++)
{
    using var viewCom = partCom.GetView(i);
    var origin = viewCom.PartOrigin();
    var alongX = viewCom.PartDirectionAlongSheetX();
    var alongY = viewCom.PartDirectionAlongSheetY();
    var sheetOrigin = viewCom.SheetOrigin();
    var scale = viewCom.Scale();
    var dx = p.X - origin.X;
    var dy = p.Y - origin.Y;
    var dz = p.Z - origin.Z;
    var sheetX = sheetOrigin.X + scale * (dx * alongX.X + dy * alongX.Y + dz * alongX.Z);
    var sheetY = sheetOrigin.Y + scale * (dx * alongY.X + dy * alongY.Y + dz * alongY.Z);
    Console.WriteLine($"view {i}{(viewCom.IsMain() ? " (main)" : "")}: sheet ({sheetX:0.###}, {sheetY:0.###})");
}
```

> **Direct access (IDL):** `ICamApi25DPart.ViewCount`, `View[Index]` → `ICamApi25DView`; the members of `ICamApi25DView` are read-only properties.

### Unbound annotations

`UnboundPmiCount()` / `GetUnboundPmi(index)` give the annotations of the drawing bound neither to a feature nor to the part: dimensions, leaders, roughness marks, tolerance frames, datums, texts out of the title block and the tables. Each comes as an `ICamApi25DPmiBinding` with `Role` `ca25prGeneral` and `Parameter` `ca25ppUnknown`; its `SourceObjectId()` is what `BindPmi` takes to bind it.

### Edits of the drawing analysis

An agent corrects what the analysis of the drawing found with the edit methods of the part. Each edit is kept by SCAD with the drawing, apart from what the analysis found, and every analysis merges it with what it finds: running Analyze drawing again does not replace it. The project is saved with it, and each edit is one undo step of SCAD. The edits are listed by `EditCount()` / `GetEdit(index)` ([ICamApi25DEdit](#icamapi25dedit)), the agent's own ones with `Author` `ca25eaAgent`.

- **Which features.** An edit applies to the features of the drawing that keeps this part. A feature is named by its `DrawingFeatureId()` (an `int`, not the string `ICamApiFeature.Id`); -1 names the part where the method allows it.
- **Result.** Each method returns a `TCamApi25DEditStatus`: `ca25esApplied` and `ca25esConflict` — the edit is taken; any other value — it is not taken and no edit is added ([enum](#tcamapi25deditstatus)). The helpers return the status and do not throw on it.
- **When the features change.** The features and the part get the result at once; while a feature recognition runs, when it ends. Then `ICamApiFeatureFinder.UpdateStamp` changes; the feature numbers stay, so operations keep their features.
- **Main thread only.** A call from another thread is an error.
- **`note`** — why the edit is made, for the log of the edits (`ICamApi25DEdit.Note`); an edit repeated on many drawings goes into the analysis. The helpers default it to `""`, except `AddFeature`, where it is required.

| Helper method | Description |
|---|---|
| `BindPmi(sourceObjectId, featureId, role, parameter, parameterIndex, note = "")` | Bind annotation `sourceObjectId` (bound, unbound or of the part) to feature `featureId` (-1 — to the part) with `role`, `parameter` and `parameterIndex` as in `ICamApi25DPmiBinding`: for `ca25ppDiameter`, `ca25ppDepth`, `ca25ppHeight` the level, for `ca25ppDimensionSurface` the annotation of the feature, -1 otherwise. At a feature it replaces the bindings of that annotation to it; at the part, the binding with the same `parameter`. A callout bound as `ca25prSize`, `ca25prCallout` or `ca25prDepth` goes to the callout summary of the feature (`GetCallout()`), its thread to the caption of the feature. Bound as `ca25ppDepth` or `ca25ppHeight` of a level from 1 on, the annotation sets that level by its number, as the analysis does (a depth not shallower than the stock, or a through one, puts the level at the stock bottom); where the drawing gives the level otherwise, the edit is kept with `ca25esConflict` and the feature differs from the drawing; the annotations bound to that level that no longer agree with it become unbound |
| `UnbindPmi(sourceObjectId, featureId, note = "")` | Unbind annotation `sourceObjectId` from feature `featureId` (-1 — from the part). Bound nowhere else, it becomes unbound (`GetUnboundPmi`) |
| `SetLevel(featureId, levelIndex, reference, offset, isKnown = true, note = "")` | Set level `levelIndex` of feature `featureId`: `reference` and `offset` as in `ICamApi25DLevel` — `ca25lrStockTop`, -10: 10 deep from the top of the stock; `ca25lrStockBottom`, 0: through; `ca25lrValue`: `offset` is the height; `ca25lrFeature` is not taken. `isKnown` false keeps the level an assumption. A level the drawing defines differently keeps the edit and gives `ca25esConflict` |
| `SetFeatureKind(featureId, kind, note = "")` | Change the kind of feature `featureId` between a cut (hole, pocket, window, slot) and a boss: the loops change their direction, the levels stay. Not for the outer contour of the part and not for a turned feature |
| `AddFeature(kind, curveIds, openCurveIds, fromBack, bottomReference, bottomOffset, isKnown, note, out featureId)` | Add a feature of `kind` by curves of the drawing, given by their drawing objects: lines, arcs, circles, contours — the feature takes the closed contour of the largest area they make. `openCurveIds` — those of them that are open sides (empty — none). The contour lies in a view of the part (the main view first); Z goes to the viewer of that view, and `fromBack` turns it away from the viewer: the feature opens on the far side of the part. The top level is the top of the stock along Z; the bottom level is `bottomReference`, `bottomOffset`, `isKnown` as in `SetLevel`. `featureId` — the number of the new feature, never given before. A feature the analysis later finds by the same curves is taken into the added one, with its annotations. When the curves are deleted, the feature stays as it was added and the edit gets `ca25esConflict`. `curveIds` and `openCurveIds` are `ReadOnlySpan<long>` (pass a `long[]`) |
| `DeleteFeature(featureId, note = "")` | Delete feature `featureId`: its annotations bound nowhere else become unbound, and the levels of other features referenced to its levels become fixed heights. For a feature added by an edit, the adding is removed. Not for the outer contour of the part and not for a turned feature |
| `RemoveEdit(index)` | Remove edit `index` of `GetEdit` as if it was not made — one undo step of SCAD; main thread only. `false` — the index is out of the list |

```csharp
using CAMAPI.DotnetHelper;
using CAMAPI.DotnetHelper.Feature25D;
using CAMAPI.Feature25D;

// partCom: ComWrapper<ICamApi25DPart>; holeCom: ComWrapper<ICamApi25DFeature> of the same drawing;
// depthText: the text of the dimension to bind; main thread
var unboundCount = partCom.UnboundPmiCount();
for (var i = 0; i < unboundCount; i++)
{
    using var bindingCom = partCom.GetUnboundPmi(i);
    using var pmiCom = bindingCom.GetPmi();
    if (pmiCom.Text() != depthText)
        continue;
    // the depth of level 1 of the hole from its top level: the level takes the depth the dimension gives
    var status = partCom.BindPmi(bindingCom.SourceObjectId(), holeCom.DrawingFeatureId(),
        TCamApi25DPmiRole.ca25prDepth, TCamApi25DPmiParameter.ca25ppDepth, 1, "depth dimension next to the hole");
    if (status != TCamApi25DEditStatus.ca25esApplied && status != TCamApi25DEditStatus.ca25esConflict)
        Console.WriteLine($"not taken: {status}");
    break;
}

// a pocket the analysis did not find, 5 deep from the top of the stock
long[] curveIds = { 101, 102, 103, 104 };   // drawing objects of its contour
var addStatus = partCom.AddFeature(TCamApi25DFeatureKind.ca25fkPocket, curveIds, Array.Empty<long>(), false,
    TCamApi25DLevelReference.ca25lrStockTop, -5, true, "pocket missed by the analysis", out var pocketId);
```

#### ICamApi25DEdit

An edit of the drawing analysis by the user or an agent (`GetEdit(index)`) — a copy taken at the call. An edit stands above the analysis: where the drawing gives otherwise, the edit stays and `Status` tells it. The fields an operation does not use are empty: -1, the `…Unknown` value of the enum, 0. Helper: `Feature25DEditHelper` (`CAMAPI.DotnetHelper.Feature25D`).

| Helper method | Returns | Description |
|---|---|---|
| `Operation()` | `TCamApi25DEditOperation` | What the edit does |
| `Author()` | `TCamApi25DEditAuthor` | Who made it |
| `Status()` | `TCamApi25DEditStatus` | How it lies after the last analysis |
| `FeatureId()` | `int` | The feature (`DrawingFeatureId`); -1 — the part (binding of an annotation) |
| `SourceObjectId()` | `long` | `ca25eoBindPmi`, `ca25eoUnbindPmi`: drawing object of the annotation |
| `Role()` | `TCamApi25DPmiRole` | `ca25eoBindPmi`: what the annotation gives |
| `Parameter()` | `TCamApi25DPmiParameter` | `ca25eoBindPmi`: what the annotation defines |
| `ParameterIndex()` | `int` | `ca25eoBindPmi`: the level or the annotation the parameter refers to, as `ICamApi25DPmiBinding.ParameterIndex` |
| `LevelIndex()` | `int` | `ca25eoSetLevel`: the level |
| `Reference()` | `TCamApi25DLevelReference` | `ca25eoSetLevel`: what the level is measured from; `ca25eoAddFeature`: of the bottom level |
| `Offset()` | `double` | `ca25eoSetLevel`: offset from the reference along the feature Z, as `ICamApi25DLevel.Offset`; `ca25eoAddFeature`: of the bottom level |
| `IsKnown()` | `bool` | `ca25eoSetLevel`, `ca25eoAddFeature`: the level is known (`false` — an assumption, as `ICamApi25DLevel.IsKnown`) |
| `FeatureKind()` | `TCamApi25DFeatureKind` | `ca25eoSetFeatureKind`, `ca25eoAddFeature`: the kind |
| `CurveCount()` | `int` | `ca25eoAddFeature`: curves of the drawing the feature is made by |
| `CurveId(index)` | `long` | Curve `index`: its drawing object |
| `CurveIsOpen(index)` | `bool` | Curve `index` is an open side of the contour: no wall, the tool enters from outside |
| `Note()` | `string` | Why the edit was made, as the author gave it, for the log |
| `IsFromBack()` | `bool` | `ca25eoAddFeature`: the feature opens on the far side of its view (Z away from the viewer: a back feature) |

```csharp
var editCount = partCom.EditCount();
for (var i = 0; i < editCount; i++)
{
    using var editCom = partCom.GetEdit(i);
    Console.WriteLine($"{i}: {editCom.Operation()} by {editCom.Author()}, feature {editCom.FeatureId()}: " +
                      $"{editCom.Status()} {editCom.Note()}");
}
```

> **Direct access (IDL):** the edit methods of `ICamApi25DPart` return `TCamApi25DEditStatus` and take no `TResultStatus`; `AddFeature` takes the curve ids as a pointer and a count (`CurveIds`, `CurveCount`, `OpenCurveIds`, `OpenCurveCount`) — the helper passes them from the spans.

---

## 9. Enum reference

The numeric values are fixed; new values are only appended at the end. Treat a value you do not know as the fallback named for each enum.

### Feature types (`TCamApiFeatureType`, `CAMAPI.FeatureFinder`)

| Value | Name | Cast |
|---|---|---|
| 19 | `caft25DOutline` | `ICamApi25DFeature` — part outline |
| 20 | `caft25DHole` | `ICamApi25DFeature` — hole |
| 21 | `caft25DPocket` | `ICamApi25DFeature` — pocket |
| 22 | `caft25DWindow` | `ICamApi25DFeature` — through window |
| 23 | `caft25DSlot` | `ICamApi25DFeature` — slot |
| 24 | `caft25DBoss` | `ICamApi25DFeature` — boss |
| 25 | `caft25DTurned` | `ICamApi25DFeature` — turned surface; `GetTurned()` |
| 26 | `caft25DPart` | `ICamApi25DPart` — the part: thickness, size and general annotations |

### TCamApi25DShape

Shape of the section. Fallback: `ca25shUnknown`.

| Value | Name | Meaning |
|---|---|---|
| 0 | `ca25shUnknown` | The source does not tell the shape |
| 1 | `ca25shProfile` | Arbitrary contour |
| 2 | `ca25shCircle` | Circle: the diameter is `CircleDiameter` of the loops of the levels |
| 3 | `ca25shRectangle` | Rectangle: `GetRectangle()` |
| 4 | `ca25shRoundedRectangle` | Rectangle with rounded corners: `GetRectangle()` |
| 5 | `ca25shSlot` | Slot with rounded ends: `GetSlot()` |

### TCamApi25DLevelReference

What the height of a level is measured from. Fallback: `ca25lrUnknown`.

| Value | Name | Meaning |
|---|---|---|
| 0 | `ca25lrUnknown` | The source does not tell the reference: only `Height` |
| 1 | `ca25lrValue` | Fixed height along the LCS Z axis: `Height = Offset` |
| 2 | `ca25lrStockTop` | Top of the stock: `Height` = the stock top taken along the Z axis of this feature's LCS + `Offset` |
| 3 | `ca25lrStockBottom` | Bottom of the stock: `Height` = the stock bottom taken along the Z axis of this feature's LCS + `Offset` |
| 4 | `ca25lrFeature` | A level of another feature (`ReferenceFeatureId`, `ReferenceLevel`): `Height` = the point of that level (in its own LCS it is at its `Height`) taken along the Z axis of this feature's LCS + `Offset`. The two LCS differ: the heights are not added |

### TCamApi25DEdgeTreatment

Treatment of a wall edge. Fallback: `ca25etNone`.

| Value | Name | Meaning |
|---|---|---|
| 0 | `ca25etNone` | Sharp edge |
| 1 | `ca25etChamfer` | Chamfer: the size is its leg |
| 2 | `ca25etFillet` | Fillet: the size is its radius |

### TCamApi25DPmiRole

What an annotation gives to the feature. Fallback: `ca25prUnknown`.

| Value | Name | Meaning |
|---|---|---|
| 0 | `ca25prUnknown` | The source does not tell the role |
| 1 | `ca25prSize` | Size of the feature |
| 2 | `ca25prLocation` | Location of the feature |
| 3 | `ca25prSurface` | Requirement to a surface: roughness, tolerance frame, datum |
| 4 | `ca25prCallout` | Callout of the feature: a hole, a slot, a thread… |
| 5 | `ca25prDepth` | Depth or height of a level |
| 6 | `ca25prGeneral` | General for the part: general roughness, technical requirements |

### TCamApi25DBindMethod

How an annotation was bound to the feature. Fallback: `ca25bmUnknown`.

| Value | Name | Meaning |
|---|---|---|
| 0 | `ca25bmUnknown` | The source does not tell how |
| 1 | `ca25bmLink` | By an explicit link of the annotation to the geometry in the drawing |
| 2 | `ca25bmAnchor` | By the anchor point of the annotation |
| 3 | `ca25bmTip` | By the arrow tip |
| 4 | `ca25bmPoint` | By a point on the geometry |
| 5 | `ca25bmGeneral` | General annotation of the part (`ICamApi25DPart.Pmi`): not bound to the geometry |

### TCamApi25DPmiParameter

What an annotation defines in the feature (`Parameter`); the level or the annotation it refers to is `ParameterIndex`. Fallback: `ca25ppUnknown`.

| Value | Name | Meaning |
|---|---|---|
| 0 | `ca25ppUnknown` | The source does not tell what the annotation defines |
| 1 | `ca25ppDiameter` | Diameter of a round level: `ParameterIndex` — the level |
| 2 | `ca25ppWidth` | Width of a slot or of a rectangle |
| 3 | `ca25ppLength` | Length of a rectangle |
| 4 | `ca25ppCornerRadius` | Corner radius of a rectangle |
| 5 | `ca25ppRadius` | Radius |
| 6 | `ca25ppSize` | A size of the feature the analysis did not name |
| 7 | `ca25ppAngle` | Angle |
| 8 | `ca25ppBoltCircle` | Bolt circle diameter of an array |
| 9 | `ca25ppThread` | Thread |
| 10 | `ca25ppDepth` | Depth of a level from the top level: `ParameterIndex` — the level |
| 11 | `ca25ppHeight` | Height of a level above the stock bottom: `ParameterIndex` — the level |
| 12 | `ca25ppThreadLength` | Length of the thread from the entry |
| 13 | `ca25ppDimensionSurface` | Requirement to the surface a dimension measures: `ParameterIndex` — that dimension in the `Pmi` of the feature, -1 — it is not among them |
| 14 | `ca25ppOtherSurfaces` | General roughness of the other surfaces of the part |
| 15 | `ca25ppRequirement` | Item of the technical requirements of the part |
| 16 | `ca25ppGeneralNote` | General note of the part |
| 17 | `ca25ppText` | Other text of the part |
| 18 | `ca25ppTitleBlock` | Field of the title block: `TitleBlockField` |
| 19 | `ca25ppMaterial` | Material of the part (a technical requirement or a field of the title block): the text of the annotation is the material. The field of the title block comes twice: `ca25ppTitleBlock` and `ca25ppMaterial` (`ICamApi25DPart.Pmi`) |
| 20 | `ca25ppEdgeBreak` | General edge break of the part: the size of the chamfer or the round is in the callout of the annotation (`ICamApiPmiCallout`) |
| 21 | `ca25ppSurfaceTreatment` | Surface treatment or coating of the part (a technical requirement or a field of the title block): the text of the annotation is the treatment. The field of the title block comes twice: `ca25ppTitleBlock` and `ca25ppSurfaceTreatment` (`ICamApi25DPart.Pmi`) |
| 22 | `ca25ppHeatTreatment` | Heat treatment of the part (a technical requirement or a field of the title block): the text of the annotation is the treatment. The field of the title block comes twice: `ca25ppTitleBlock` and `ca25ppHeatTreatment` (`ICamApi25DPart.Pmi`) |

### TCamApi25DEditAuthor

Who bound an annotation (`ICamApi25DPmiBinding.Author`) or made an edit (`ICamApi25DEdit.Author`). Fallback: `ca25eaUnknown`.

| Value | Name | Meaning |
|---|---|---|
| 0 | `ca25eaUnknown` | The source does not tell |
| 1 | `ca25eaAnalysis` | The drawing analysis |
| 2 | `ca25eaUser` | The user: an edit on the Features page of the drawing |
| 3 | `ca25eaAgent` | An agent: an edit through this API (`BindPmi` and the other edit methods of `ICamApi25DPart`) |

### TCamApi25DEditOperation

What an edit does (`ICamApi25DEdit.Operation`). Fallback: `ca25eoUnknown`.

| Value | Name | Meaning |
|---|---|---|
| 0 | `ca25eoUnknown` | The source does not tell |
| 1 | `ca25eoBindPmi` | An annotation bound to a feature or to the part (`BindPmi`) |
| 2 | `ca25eoUnbindPmi` | An annotation unbound from a feature or from the part (`UnbindPmi`) |
| 3 | `ca25eoSetLevel` | A level of a feature set (`SetLevel`) |
| 4 | `ca25eoSetFeatureKind` | The kind of a feature changed (`SetFeatureKind`) |
| 5 | `ca25eoAddFeature` | A feature added by curves of the drawing (`AddFeature`) |
| 6 | `ca25eoDeleteFeature` | A feature deleted (`DeleteFeature`) |

### TCamApi25DEditStatus

How an edit lies: the result of an edit method and `ICamApi25DEdit.Status`. An edit that is not applied when it is made does not go to the list of the edits. Fallback: `ca25esUnknown`.

| Value | Name | Meaning |
|---|---|---|
| 0 | `ca25esUnknown` | The source does not tell |
| 1 | `ca25esApplied` | Applied |
| 2 | `ca25esConflict` | Applied, but the drawing gives otherwise (a level the drawing defines differently, the curves of an added feature changed): the edit is kept, the feature differs from the drawing (`ICamApi25DFeature.DiffersFromDrawing`) |
| 3 | `ca25esNoFeature` | No feature with that number (`DrawingFeatureId`) |
| 4 | `ca25esNoAnnotation` | No such annotation: the object is deleted, is not an annotation, or the annotation is not bound there |
| 5 | `ca25esNoLevel` | No such level, or the parameter index is out of the levels (the annotations) of the feature |
| 6 | `ca25esRefused` | The edit does not fit the feature: the outer contour of the part, a turned feature, a level referenced to another feature, a title block field |
| 7 | `ca25esNoContour` | Adding a feature: a curve is not in the drawing, or the curves make no closed contour inside a view of the part |
| 8 | `ca25esBadData` | The edit is malformed: an unknown value, a role or a kind not given |
| 9 | `ca25esNotAnalyzed` | The drawing was not analyzed (no Analyze drawing on its plane), or SCAD does not take edits |

### TCamApi25DFeatureKind

Kind of a feature in an edit (`SetFeatureKind`, `AddFeature`), as `TCamApiFeatureType` `caft25DHole..caft25DBoss`. Fallback: `ca25fkUnknown`.

| Value | Name | Meaning |
|---|---|---|
| 0 | `ca25fkUnknown` | Not given |
| 1 | `ca25fkHole` | Hole (`caft25DHole`): a cut |
| 2 | `ca25fkPocket` | Pocket (`caft25DPocket`): a cut |
| 3 | `ca25fkWindow` | Through window (`caft25DWindow`): a cut |
| 4 | `ca25fkSlot` | Slot (`caft25DSlot`): a cut |
| 5 | `ca25fkBoss` | Boss (`caft25DBoss`): a body, the material inside stays |

---

## 10. Full example

A utility extension lists the parts and the features of the drawings of the active project: levels, loops, the callout summary and the assumptions. It only reads; the edits are in [§8](#edits-of-the-drawing-analysis).

```csharp
using CAMAPI.Application;
using CAMAPI.DotnetHelper;
using CAMAPI.DotnetHelper.Feature25D;
using CAMAPI.DotnetHelper.PmiParsed;
using CAMAPI.FeatureFinder;

private static readonly TCamApiFeatureType[] DrawingFeatureTypes =
{
    TCamApiFeatureType.caft25DOutline, TCamApiFeatureType.caft25DHole, TCamApiFeatureType.caft25DPocket,
    TCamApiFeatureType.caft25DWindow, TCamApiFeatureType.caft25DSlot, TCamApiFeatureType.caft25DBoss,
    TCamApiFeatureType.caft25DTurned
};

// Call on the main thread
public static void ListDrawingFeatures(ComWrapper<ICamApiApplication> applicationCom, TextWriter output)
{
    using var projectCom = applicationCom.GetActiveProject();
    using var finderCom = projectCom.FeatureFinder();
    if (finderCom.IsUpdating())
    {
        output.WriteLine("Recognition is running: ask again when it is over");
        return;
    }

    using (var partsCom = finderCom.GetFeaturesByType(TCamApiFeatureType.caft25DPart))
    {
        foreach (var featureCom in partsCom.Enumerate())
        {
            using var partCom = featureCom.As25DPart();
            if (partCom.IsNull)
                continue;
            output.WriteLine($"{partCom.DrawingNode()}: thickness {partCom.Thickness()}, text units {partCom.TextUnits()}, " +
                             $"{partCom.ViewCount()} view(s)");
            var generalCount = partCom.PmiCount();
            for (var i = 0; i < generalCount; i++)
            {
                using var bindingCom = partCom.GetPmi(i);
                using var pmiCom = bindingCom.GetPmi();
                output.WriteLine($"  {bindingCom.Parameter()}: {pmiCom.Text()}");
            }
        }
    }

    foreach (var featureType in DrawingFeatureTypes)
    {
        using var listCom = finderCom.GetFeaturesByType(featureType);
        foreach (var featureCom in listCom.Enumerate())
        {
            using var featureCom25 = featureCom.As25DFeature();
            if (featureCom25.IsNull)
                continue;
            output.WriteLine($"{featureCom.Caption()} [{featureType}] in {featureCom25.DrawingNode()}: " +
                             $"{featureCom25.Shape()}, {featureCom25.PlaceCount()} member(s)" +
                             (featureCom25.IsIncomplete() ? ", incomplete" : "") +
                             (featureCom25.IsAmbiguous() ? ", ambiguous" : "") +
                             (featureCom25.IsEdited() ? ", edited" : ""));

            var levelCount = featureCom25.LevelCount();
            for (var i = 0; i < levelCount; i++)
            {
                using var levelCom = featureCom25.GetLevel(i);
                using var outerCom = levelCom.GetOuter();
                output.WriteLine($"  level {i}: Z {levelCom.Height():0.###} ({levelCom.Reference()}, offset {levelCom.Offset():0.###})" +
                                 (levelCom.IsKnown() ? "" : ", assumed") +
                                 (outerCom.IsNull ? ", last"
                                     : $", {outerCom.SegmentCount()} segment(s), {levelCom.IslandCount()} island(s)" +
                                       (outerCom.CircleDiameter() > 0 ? $", D {outerCom.CircleDiameter():0.###}" : "")));
            }

            using var calloutCom = featureCom25.GetCallout();
            if (!calloutCom.IsNull)
            {
                using var threadCom = calloutCom.AsPmiThreadDesignation();
                output.WriteLine($"  callout {calloutCom.CalloutKind()}" + (calloutCom.IsThrough() ? ", through" : "") +
                                 (threadCom.IsNull ? "" : $", thread {threadCom.Designation()}"));
            }

            var assumptionCount = featureCom25.AssumptionCount();
            for (var i = 0; i < assumptionCount; i++)
                output.WriteLine($"  assumption: {featureCom25.Assumption(i)}");
        }
    }
}
```

Call it inside `IExtensionUtility.Run` and turn any exception into `rsError` ([error-handling.md](../general/error-handling.md)).

---

## 11. Pitfalls

- **Not over IPC.** An IPC client cannot read these features: there is no CAMIPC mirror.
- **Refused while recognition runs.** `GetFeaturesByType` fails with `rsError` while `IsUpdating()` is `true`; its helper throws. Check `IsUpdating()` first or ask again later.
- **Main thread.** Call `GetFeaturesByType` and read the features on the main thread; from another thread the list is read without synchronization. The edit methods and `RemoveEdit` work on the main thread only: from another thread the call is an error.
- **Read in one pass.** A new export of the drawing or an edit changes the data of a live `ICamApi25DFeature` / `ICamApi25DPart` and `UpdateStamp`. Read a feature in one pass and read it again when `UpdateStamp()` changes; the levels, loops, shapes and annotations you already took do not change.
- **Stock levels follow the drawing's stock.** `Height` of a stock level is resolved by `ICamApi25DPart.Thickness`; for your own stock recompute it with `Reference` and `Offset` along this feature's Z.
- **Segment parameters refer to the curve as given.** Change a copy from `GetCurve()` (for example `Inverse()`) only after you have mapped the segments; each `GetCurve()` call gives a new copy.
- **Texts for the log.** `Assumption`, `Note` and `Title` are English explanations of the analysis: do not show them as UI text and do not parse them.
- **Annotations are copies.** `ICamApi25DPmiBinding.GetPmi()` is the annotation as it was when the drawing was exported, not the live drawing annotation.
- **Title-block fields come twice.** A field of the title block with the material, the surface treatment or the heat treatment is two bindings of the same annotation in `ICamApi25DPart.GetPmi`: `ca25ppTitleBlock` and its meaning. Filter by `Parameter()` instead of counting the bindings.
- **No views in an older file.** `ViewCount()` is 0 when the drawing was not analyzed or the part was read from a file written before the views were kept: export the drawing again.
- **Check the status of an edit.** The edit methods do not throw on a refused edit: they return `TCamApi25DEditStatus`, and only `ca25esApplied` and `ca25esConflict` mean the edit is taken. A refused edit leaves no trace in `GetEdit`.
- **Features are named by `DrawingFeatureId`.** The `featureId` of the edit methods and `ICamApi25DEdit.FeatureId` is the `int` `DrawingFeatureId()` of the feature, not the string `ICamApiFeature.Id`; -1 is the part.
- **Binding a depth moves the level.** `BindPmi` with `ca25ppDepth` or `ca25ppHeight` and a level from 1 on sets that level by the number of the annotation; the annotations bound to that level that no longer agree with it become unbound. Where the drawing gives the level otherwise, the edit is kept with `ca25esConflict`.
- **Edits outlive the analysis.** Analyze drawing again merges the edits with what it finds instead of replacing them; an edit the drawing contradicts stays with `ca25esConflict` and the feature reports `DiffersFromDrawing()`. Take an edit back with `RemoveEdit`.
