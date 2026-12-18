# PMI — CAMAPI Reference

> Read product and manufacturing information (PMI) from an extension: dimensions, geometric tolerance frames, datums, surface roughness, notes, leaders and threads that came with an imported model or with a drawing. You need it to take tolerances, fits, thread designations or roughness requirements into machining instead of asking the user to type them again. Read only: the API gives no way to create or change an annotation.

**Namespaces:** `CAMAPI.Pmi` — what an annotation is (`ICamApiPmi…` and their enums); `CAMAPI.GeomModel` — where an annotation of an imported model lives (`ICamApiPmiGeometryEntity`, `ICamApiPmiDrawnText`, `ICamApiPmiAssociationList`, `ICamApiPmiAssociation`, `TCamApiPmiTextRole`, `TCamApiPmiAssociationRole`)
**Helpers:** in `CAMAPI.DotnetHelper` — `PmiHelper`, `PmiDimensionHelper`, `PmiThreadHelper`, `PmiToleranceFrameHelper`, `PmiDatumHelper`, `PmiRoughnessHelper`, `PmiGeometryEntityHelper`, `PmiDrawnTextHelper`, `PmiAssociationListHelper`, `PmiAssociationHelper`; in `CAMAPI.DotnetHelper.PmiParsed` (a namespace of its own, add the `using`) — `PmiCalloutHelper`, `PmiValueHelper`, `PmiThreadDesignationHelper`
**Over IPC:** the annotations of an imported model with the same helper names, without the parsed values — see [`../ipc/pmi.md`](../ipc/pmi.md)
**Annotations of 2.5D features of a drawing:** [`feature25d.md`](feature25d.md)

---

## Table of Contents

1. [Where annotations come from](#1-where-annotations-come-from)
2. [Getting the annotations of an imported model](#2-getting-the-annotations-of-an-imported-model)
3. [ICamApiPmi — what an annotation is](#3-icamapipmi--what-an-annotation-is)
4. [Interfaces of the kinds](#4-interfaces-of-the-kinds)
5. [Parsed callouts, values and thread designations](#5-parsed-callouts-values-and-thread-designations)
6. [How an annotation of an imported model is drawn](#6-how-an-annotation-of-an-imported-model-is-drawn)
7. [Geometry an annotation refers to](#7-geometry-an-annotation-refers-to)
8. [Units](#8-units)
9. [Enum reference](#9-enum-reference)
10. [Full example](#10-full-example)
11. [Errors](#11-errors)
12. [Pitfalls](#12-pitfalls)

---

## 1. Where annotations come from

An annotation is an object with `ICamApiPmi` (its kind and its text). Where it lives is told by its carrier:

| Carrier | How you get `ICamApiPmi` | What else the carrier gives |
|---|---|---|
| Imported model | A geometry tree node whose entity has `EntityType` `etPmi` → `AsPmiGeometryEntity()` → `Pmi()` ([§2](#2-getting-the-annotations-of-an-imported-model)) | The texts and curves it is drawn with ([§6](#6-how-an-annotation-of-an-imported-model-is-drawn)) and the faces, edges and curves it refers to ([§7](#7-geometry-an-annotation-refers-to)) |
| Feature of a drawing (2.5D) | `ICamApi25DPmiBinding.Pmi` — see [`feature25d.md`](feature25d.md#7-annotations-icamapi25dpmibinding) | A copy taken when the drawing was exported, with its role in the feature; it also gives `ICamApiPmiCallout` and `ICamApiPmiThreadDesignation` |
| Annotation of a drawing | `IScadApiObject.GetPmi` of the drawing API (`SCADAPI.Model`) | Not described on this page |

The interface that `Kind` names is on the same object as `ICamApiPmi` when the source gives it. Cast with the `As…` helpers ([§3](#3-icamapipmi--what-an-annotation-is)); each returns a null wrapper when the object does not have the interface — check `.IsNull`.

What the sources give:

- **Tolerance frames and roughness** (`ICamApiPmiToleranceFrame`, `ICamApiPmiRoughness`) are given by a drawing. Imports do not give these kinds: a frame or a roughness of an imported model comes as `pkUnknown` with its text.
- **Datums.** A drawing datum gives its letter with `ICamApiPmiDatum`; a datum of an imported model gives only `Text`.
- **Notes and leaders.** A leader of an imported model comes as `pkNote`: the import does not tell a leader from a note. `pkLeader` is a leader of a drawing.
- **Threads.** `pkThread` with `ICamApiPmiThread` is the geometry of a thread of a model.
- **Parsed callouts** (`ICamApiPmiCallout`) are given by an annotation of a feature of a drawing; a drawing annotation from `IScadApiObject.GetPmi` and an imported model do not give them.
- **Thread designations** (`ICamApiPmiThreadDesignation`) are given where an annotation names a thread and the source parses it: a callout of a hole of a feature of a drawing does.
- For an imported model the text is often all an annotation has.

---

## 2. Getting the annotations of an imported model

An annotation or a thread of an imported model is a node of the geometry tree; its geometry entity has the type `etPmi`. Walk the tree ([geometry.md §5](geometry.md#5-traversing-the-geometry-tree)) and cast the entity:

```csharp
using CAMAPI.DotnetHelper;
using CAMAPI.GeomModel;
using CAMAPI.Pmi;

using var applicationCom = ComWrapper.Create(context.CamApplication);
using var projectCom = applicationCom.GetActiveProject();
using var modelCom = projectCom.CAMAPIGeomModel();
foreach (var nodeCom in modelCom.EnumerateNodes())   // each node is disposed by the enumerator
{
    using var entityCom = nodeCom.GeometryEntity();
    if (entityCom.IsNull || entityCom.EntityType() != TCAMAPIGeometryEntityType.etPmi)
        continue;

    using var pmiEntityCom = entityCom.AsPmiGeometryEntity();   // ComWrapper<ICamApiPmiGeometryEntity>
    using var pmiCom = pmiEntityCom.Pmi();                      // ComWrapper<ICamApiPmi>
    Console.WriteLine($"{nodeCom.FullName()}: {pmiCom.Kind()} {pmiCom.Text()}");
}
```

| Helper method | Returns | Description |
|---|---|---|
| `AsPmiGeometryEntity()` on `ComWrapper<ICAMAPIGeometryEntity>` | `ComWrapper<ICamApiPmiGeometryEntity>` | The entity as an annotation or a thread of an imported model; null wrapper when the entity is of another type |
| `Pmi()` on `ComWrapper<ICamApiPmiGeometryEntity>` | `ComWrapper<ICamApiPmi>` | The annotation itself: what it is |

> **Direct access (IDL):** `ICAMAPIGeometryTreeNode.GeometryEntity` → `ICAMAPIGeometryEntity`; `EntityType = etPmi`; QI to `ICamApiPmiGeometryEntity`; `ICamApiPmiGeometryEntity.Pmi` → `ICamApiPmi`.

---

## 3. ICamApiPmi — what an annotation is

The same for every source.

| Helper method | Returns | Description |
|---|---|---|
| `Kind()` | `TCamApiPmiKind` | Kind of the annotation ([§9](#tcamapipmikind)) |
| `Text()` | `string` | Text of the annotation as it reads, for example `4x Ø10H7`; empty when the source gives no text. A thread gives its designation |

Casting helpers on `ComWrapper<ICamApiPmi>`; each returns a null wrapper when the object does not have the interface:

| Helper method | Returns | Helper namespace |
|---|---|---|
| `AsPmiDimension()` | `ComWrapper<ICamApiPmiDimension>` | `CAMAPI.DotnetHelper` |
| `AsPmiThread()` | `ComWrapper<ICamApiPmiThread>` | `CAMAPI.DotnetHelper` |
| `AsPmiToleranceFrame()` | `ComWrapper<ICamApiPmiToleranceFrame>` | `CAMAPI.DotnetHelper` |
| `AsPmiDatum()` | `ComWrapper<ICamApiPmiDatum>` | `CAMAPI.DotnetHelper` |
| `AsPmiRoughness()` | `ComWrapper<ICamApiPmiRoughness>` | `CAMAPI.DotnetHelper` |
| `AsPmiCallout()` | `ComWrapper<ICamApiPmiCallout>` | `CAMAPI.DotnetHelper.PmiParsed` |
| `AsPmiThreadDesignation()` | `ComWrapper<ICamApiPmiThreadDesignation>` | `CAMAPI.DotnetHelper.PmiParsed` |

`AsInstanceOf<T>()` of `ComWrapper` does the same for any interface; it returns `null` instead of a null wrapper.

### How `Text` reads

- Unicode, with the CAD markup of symbols, frames and fractions decoded. A symbol that Unicode lacks reads as the letters of the standard (`SF`, `CF`, `ST`) or as its tag in angle brackets, as does a tag that is not known.
- A frame reads as its cells separated by `|`; the lines of a composite frame go on lines of their own, each after the first starting with `|`. A fraction reads `a/b`. Lines are separated by CR LF.
- **Imported model.** Its texts come in parts ([§6](#6-how-an-annotation-of-an-imported-model-is-drawn)). The parts of one line are joined without a break in the reading order of their roles: appended before, diameter or radius sign, main text, tolerance, appended after; for a chamfer: before, size, the `x` sign, angle, after. Appended above, a dual dimension with its tolerance and appended below go as lines of their own. Several parts of one role go as lines of their own too, the roles before it on its line preceding the first part and the roles after it following the last.
- **Drawing.** A tolerance frame: the characteristic symbol, the tolerance with the diameter sign before it and the material condition symbol after it, the datums up to the last given one, a datum left empty as an empty cell. A datum: its letter. A roughness: the requirements, the production method, the lay symbol and the machining allowance that are given, each on a line of its own. A text: as written. A leader: the text above its shelf and the text below it that are given, each on a line of its own. A dimension of a feature of a drawing: as written, its value with the tolerance and the words around it.
- The symbols of a drawing read as for an imported model. A characteristic, a material condition or a lay that is not known reads as its number in angle brackets, for example `<14>`; this is not a tag of an imported model.

---

## 4. Interfaces of the kinds

Each is on the same object as `ICamApiPmi`.

### ICamApiPmiDimension (`pkDimension`)

| Helper method | Returns | Description |
|---|---|---|
| `DimensionKind()` | `TCamApiPmiDimensionKind` | What the dimension measures |
| `GetValue()` (`PmiParsed`) | `ComWrapper<ICamApiPmiValue>` | Value of the dimension with its tolerance, as written: the number the dimension shows, wherever the parsed callout puts it — Ø, R, chamfer, bolt circle. Null wrapper when the source does not give it; then it is only in `Text` |

### ICamApiPmiThread (`pkThread`)

The geometry of a thread of a model. The taper of a tapered thread is only in `Designation`.

| Helper method | Returns | Description |
|---|---|---|
| `LCS()` | `TST3DMatrix` | Coordinate system of the thread in model coordinates: the axis is `vZ`, the heights are along it from `vT` |
| `Designation()` | `string` | Designation as the CAD system gives it, for example `M10x1.5` |
| `Pitch()` | `double` | Distance between neighbouring turns; the lead is `Pitch * StartCount` |
| `StartCount()` | `int` | Number of starts, at least 1; a source that does not give it gives 1 |
| `MajorDiameter()` | `double` | Major diameter at the `TopHeight` end |
| `MinorDiameter()` | `double` | Minor diameter at the `TopHeight` end |
| `IsLeftHand()` | `bool` | Left-hand thread |
| `IsExternal()` | `bool` | External (on a shaft), not internal (in a hole) |
| `TopHeight()` | `double` | End of the thread where the diameters are given, along `LCS.vZ` |
| `BottomHeight()` | `double` | The other end along `LCS.vZ` |

Which end the thread starts from is told by the roles of its faces: `parThreadStart` and `parThreadEnd` of the associations ([§7](#7-geometry-an-annotation-refers-to)).

### ICamApiPmiToleranceFrame (`pkToleranceFrame`)

One line of a geometric tolerance frame; the next lines of a composite frame are only in `Text`. The strings and `ToleranceValue` are as written on the drawing, in the units they were written in.

| Helper method | Returns | Description |
|---|---|---|
| `Characteristic()` | `TCamApiPmiToleranceCharacteristic` | Geometric characteristic |
| `Tolerance()` | `string` | Tolerance as written, without the diameter sign and the material condition; may carry a restriction such as `0.05/100` and, as written, the modifiers that have no property of their own: projected zone, free state, tangent plane, common zone and others |
| `IsDiameterZone()` | `bool` | The tolerance zone is a cylinder (the value is preceded by the diameter sign) |
| `MaterialCondition()` | `TCamApiPmiMaterialCondition` | Material condition modifier |
| `PrimaryDatum()` | `string` | Primary datum reference as written, for example `A` or `A-B`; empty when none |
| `SecondaryDatum()` | `string` | Secondary datum reference; empty when none |
| `TertiaryDatum()` | `string` | Tertiary datum reference; empty when none |
| `ToleranceValue()` | `double` | The first number of `Tolerance`, in the units it was written in; 0 when `Tolerance` has no number |
| `ToleranceValueInProjectUnits()` | `double` | `ToleranceValue` in project units ([§8](#8-units)); 0 when `Tolerance` has no number |

### ICamApiPmiDatum (`pkDatum`)

| Helper method | Returns | Description |
|---|---|---|
| `Letter()` | `string` | Datum letter |

A datum target is `pkDatum` as well; this library has no interface for its number, shape and size.

### ICamApiPmiRoughness (`pkRoughness`)

The requirements and the allowance are as written on the drawing, in the units they were written in; so are `Parameter` and `ParameterValue`.

| Helper method | Returns | Description |
|---|---|---|
| `MaterialRemoval()` | `TCamApiPmiMaterialRemoval` | Whether the symbol asks to remove material |
| `Lay()` | `TCamApiPmiSurfaceLay` | Direction of the surface lay |
| `IsAllAround()` | `bool` | The requirement applies all around the outline |
| `PrimaryRequirement()` | `string` | First requirement as written, for example `Ra 1.6`; empty when none |
| `SecondaryRequirement()` | `string` | Second requirement; empty when none |
| `ProductionMethod()` | `string` | Production method; empty when none |
| `MachiningAllowance()` | `string` | Machining allowance as written; empty when none |
| `Parameter()` | `string` | Parameter of the first requirement: `Ra`, `Rz`, `Rmax`, `Rq`, `Rp`, `Rt`, `Sm`, `tp` or `S`; empty when the requirement does not start with one followed by a number |
| `ParameterValue()` | `double` | Number of the first requirement after its `Parameter`, as written (micrometres by ISO 1302); 0 when `Parameter` is empty |
| `IsRest()` | `bool` | The symbol has the `(√)` mark after it: the requirement applies to all the other surfaces of the part |

```csharp
using var roughnessCom = pmiCom.AsPmiRoughness();
if (!roughnessCom.IsNull && roughnessCom.Parameter() == "Ra")
    Console.WriteLine($"Ra {roughnessCom.ParameterValue()} um, lay {roughnessCom.Lay()}");
```

---

## 5. Parsed callouts, values and thread designations

Helpers of this section are in `CAMAPI.DotnetHelper.PmiParsed`. These interfaces are CAMAPI only.

### ICamApiPmiCallout

What the words of a dimension, a leader or a note say about a feature, parsed: `4X Ø6.8 THRU M8x1.25-6H`. It is on the same object as `ICamApiPmi` when the source gives it: an annotation of a feature of a drawing does; a drawing annotation from `IScadApiObject.GetPmi` and an imported model do not. The summary of all callouts of a feature of a drawing, `ICamApi25DFeature.Callout`, is a callout on an object of its own, without `ICamApiPmi`. The thread the words name is `ICamApiPmiThreadDesignation` on the same object.

| Helper method | Returns | Description |
|---|---|---|
| `AsPmiCallout()` on `ComWrapper<ICamApiPmi>` | `ComWrapper<ICamApiPmiCallout>` | The parsed callout; null wrapper when the source gives none |
| `CalloutKind()` | `TCamApiPmiCalloutKind` | Feature the callout names |
| `Quantity()` | `int` | Quantity: `4X`, `4-`, `6 holes`; 0 when not written |
| `IsTypical()` | `bool` | `TYP`: the same for all such features |
| `IsEquallySpaced()` | `bool` | `EQ SP`: equally spaced |
| `IsThrough()` | `bool` | Through |
| `IsBlind()` | `bool` | Blind |
| `HasCounterbore()` | `bool` | Counterbore |
| `IsSpotFace()` | `bool` | Spot face (`SF`): a shallow counterbore |
| `HasCountersink()` | `bool` | Countersink |
| `CenterHoleForm()` | `string` | Form of a centre hole (GOST 14034: `A`, `B`, `R`, `T`); empty when the callout names no centre hole |
| `IsGeneralNote()` | `bool` | General note: "unspecified radii R5", "break sharp edges", UNLESS OTHERWISE SPECIFIED |
| `IsRequirement()` | `bool` | Item of the technical requirements (`4. ...`) or a text of more words than signs |
| `GetValue(which)` | `ComWrapper<ICamApiPmiValue>` | Value `which` (`TCamApiPmiCalloutValue`) as written; null wrapper when it is not written or the source does not know `which` |
| `GetScrewThread()` | `ComWrapper<ICamApiPmiThreadDesignation>` | Screw the hole is for ("countersunk for M3 screw"); null wrapper when none |
| `UnparsedWordCount()` | `int` | Number of words that are not parsed |
| `UnparsedWord(index)` | `string` | Word `index` that is not parsed |
| `AsPmiThreadDesignation()` on `ComWrapper<ICamApiPmiCallout>` | `ComWrapper<ICamApiPmiThreadDesignation>` | The thread the callout names; null wrapper when none |

> **Direct access (IDL):** `ICamApiPmiCallout.GetValue(Which)` returns `ICamApiPmiValue*` without a status; `ScrewThread` and `UnparsedWord[Index]` are properties.

### ICamApiPmiValue

A value as written on a drawing: the nominal and its tolerance. It comes from `ICamApiPmiCallout.GetValue`, `ICamApiPmiThreadDesignation.Length` and `ICamApiPmiDimension.Value` (helpers `GetValue(which)`, `GetLength()` and `GetValue()`). `Nominal` and the deviations are as written — in `Units` when a unit is written, otherwise in the units of the drawing text, an angle in degrees; the same numbers in project units are the `…InProjectUnits` members.

| Helper method | Returns | Description |
|---|---|---|
| `Nominal()` | `double` | Nominal as written |
| `DecimalPlaces()` | `int` | Decimal places of the nominal as written; -1 when it is written as a fraction (`1/16`) |
| `HasTolerance()` | `bool` | The deviations are written |
| `UpperDeviation()` | `double` | Upper deviation with its sign; 0 unless `HasTolerance` |
| `LowerDeviation()` | `double` | Lower deviation with its sign; 0 unless `HasTolerance` |
| `Fit()` | `string` | Tolerance class or fit as written, for example `H7`, `g6` or `H7/g6`; empty when none |
| `IsReference()` | `bool` | A reference value: `(82.9)`, `75*` |
| `Limit()` | `TCamApiPmiValueLimit` | Limit the value is written as |
| `Units()` | `TCamApiPmiWrittenUnits` | Unit written next to the value |
| `NominalInProjectUnits()` | `double` | Nominal in project units ([§8](#8-units)) |
| `UpperDeviationInProjectUnits()` | `double` | Upper deviation in project units; 0 unless `HasTolerance` |
| `LowerDeviationInProjectUnits()` | `double` | Lower deviation in project units; 0 unless `HasTolerance` |

### ICamApiPmiThreadDesignation

The designation of a thread as written, parsed. It is on the same object as `ICamApiPmi` when the annotation names a thread and the source parses it: a callout of a hole of a feature of a drawing does — its `Kind` is then `pkDimension`, `pkLeader` or `pkNote`, not `pkThread`. It is also on the same object as `ICamApiPmiCallout` (the thread of the callout, the summary of a feature too), and it is `ICamApiPmiCallout.ScrewThread`. The geometry of a thread of a model is `ICamApiPmiThread`, not this interface.

| Helper method | Returns | Description |
|---|---|---|
| `AsPmiThreadDesignation()` on `ComWrapper<ICamApiPmi>` | `ComWrapper<ICamApiPmiThreadDesignation>` | The parsed designation; null wrapper when none or the source does not parse it |
| `Standard()` | `TCamApiPmiThreadStandard` | Standard of the designation |
| `Designation()` | `string` | Designation as written, for example `M8x1.25-6H`; empty when a thread is named without one ("tapped") |
| `Series()` | `string` | Series: `M`, `UNC`, `UNF`, `NPT`, `G`, `Rc`, `Tr`…; empty when not known |
| `MajorDiameter()` | `double` | Major diameter by the designation, in project units; 0 when not known |
| `Pitch()` | `double` | Pitch by the designation, in project units; 0 when not known |
| `IsPitchWritten()` | `bool` | The pitch is written (a fine metric thread, `M8x1`); otherwise it is the coarse one of the standard |
| `ThreadsPerInch()` | `double` | Threads per inch of an inch thread; 0 when not known |
| `ToleranceClass()` | `string` | Tolerance class as written: `6H`, `6g`, `2B`; empty when not written |
| `IsLeftHand()` | `bool` | Left-hand thread |
| `GetLength()` | `ComWrapper<ICamApiPmiValue>` | Length of the thread as written; null wrapper when not written |
| `IsThrough()` | `bool` | The thread goes through |

```csharp
using CAMAPI.DotnetHelper.PmiParsed;
using CAMAPI.Pmi;

using var calloutCom = pmiCom.AsPmiCallout();
if (!calloutCom.IsNull && calloutCom.CalloutKind() == TCamApiPmiCalloutKind.pckHole)
{
    using var diameterCom = calloutCom.GetValue(TCamApiPmiCalloutValue.pcvDiameter);
    using var depthCom = calloutCom.GetValue(TCamApiPmiCalloutValue.pcvDepth);
    using var threadCom = calloutCom.AsPmiThreadDesignation();
    Console.WriteLine($"{Math.Max(calloutCom.Quantity(), 1)} hole(s)" +
        (diameterCom.IsNull ? "" : $", D {diameterCom.NominalInProjectUnits()} {diameterCom.Fit()}") +
        (calloutCom.IsThrough() ? ", through" : depthCom.IsNull ? "" : $", depth {depthCom.NominalInProjectUnits()}") +
        (threadCom.IsNull ? "" : $", thread {threadCom.Designation()} P {threadCom.Pitch()}"));
}
```

---

## 6. How an annotation of an imported model is drawn

`ICamApiPmiGeometryEntity` is the geometry entity of an annotation or a thread of an imported model (`etPmi`): where the annotation lives — how it is drawn and which geometry it refers to. What it is — `Pmi()`.

| Helper method | Returns | Description |
|---|---|---|
| `Pmi()` | `ComWrapper<ICamApiPmi>` | The annotation itself |
| `PlaneMatrix()` | `TST3DMatrix` | Plane of the drawn texts and curves in model coordinates. For a thread it is `ICamApiPmiThread.LCS`; all zeros when the source gives no plane |
| `CurveCount()` | `int` | Number of curves (lines, arcs, splines) the annotation is drawn with; arrows and filled areas are not given. A thread is drawn by the application from its values and has no curves |
| `GetCurve(index)` | `ComWrapper<ICamApiCurve>` | Curve `index` (`0..CurveCount-1`) in model coordinates — see [geometry.md §9](geometry.md#9-icamapicurve-and-icamapicurve5d) |
| `TextCount()` | `int` | Number of texts the annotation is drawn with |
| `GetText(index)` | `ComWrapper<ICamApiPmiDrawnText>` | Text `index` (`0..TextCount-1`) |
| `GetAssociations()` | `ComWrapper<ICamApiPmiAssociationList>` | Geometry the annotation refers to ([§7](#7-geometry-an-annotation-refers-to)) |

### ICamApiPmiDrawnText

One text an annotation is drawn with.

| Helper method | Returns | Description |
|---|---|---|
| `Role()` | `TCamApiPmiTextRole` | Role of the text in the annotation |
| `Lines()` | `string` | Lines of the text separated by CR LF, the CAD markup decoded as in `ICamApiPmi.Text` |
| `Position()` | `TST3DPoint` | Start of the first line in model coordinates: the line goes from it along `Angle`, the next lines go below |
| `Angle()` | `double` | Angle of the text base line from `vX` of `PlaneMatrix` about its `vZ`, in degrees; means nothing when `PlaneMatrix` is all zeros |
| `Height()` | `double` | Height of the characters |

```csharp
var textCount = pmiEntityCom.TextCount();
for (var i = 0; i < textCount; i++)
{
    using var textCom = pmiEntityCom.GetText(i);
    Console.WriteLine($"{textCom.Role()}: {textCom.Lines()}");
}
```

> **Direct access (IDL):** `GetCurve(Index, out TResultStatus)`, `GetText(Index, out TResultStatus)`, `GetAssociations(out TResultStatus)`; `PlaneMatrix`, `CurveCount`, `TextCount` are properties.

---

## 7. Geometry an annotation refers to

`GetAssociations()` gives the geometry nodes an annotation refers to: faces, edges, curves of its imported model, for an annotation and a thread alike.

- The nodes are taken from the model as it is at the call: a node deleted from the model is not given; a reference matching several nodes is ambiguous and gives none.
- Each call gives a list of its own that stays as it was taken. After a change of the geometry tree take the list again.
- A node deleted from the model after the list was taken keeps its name and gives no geometry entity.

| Helper method | Returns | Description |
|---|---|---|
| `AssociationCount()` on `ComWrapper<ICamApiPmiAssociationList>` | `int` | Number of the nodes |
| `GetAssociation(index)` | `ComWrapper<ICamApiPmiAssociation>` | Node `index` (`0..Count-1`) with its role |
| `Node()` on `ComWrapper<ICamApiPmiAssociation>` | `ComWrapper<ICAMAPIGeometryTreeNode>` | The geometry node: a face, an edge, a curve of the model |
| `Role()` | `TCamApiPmiAssociationRole` | What the node is for the annotation |

```csharp
using var associationsCom = pmiEntityCom.GetAssociations();
var count = associationsCom.AssociationCount();
for (var i = 0; i < count; i++)
{
    using var associationCom = associationsCom.GetAssociation(i);
    using var targetCom = associationCom.Node();
    Console.WriteLine($"{associationCom.Role()}: {targetCom.FullName()}");
}
```

> **Direct access (IDL):** `ICamApiPmiAssociationList.Count`, `GetAssociation(Index, out TResultStatus)`; `ICamApiPmiAssociation.Node`, `Role`.

---

## 8. Units

Lengths given as numbers are in project units (the units of the model coordinates) and angles in degrees, whatever units the source file has. A value given as a string reads as written. Numbers given as written are the exception and say so:

| Member | Units |
|---|---|
| `ICamApiPmiValue.Nominal`, `UpperDeviation`, `LowerDeviation` | As written: in `Units` when a unit is written, otherwise in the units of the drawing text; an angle in degrees |
| `ICamApiPmiValue.NominalInProjectUnits`, `UpperDeviationInProjectUnits`, `LowerDeviationInProjectUnits` | Project units: a number written with a unit — converted by it; without one — by the units of the drawing text (a drawing imported from a file in other units than the project is converted; a drawing made in SCAD is in project units already). A number the drawing computed by its geometry is in project units already. An angle stays in degrees, as written |
| `ICamApiPmiToleranceFrame.ToleranceValue` | As written, not converted |
| `ICamApiPmiToleranceFrame.ToleranceValueInProjectUnits` | Project units, by the units of the drawing text, as `NominalInProjectUnits` of a number written without a unit |
| `ICamApiPmiRoughness.ParameterValue` | As written (micrometres by ISO 1302) |
| `ICamApiPmiThreadDesignation.MajorDiameter`, `Pitch` | Project units |
| `ICamApiPmiThread` lengths, `ICamApiPmiDrawnText.Position`, `Height`, curves | Project units, model coordinates |

The units of the drawing text of a drawing feature are `ICamApi25DPart.TextUnits` ([feature25d.md §8](feature25d.md#8-icamapi25dpart)).

---

## 9. Enum reference

The numeric values are fixed; new values are only appended at the end. Treat a value you do not know as the fallback named for each enum.

### TCamApiPmiKind

Fallback: `pkUnknown`.

| Value | Name | Meaning |
|---|---|---|
| 0 | `pkUnknown` | The source does not tell what the annotation is: only `Text` |
| 1 | `pkDimension` | Dimension: `ICamApiPmiDimension` |
| 2 | `pkToleranceFrame` | Geometric tolerance frame: `ICamApiPmiToleranceFrame`, given by a drawing frame |
| 3 | `pkDatum` | Datum: a datum feature or a datum target. A drawing datum gives its letter with `ICamApiPmiDatum`, a datum of an imported model only `Text` |
| 4 | `pkRoughness` | Surface roughness: `ICamApiPmiRoughness`, given by a drawing roughness |
| 5 | `pkNote` | Note with text: all of it is `Text` |
| 6 | `pkThread` | Thread: `ICamApiPmiThread` |
| 7 | `pkLeader` | Leader of a drawing with text: its text above and below the shelf is `Text` |

### TCamApiPmiDimensionKind

Fallback: `pdkUnknown`.

| Value | Name | Meaning |
|---|---|---|
| 0 | `pdkUnknown` | The source does not tell what the dimension measures |
| 1 | `pdkLinear` | Distance: the size of a feature or its location, which of them a source tells apart from the kind |
| 2 | `pdkRadius` | Radius |
| 3 | `pdkDiameter` | Diameter |
| 4 | `pdkAngular` | Angle |
| 5 | `pdkArcLength` | Arc length |
| 6 | `pdkChamfer` | Chamfer |
| 7 | `pdkHole` | Hole |
| 8 | `pdkOrdinate` | Ordinate dimension or its origin |

### TCamApiPmiToleranceCharacteristic

Geometric characteristic, ISO 1101. Fallback: `ptcUnknown`.

| Value | Name | Meaning |
|---|---|---|
| 0 | `ptcUnknown` | The source does not tell the characteristic |
| 1 | `ptcStraightness` | Straightness |
| 2 | `ptcFlatness` | Flatness |
| 3 | `ptcRoundness` | Roundness (circularity) |
| 4 | `ptcCylindricity` | Cylindricity |
| 5 | `ptcLineProfile` | Profile of a line |
| 6 | `ptcSurfaceProfile` | Profile of a surface |
| 7 | `ptcParallelism` | Parallelism |
| 8 | `ptcPerpendicularity` | Perpendicularity |
| 9 | `ptcAngularity` | Angularity |
| 10 | `ptcPosition` | Position |
| 11 | `ptcConcentricity` | Concentricity (coaxiality) |
| 12 | `ptcSymmetry` | Symmetry |
| 13 | `ptcCircularRunout` | Circular run-out |
| 14 | `ptcTotalRunout` | Total run-out |

### TCamApiPmiMaterialCondition

Fallback: `pmcNone`.

| Value | Name | Meaning |
|---|---|---|
| 0 | `pmcNone` | No modifier |
| 1 | `pmcMaximum` | Maximum material condition (M) |
| 2 | `pmcLeast` | Least material condition (L) |

### TCamApiPmiMaterialRemoval

Whether a roughness symbol asks to remove material, ISO 1302. Fallback: `pmrAny`.

| Value | Name | Meaning |
|---|---|---|
| 0 | `pmrAny` | Basic symbol: any process |
| 1 | `pmrRequired` | Material removal required |
| 2 | `pmrProhibited` | Material removal not permitted |

### TCamApiPmiSurfaceLay

Direction of the surface lay, ISO 1302. Fallback: `pslNone`.

| Value | Name | Meaning |
|---|---|---|
| 0 | `pslNone` | Not given |
| 1 | `pslParallel` | Parallel to the projection plane (=) |
| 2 | `pslPerpendicular` | Perpendicular to the projection plane |
| 3 | `pslCrossed` | Crossed in two oblique directions (X) |
| 4 | `pslMultidirectional` | Multidirectional (M) |
| 5 | `pslCircular` | Approximately circular relative to the centre (C) |
| 6 | `pslRadial` | Approximately radial relative to the centre (R) |
| 7 | `pslParticulate` | Particulate, non-directional (P) |

### TCamApiPmiWrittenUnits

Unit written next to a value on a drawing. Fallback: `pwuNone`.

| Value | Name | Meaning |
|---|---|---|
| 0 | `pwuNone` | No unit is written: the value is in the units of the drawing text |
| 1 | `pwuMillimeter` | Millimetres (mm) |
| 2 | `pwuInch` | Inches (`"`, in) |

### TCamApiPmiValueLimit

Fallback: `pvlNone`.

| Value | Name | Meaning |
|---|---|---|
| 0 | `pvlNone` | A plain value |
| 1 | `pvlMaximum` | Upper limit (MAX) |
| 2 | `pvlMinimum` | Lower limit (MIN) |

### TCamApiPmiCalloutKind

Feature a callout names. Fallback: `pckNone`.

| Value | Name | Meaning |
|---|---|---|
| 0 | `pckNone` | The words name no feature: only the values and the flags they give |
| 1 | `pckHole` | Hole |
| 2 | `pckSlot` | Slot |
| 3 | `pckPocket` | Pocket |
| 4 | `pckChamfer` | Chamfer |
| 5 | `pckRadius` | Radius |
| 6 | `pckCenterHole` | Centre hole |

### TCamApiPmiCalloutValue

Which value `ICamApiPmiCallout.GetValue` gives. A source that does not know a value gives a null result for it.

| Value | Name | Meaning |
|---|---|---|
| 0 | `pcvValue` | The number that became no other value; the value of a dimension |
| 1 | `pcvDiameter` | Diameter of a hole; the tap drill of a tapped hole |
| 2 | `pcvDepth` | Depth of a hole, a slot or a pocket |
| 3 | `pcvPitchCircleDiameter` | Pitch circle diameter (PCD, B.C.) |
| 4 | `pcvWidth` | Width of a slot or a pocket |
| 5 | `pcvLength` | Length of a slot or a pocket |
| 6 | `pcvCornerRadius` | Corner radius of a slot or a pocket |
| 7 | `pcvRadius` | Radius (R) |
| 8 | `pcvChamfer` | Leg of a chamfer |
| 9 | `pcvChamferAngle` | Angle of a chamfer |
| 10 | `pcvAngle` | An angle that became no other value |
| 11 | `pcvCounterboreDiameter` | Diameter of a counterbore |
| 12 | `pcvCounterboreDepth` | Depth of a counterbore |
| 13 | `pcvCountersinkDiameter` | Diameter of a countersink |
| 14 | `pcvCountersinkAngle` | Angle of a countersink |
| 15 | `pcvCountersinkDepth` | Depth of a countersink |

### TCamApiPmiThreadStandard

Fallback: `ptsUnknown`.

| Value | Name | Meaning |
|---|---|---|
| 0 | `ptsUnknown` | Not known: the designation is not recognized, or a thread is named without one ("tapped") |
| 1 | `ptsMetric` | ISO metric: `M8x1.25-6H` |
| 2 | `ptsUnified` | Unified inch: `1/4-20 UNC-2B` |
| 3 | `ptsPipe` | Parallel pipe thread: `G 1/2`, `NPS` |
| 4 | `ptsPipeTaper` | Taper pipe thread: `Rc 1/2`, `NPT` |
| 5 | `ptsTrapezoidal` | Trapezoidal: `Tr20x4` |

### TCamApiPmiTextRole (`CAMAPI.GeomModel`)

Role of a drawn text of an annotation of an imported model. Fallback: `ptrText`.

| Value | Name | Meaning |
|---|---|---|
| 0 | `ptrText` | Main text: the note, the value of a dimension |
| 1 | `ptrDualDimension` | Value of a dual dimension (in other units) |
| 2 | `ptrTolerance` | Tolerance |
| 3 | `ptrDualTolerance` | Tolerance of a dual dimension |
| 4 | `ptrDiameterRadius` | Diameter or radius sign |
| 5 | `ptrAppendedAbove` | Text appended above |
| 6 | `ptrAppendedBelow` | Text appended below |
| 7 | `ptrAppendedBefore` | Text appended before |
| 8 | `ptrAppendedAfter` | Text appended after |
| 9 | `ptrChamferBefore` | Text before a chamfer dimension |
| 10 | `ptrChamferAfter` | Text after a chamfer dimension |
| 11 | `ptrChamferSize` | Size of a chamfer |
| 12 | `ptrChamferXSymbol` | The `x` sign of a chamfer |
| 13 | `ptrChamferAngle` | Angle of a chamfer |

### TCamApiPmiAssociationRole (`CAMAPI.GeomModel`)

What a geometry node is for an annotation. Fallback: `parAnnotated`.

| Value | Name | Meaning |
|---|---|---|
| 0 | `parAnnotated` | Geometry the annotation refers to. A thread imported from KOMPAS-3D before the import told its faces apart gives all its faces this role until the model is imported again |
| 1 | `parThreadSurface` | Threaded face of a thread |
| 2 | `parThreadStart` | Face where a thread starts |
| 3 | `parThreadEnd` | Face where a thread ends |

---

## 10. Full example

A utility extension lists the annotations of the imported models of the active project with what their kind gives and the geometry they refer to.

```csharp
using CAMAPI.Application;
using CAMAPI.DotnetHelper;
using CAMAPI.DotnetHelper.PmiParsed;
using CAMAPI.GeomModel;
using CAMAPI.Pmi;

public static void ListModelPmi(ComWrapper<ICamApiApplication> applicationCom, TextWriter output)
{
    using var projectCom = applicationCom.GetActiveProject();
    using var modelCom = projectCom.CAMAPIGeomModel();
    foreach (var nodeCom in modelCom.EnumerateNodes())
    {
        using var entityCom = nodeCom.GeometryEntity();
        if (entityCom.IsNull || entityCom.EntityType() != TCAMAPIGeometryEntityType.etPmi)
            continue;

        using var pmiEntityCom = entityCom.AsPmiGeometryEntity();
        using var pmiCom = pmiEntityCom.Pmi();
        var kind = pmiCom.Kind();
        output.WriteLine($"{nodeCom.FullName()}: {kind} \"{pmiCom.Text()}\"");

        if (kind == TCamApiPmiKind.pkDimension)
        {
            using var dimensionCom = pmiCom.AsPmiDimension();
            if (!dimensionCom.IsNull)
            {
                using var valueCom = dimensionCom.GetValue();
                output.WriteLine($"  {dimensionCom.DimensionKind()}" + (valueCom.IsNull ? ""
                    : $" {valueCom.NominalInProjectUnits()} ({valueCom.LowerDeviationInProjectUnits()}" +
                      $"; {valueCom.UpperDeviationInProjectUnits()}) {valueCom.Fit()}"));
            }
        }
        else if (kind == TCamApiPmiKind.pkThread)
        {
            using var threadCom = pmiCom.AsPmiThread();
            if (!threadCom.IsNull)
                output.WriteLine($"  {threadCom.Designation()}: D {threadCom.MajorDiameter()}, P {threadCom.Pitch()}" +
                                 $" x {threadCom.StartCount()}, {(threadCom.IsExternal() ? "external" : "internal")}," +
                                 $" heights {threadCom.TopHeight()} / {threadCom.BottomHeight()}");
        }

        using var associationsCom = pmiEntityCom.GetAssociations();
        var count = associationsCom.AssociationCount();
        for (var i = 0; i < count; i++)
        {
            using var associationCom = associationsCom.GetAssociation(i);
            using var targetCom = associationCom.Node();
            output.WriteLine($"  {associationCom.Role()}: {targetCom.FullName()}");
        }
    }
}
```

Call it inside `IExtensionUtility.Run` and turn any exception into `rsError` ([error-handling.md](../general/error-handling.md)).

---

## 11. Errors

- The properties and `ICamApiPmiCallout.GetValue` carry no status.
- `GetCurve`, `GetText`, `GetAssociations` and `GetAssociation` return `TResultStatus`; their helpers throw `Exception` with the ENCY message when ENCY returns `rsError`. Keep indexes in `0..Count-1`.
- A helper called on a null wrapper throws (`Wrapping COM object is null`): check `.IsNull` after every `As…` cast and after `GetValue`, `GetLength` and `GetScrewThread` before reading the result.
- Never let an exception cross back into ENCY ([error-handling.md](../general/error-handling.md)).

---

## 12. Pitfalls

- **The kind does not promise the interface.** Cast and check `.IsNull`: a source may give a kind without the values of its interface, and an imported model gives tolerance frames and roughness as `pkUnknown` with their text.
- **Text is often all there is.** For an imported model, read `Text` when no interface gives the values.
- **Strings may be `null`.** `Text`, `ICamApiPmiThread.Designation`, the strings of `ICamApiPmiToleranceFrame` and `ICamApiPmiDatum`, `PrimaryRequirement`, `SecondaryRequirement`, `ProductionMethod`, `MachiningAllowance` and `ICamApiPmiDrawnText.Lines` pass the string through as COM gives it: treat `null` as empty. The other string helpers return `""`.
- **As written vs project units.** `Nominal`, the deviations, `ToleranceValue` and `ParameterValue` are as written; use the `…InProjectUnits` members for geometry ([§8](#8-units)).
- **Unknown enum values.** New values are appended; map an unknown one to the fallback of its enum ([§9](#9-enum-reference)).
- **The association list is a snapshot.** Take it again after the geometry tree changed; a node deleted afterwards keeps its name and has no geometry entity.
- **A thread has no curves.** Its `PlaneMatrix` is its `LCS`. When `PlaneMatrix` is all zeros, `ICamApiPmiDrawnText.Angle` means nothing.
- **Parsed values are CAMAPI only.** `ICamApiPmiValue`, `ICamApiPmiCallout`, `ICamApiPmiThreadDesignation` and `ICamApiPmiDimension.Value` have no IPC mirror ([`../ipc/pmi.md`](../ipc/pmi.md)).
