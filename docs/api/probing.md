# Probing Operations — ENCY CAM API

The job assignment of a probing operation (measuring cycles) is a tree of probing items — movements, groups, cycles and NC actions — edited through its own model former interface. This document covers all interfaces for programmatic manipulation of that tree: adding cycles, reading/writing their geometry and properties, attaching post-processor actions, and loading cycles from template libraries. All interfaces live in `CAMAPI.ModelFormerTypes`; the .NET helpers are in `CAMAPI.DotnetHelper`.

> **Entry point:** obtain `ICamApiModelFormerWithProbingItems` by calling `AsInstanceOf<ICamApiModelFormerWithProbingItems>()` on the `ModelFormerJobAssignment` of a probing operation.

> **IPC:** external processes use the mirror `ICamIpcModelFormerWithProbingItems` — see [ipc/nc-simulation.md](../ipc/nc-simulation.md).

> **Raw access:** no probing member has a `ResultStatus` parameter. Where the IDL has a property `X`, the helpers `GetX()` / `SetX(v)` read and write it (`GetActionsCount()` → `ActionsCount`, `SetCaption(v)` → `Caption`, `GetXMLTypeName()` → `XMLTypeName`, `GetTemplateLibraryCount()` → `TemplateLibraryCount`). Every other helper calls the IDL method of the same name (`GetSelectedItem()`, `GetAction(i)`, `GetTemplateLibrary(i)`, `GetTemplate(i)`, `GetProp(i)`, `GetCycleVariantIsAngular(...)`, `Add…()`, `Set…GeometryItem(fullName)`), except the enumerators `EnumerateProbingItems()` and `EnumerateCustomProbingActions()`, which exist only in the helpers.

---

## Getting ICamApiModelFormerWithProbingItems

```csharp
using var appCom  = ComWrapper.Create(context.CamApplication);
using var projCom = appCom.GetActiveProject();
if (projCom.IsNull)
    throw new Exception("No active project.");
using var techCom = projCom.Technologist();
using var opCom   = techCom.CurrentOperation();
if (opCom.IsNull)
    throw new Exception("No operation selected.");
using var mfCom        = opCom.ModelFormerJobAssignment();
using var probingMfCom = mfCom.AsInstanceOf<ICamApiModelFormerWithProbingItems>()
    ?? throw new Exception("Not a probing operation.");
```

> **nil vs `null`:** helpers built on `InvokeAndWrap` (`GetActiveProject()`, `CurrentOperation()`, `GetSelectedItem()`, `GetTemplateLibrary(i)`, `AddCycleByTemplate(...)`, `GetAction(i)`, …) never return C# `null` — a nil COM result comes back as a wrapper whose `.IsNull` is `true`, so `?? throw` after them never fires. Only `AsInstanceOf<T>()` returns C# `null` (when the object does not implement `T`).

To only test whether an operation is a probing one (as the [example](#examples) does), keep the cast inside `Invoke`:

```csharp
using var mfCom = opCom.ModelFormerJobAssignment();
bool isProbing = mfCom.Invoke(mf => mf is ICamApiModelFormerWithProbingItems);
```

---

## ICamApiModelFormerWithProbingItems

The root interface for the probing job assignment: programmatic manipulation of its items (movements, cycles, groups). Accessed via `AsInstanceOf<>()` from the operation's model former. Helpers: `ModelFormerWithProbingItemsHelper`.

### Adding items

| Helper (.NET) | Returns | Adds | XML type |
|---|---|---|---|
| `AddMovement()` | `ICamApiProbingModelItem` | Movement item (same as the "Movement" button in the UI) | `TMovementProbingItem` |
| `AddGroup()` | `ICamApiProbingModelItem` | Group container (same as the "Group" button in the UI) | `TGroupProbingItem` |
| `AddSurfaceCycle()` | `ICamApiSurfaceProbingCycle` | Surface probe | `TSingleSurfProbingCycle` |
| `AddBossCycle()` | `ICamApiBossProbingCycle` | Boss (outer cylinder) | `TBossProbingCycle` |
| `AddHoleCycle()` | `ICamApiHoleProbingCycle` | Hole (inner cylinder) | `THoleProbingCycle` |
| `AddHoleProtectedCycle()` | `ICamApiHoleProbingProtectedCycle` | Hole protected | `THoleProbingProtectedCycle` |
| `AddWebCycle()` | `ICamApiWebProbingCycle` | Web (two-point width) | `TWebProbingCycle` |
| `AddGrooveCycle()` | `ICamApiGrooveProbingCycle` | Groove (two-point groove width) | `TGrooveProbingCycle` |
| `AddGrooveProtectedCycle()` | `ICamApiGrooveProbingProtectedCycle` | Groove protected | `TGrooveProbingCycleProtected` |
| `AddThreePointsWebCycle()` | `ICamApiThreePointsWebProbingCycle` | Three-point web | `TThreePointsWebProbingCycle` |
| `AddExternalRectangleCycle()` | `ICamApiExternalRectangleProbingCycle` | External rectangle | `TExternalRectangleCycle` |
| `AddInternalRectangleCycle()` | `ICamApiInternalRectangleProbingCycle` | Internal rectangle | `TInternalRectangleCycle` |
| `AddInternalRectangleProtectedCycle()` | `ICamApiInternalRectangleProbingProtectedCycle` | Internal rectangle protected | `TInternalRectangleProtectedCycle` |
| `AddDoubleWallInternalCornerCycle()` | `ICamApiDoubleWallInternalCornerCycle` | Double wall — internal corner | `TDoubleWallInternalCornerCycle` |
| `AddDoubleWallExternalCornerCycle()` | `ICamApiDoubleWallExternalCornerCycle` | Double wall — external corner | `TDoubleWallExternalCornerCycle` |
| `AddTripleWallInternalCornerCycle()` | `ICamApiTripleWallInternalCornerCycle` | Triple wall — internal corner | `TTripleWallInternalCornerCycle` |
| `AddTripleWallExternalCornerCycle()` | `ICamApiTripleWallExternalCornerCycle` | Triple wall — external corner | `TTripleWallExternalCornerCycle` |
| `AddNcActionItem()` | `ICamApiNcActionProbingCycle` | NC action (custom NC block) | `TNCActionProbingItem` |
| `AddFrameOutputCycle()` | `ICamApiFrameOutputProbingCycle` | Frame output | `TFrameOutputProbingCycle` |

`AddMovement()` and `AddGroup()` return a wrapper around nil on failure (check `.IsNull`).

> Typed `Add*` methods return the specific geometry interface directly. Call `using` on the returned `ComWrapper` immediately if you don't need to configure it further — the item is already registered in the tree.

```csharp
// Add and configure in one block
using var surfCom = probingMfCom.AddSurfaceCycle();
surfCom.SetTargetPoint(new TST3DPoint { X = 10, Y = 20, Z = 5 });
surfCom.SetClearance(3.0);
```

### Tree operations

| Helper (.NET) | Description |
|---|---|
| `EnumerateProbingItems()` | All items of the tree, depth-first (wraps `GetItems()`; nil items are skipped) |
| `GetSelectedItem()` | Item selected in the job assignment tree; wrapper around nil if nothing is selected |
| `DeleteItem(itemCom)` | Deletes the given item from the tree |
| `Clear()` | Removes all items from the tree |

```csharp
// Enumerate all items (depth-first)
// NOTE: do NOT add `using (itemCom)` — EnumerateProbingItems disposes each item automatically
foreach (var itemCom in probingMfCom.EnumerateProbingItems())
{
    var typeName = itemCom.GetXMLTypeName(); // e.g. "TSingleSurfProbingCycle"
}

// Get the item selected in the tree panel
using var selectedCom = probingMfCom.GetSelectedItem(); // .IsNull if nothing is selected

// Delete an item
if (selectedCom is { IsNull: false })
    probingMfCom.DeleteItem(selectedCom);

// Remove all items
probingMfCom.Clear();
```

> **Lifetime:** each item wrapper yielded by `EnumerateProbingItems()` is disposed as soon as the loop moves on — don't keep it past the loop body or collect the sequence with `ToList()`. A wrapper you create from it (`itemCom.AsInstanceOf<T>()`) is yours and needs its own `using var` — see [com-lifetime.md](../general/com-lifetime.md).

#### ICamApiProbingModelItemIterator — raw traversal

`GetItems()` (no helper of its own; use `InvokeAndWrap(f => f.GetItems())`) returns a cursor-style iterator starting at the first root-level item. `ProbingModelItemIteratorHelper.AsEnumerable()` resets it and walks the tree depth-first like `EnumerateProbingItems()`, with the same disposal of the yielded wrappers, but it does not skip nil items: an empty tree yields one wrapper whose `.IsNull` is `true`.

The cursor methods have no helpers; call them through `Invoke` when you need the cursor itself (for example, to know the depth of an item):

```csharp
using var iteratorCom = probingMfCom.InvokeAndWrap(f => f.GetItems());
bool hasChildren = iteratorCom.Invoke(it => it.MoveToChild());
```

| IDL method | Description |
|---|---|
| `Current()` | Item at the cursor, or nil if the tree is empty |
| `MoveToSibling()` | Moves to the next sibling; `false` if there is none |
| `MoveToChild()` | Moves to the first child; `false` if the current item has no children |
| `MoveToParent()` | Moves to the parent; `false` if the current item is at root level |
| `Reset()` | Returns the cursor to the first root-level item |

### Adding from templates

| Helper (.NET) | Description |
|---|---|
| `GetTemplateLibraryCount()` | Number of loaded template libraries |
| `GetTemplateLibrary(index)` | `ICamApiProbingTemplateLibrary` at the zero-based index; wrapper around nil if out of range |
| `AddCycleByTemplate(templateFileName)` | Creates an item from a template file (`ICamApiProbingTemplate.TemplateFileName`); returns `ICamApiProbingModelItem`, wrapper around nil on failure |

Creating a cycle from a template is the preferred way — it matches the user workflow. Full listing in [Template Libraries](#template-libraries) below.

---

## ICamApiProbingModelItem

Base interface for every item in the probing tree (cycle, movement, group, etc.). Provides raw XML property access and type identification. Helpers: `ProbingModelItemHelper`.

| Helper / call | Description |
|---|---|
| `GetXMLTypeName()` | XML type name string (e.g. `"TSingleSurfProbingCycle"`, `"TGroupProbingItem"`) — quick type identification without touching `XMLProp` |
| `InvokeAndWrap(i => i.XMLProp)` | `IST_XMLPropPointer` with all type-specific parameters (e.g. `CycleCaption`, tolerances, geometry settings); changes written there are immediately reflected in the CAM model. No dedicated helper — see [XMLProp Access](#xmlprop-access-low-level) |

> **QI dispatch pattern:** all typed cycle interfaces are obtained from `ICamApiProbingModelItem` via `AsInstanceOf<T>()`. Each one is available only on items whose XML type inherits from the matching type (`ICamApiProbingCycle` — from `TProbingCycle`, `ICamApiSurfaceProbingCycle` — from `TSingleSurfProbingCycle`, …). On any other item the query for the interface fails and `AsInstanceOf<T>()` returns `null`.

```csharp
using var itemCom = probingMfCom.GetSelectedItem();
if (itemCom is { IsNull: false })
{
    var typeName = itemCom.GetXMLTypeName();

    // Narrow to typed cycle (only succeeds if the XML type matches)
    using var surfCom = itemCom.AsInstanceOf<ICamApiSurfaceProbingCycle>();
    if (surfCom != null)
    {
        var pt = surfCom.GetTargetPoint();
    }
}
```

---

## ICamApiProbingCycle — Common Cycle Properties

Available on all items whose XML type inherits from `TProbingCycle` (not on movement/group). Obtain via `AsInstanceOf<ICamApiProbingCycle>()` from `ICamApiProbingModelItem` or from a typed cycle wrapper returned by an `Add*Cycle()` helper. Helpers: `ProbingCycleHelper`.

| Helper | Property | Description |
|---|---|---|
| `GetCaption()` / `SetCaption(v)` | `Caption` | Display name of the cycle |
| `GetSubCode()` / `SetSubCode(v)` | `SubCode` | Postprocessor sub-code |
| `GetTransition()` / `SetTransition(v)` | `Transition` | Transition type to this cycle (`TProbingTransition`) |
| `GetFeed()` / `SetFeed(v)` | `Feed` | Feed type during transition (`TProbingFeed`) |
| `GetFeedDistance()` / `SetFeedDistance(v)` | `FeedDistance` | Feed distance |
| `GetActionsCount()` | `ActionsCount` | Number of attached actions (elements of the `CycleActions` array) |
| `GetAction(index)` | — | Action at the zero-based index as the base `ICamApiProbingAction` (wrapper around nil if out of range); use `AsInstanceOf` to narrow |
| `Add…Action()` | — | Adds an action to the cycle's action list and returns its typed interface — see [Cycle Actions](#cycle-actions) |

### TProbingTransition values

| Value | Integer | Meaning |
|---|---|---|
| `ptDefault` | 0 | Default transition |
| `ptShort` | 1 | Short transition |
| `ptOrtho` | 2 | Orthogonal transition |
| `ptSafeDist` | 3 | Safe distance transition |
| `ptSafeSurf` | 4 | Safe surface transition |

### TProbingFeed values

| Value | Integer | Meaning |
|---|---|---|
| `pfRapid` | 0 | Rapid feed |
| `pfNonProtected` | 1 | Non-protected (long transition) |
| `pfProtected` | 2 | Protected (short transition) |

```csharp
using var cycleCom = itemCom.AsInstanceOf<ICamApiProbingCycle>()!;
cycleCom.SetCaption("My Surface Probe");
cycleCom.SetTransition(TProbingTransition.ptSafeDist);
cycleCom.SetFeed(TProbingFeed.pfProtected);
```

---

## Cycle Geometry Interfaces

Each typed Add* method returns the geometry interface directly. All geometry interfaces are also obtainable via `AsInstanceOf<T>()` from `ICamApiProbingModelItem`. Points and vectors are `TST3DPoint` (fields `X`, `Y`, `Z`), points in world coordinates.

**Geometry items.** Every geometry interface except NC action and frame output also has `Set…GeometryItem(fullName)` methods that bind a side or wall of the cycle to a geometry entity of the model. `fullName` is the model-tree full path of the geometry entity: `ICAMAPIGeometryTreeNode.FullName` of its geometry tree node (helper `FullName()`, see [geometry.md](geometry.md)). These are write-only — there is no getter.

### ICamApiSurfaceProbingCycle (`TSingleSurfProbingCycle`)

Single-point surface probe. Helpers: `SurfaceProbingCycleHelper`.

| Helper | Description |
|---|---|
| `GetTargetPoint()` / `SetTargetPoint(v)` | Target point in world coordinates (`TST3DPoint`) |
| `GetTargetVector()` / `SetTargetVector(v)` | Target vector (probe approach direction) |
| `GetClearance()` / `SetClearance(v)` | Clearance distance |
| `GetStock()` / `SetStock(v)` | Material allowance |
| `SetFirstSideGeometryItem(fullName)` | Geometry item for the measurement surface |

### ICamApiBossProbingCycle / ICamApiHoleProbingCycle / ICamApiHoleProbingProtectedCycle

Circular boss or hole probe (shared property set). XML types: `TBossProbingCycle`, `THoleProbingCycle`, `THoleProbingProtectedCycle`. Helpers: `BossHoleProbingCycleHelper`.

| Helper | Description |
|---|---|
| `GetTargetPoint()` / `SetTargetPoint(v)` | First probe touch point |
| `GetCenterPoint()` / `SetCenterPoint(v)` | Center of the boss/hole |
| `GetTargetVector()` / `SetTargetVector(v)` | Probe approach direction |
| `GetTopClearanceEnabled()` / `SetTopClearanceEnabled(v)` | Whether the top clearance move is enabled |
| `GetTopClearance()` / `SetTopClearance(v)` | Clearance above the top of the boss / the hole entry |
| `GetSideClearance()` / `SetSideClearance(v)` | Lateral clearance from the boss surface / hole wall |
| `GetDepth()` / `SetDepth(v)` | Probing depth (Z travel during measurement) |
| `GetDiameter()` / `SetDiameter(v)` | Nominal boss/hole diameter |
| `GetStock()` / `SetStock(v)` | Material allowance on the surface |
| `SetCycleVariantIsAngular(startAngle, stepCnt, angularStep)` | Switch to the angular (multi-touch) variant |
| `SetCycleVariantIsRectangular()` | Switch to the rectangular variant (4 measurement points) |
| `GetCycleVariantIsAngular(out startAngle, out stepCnt, out angularStep)` | `true` if the angular variant is active, and fills the out-parameters with its settings; `false` if rectangular |
| `GetCycleVariantIsRectangular()` | `true` if the rectangular variant is active |
| `SetFirstSideGeometryItem(fullName)` | Geometry item for the measurement surface |

```csharp
using var holeCom = probingMfCom.AddHoleCycle();
holeCom.SetCenterPoint(new TST3DPoint { X = 50, Y = 30, Z = 0 });
holeCom.SetDiameter(20.0);
holeCom.SetCycleVariantIsAngular(0.0, 6, 60.0);   // start angle, step count, angular step

if (holeCom.GetCycleVariantIsAngular(out double startAngle, out int stepCnt, out double angularStep))
    Console.WriteLine($"angular: start {startAngle}, {stepCnt} steps of {angularStep}");
```

### ICamApiWebProbingCycle / ICamApiGrooveProbingCycle / ICamApiGrooveProbingProtectedCycle

Two-point width measurement (web = external, groove = internal). XML types: `TWebProbingCycle`, `TGrooveProbingCycle`, `TGrooveProbingCycleProtected`. Helpers: `WebGrooveProbingCycleHelper`.

| Helper | Description |
|---|---|
| `GetTargetPoint1()` / `SetTargetPoint1(v)` | First touch point (wall 1) |
| `GetTargetVector1()` / `SetTargetVector1(v)` | Probe approach direction for wall 1 |
| `GetTargetPoint2()` / `SetTargetPoint2(v)` | Second touch point (wall 2) |
| `GetTargetVector2()` / `SetTargetVector2(v)` | Probe approach direction for wall 2 |
| `GetTopClearanceEnabled()` / `SetTopClearanceEnabled(v)` | Whether the top clearance move is enabled |
| `GetTopClearance()` / `SetTopClearance(v)` | Clearance above the web / groove |
| `GetSideClearance()` / `SetSideClearance(v)` | Lateral clearance from each wall |
| `GetDepth()` / `SetDepth(v)` | Probing depth (Z travel during measurement) |
| `GetWidth()` / `SetWidth(v)` | Nominal width |
| `GetStock()` / `SetStock(v)` | Material allowance on the walls |
| `SetFirstSideGeometryItem(fullName)` | Geometry item for the first side (wall 1) |
| `SetSecondSideGeometryItem(fullName)` | Geometry item for the second side (wall 2) |

### ICamApiThreePointsWebProbingCycle (`TThreePointsWebProbingCycle`)

Three-point web probe — the full two-point web set above (including `SetFirstSideGeometryItem` and `SetSecondSideGeometryItem`) plus a third touch point. Helpers: `WebGrooveProbingCycleHelper`.

| Helper | Additional member |
|---|---|
| `GetTargetPoint3()` / `SetTargetPoint3(v)` | Third touch point |
| `GetTargetVector3()` / `SetTargetVector3(v)` | Third approach direction |
| `SetTopSideGeometryItem(fullName)` | Geometry item for the top side |

### ICamApiExternalRectangleProbingCycle / ICamApiInternalRectangleProbingCycle / ICamApiInternalRectangleProbingProtectedCycle

Rectangle probe: two geometry pairs (`Geom1`, `Geom2`), two touch points each. XML types: `TExternalRectangleCycle`, `TInternalRectangleCycle`, `TInternalRectangleProtectedCycle`. Helpers: `RectangleProbingCycleHelper`.

| Helper | Description |
|---|---|
| `GetGeom1TargetPoint1()` / `SetGeom1TargetPoint1(v)` | Geom1, first touch point |
| `GetGeom1TargetVector1()` / `SetGeom1TargetVector1(v)` | Geom1, first approach direction |
| `GetGeom1TargetPoint2()` / `SetGeom1TargetPoint2(v)` | Geom1, second touch point |
| `GetGeom1TargetVector2()` / `SetGeom1TargetVector2(v)` | Geom1, second approach direction |
| `GetGeom2TargetPoint1()` / `SetGeom2TargetPoint1(v)` | Geom2, first touch point |
| `GetGeom2TargetVector1()` / `SetGeom2TargetVector1(v)` | Geom2, first approach direction |
| `GetGeom2TargetPoint2()` / `SetGeom2TargetPoint2(v)` | Geom2, second touch point |
| `GetGeom2TargetVector2()` / `SetGeom2TargetVector2(v)` | Geom2, second approach direction |
| `GetFeedDistance()` / `SetFeedDistance(v)` | Feed distance |
| `GetAllDepth()` / `SetAllDepth(v)` | Probing depth for both geometry pairs |
| `GetAllStock()` / `SetAllStock(v)` | Material allowance applied to all sides |
| `SetGeom1FirstSideGeometryItem(fullName)` / `SetGeom1SecondSideGeometryItem(fullName)` | Geometry items for the Geom1 touch points |
| `SetGeom2FirstSideGeometryItem(fullName)` / `SetGeom2SecondSideGeometryItem(fullName)` | Geometry items for the Geom2 touch points |

### ICamApiDoubleWallInternalCornerCycle / ICamApiDoubleWallExternalCornerCycle

Two-wall corner probe. XML types: `TDoubleWallInternalCornerCycle`, `TDoubleWallExternalCornerCycle`. Helpers: `DoubleTripleWallProbingCycleHelper`.

| Helper | Description |
|---|---|
| `GetTargetPoint1()` / `SetTargetPoint1(v)` | Wall 1 touch point |
| `GetTargetVector1()` / `SetTargetVector1(v)` | Wall 1 approach direction |
| `GetTargetPoint2()` / `SetTargetPoint2(v)` | Wall 2 touch point |
| `GetTargetVector2()` / `SetTargetVector2(v)` | Wall 2 approach direction |
| `GetClearance1()` / `SetClearance1(v)` | Clearance from wall 1 |
| `GetClearance2()` / `SetClearance2(v)` | Clearance from wall 2 |
| `GetStepCnt1()` / `SetStepCnt1(v)` | Number of probing steps along wall 1 (`int`) |
| `GetStep1()` / `SetStep1(v)` | Step size along wall 1 |
| `GetStepCnt2()` / `SetStepCnt2(v)` | Number of probing steps along wall 2 (`int`) |
| `GetStep2()` / `SetStep2(v)` | Step size along wall 2 |
| `GetStock()` / `SetStock(v)` | Material allowance on the corner walls |
| `SetFirstWallGeometryItem(fullName)` / `SetSecondWallGeometryItem(fullName)` | Geometry items for wall 1 / wall 2 |

### ICamApiTripleWallInternalCornerCycle / ICamApiTripleWallExternalCornerCycle

Three-wall corner probe (`TTripleWallInternalCornerCycle`, `TTripleWallExternalCornerCycle`) — same as double wall but adds a third wall: `GetTargetPoint3()` / `SetTargetPoint3(v)`, `GetTargetVector3()` / `SetTargetVector3(v)`, `GetClearance3()` / `SetClearance3(v)`, `GetStepCnt3()` / `SetStepCnt3(v)`, `GetStep3()` / `SetStep3(v)` and `SetThirdWallGeometryItem(fullName)`. External corner additionally has `GetDepth()` / `SetDepth(v)` (overall probing depth).

### ICamApiNcActionProbingCycle (`TNCActionProbingItem`)

Inserts a custom NC block. Helpers: `NcActionFrameOutputProbingCycleHelper`.

| Helper | Description |
|---|---|
| `GetOutputMode()` / `SetOutputMode(v)` | `int`: 0 = EXTCYCLE (output as external cycle call), 1 = INSERT (insert the raw NC string) |
| `GetStringToInsert()` / `SetStringToInsert(v)` | The NC string to insert when `OutputMode` is INSERT |

### ICamApiFrameOutputProbingCycle (`TFrameOutputProbingCycle`)

Outputs a coordinate frame in a specified format. Helpers: `NcActionFrameOutputProbingCycleHelper`.

| Helper | Description |
|---|---|
| `GetTargetFrame()` / `SetTargetFrame(v)` | Target frame (`TST3DMatrix`, 4×4 homogeneous matrix: position + XYZ Euler rotation in degrees) |
| `GetParentFrame()` / `SetParentFrame(v)` | Parent frame (`TST3DMatrix`); the target frame is expressed relative to it |
| `GetFrameOutputFormat()` / `SetFrameOutputFormat(v)` | `int`: 0 = Matrix, 1 = Quaternion, 2 = EulerXYZ, ... |

---

## Cycle Actions

Actions are post-measurement operations attached to a cycle (e.g. "write result to tool offset register"); they form the cycle's `CycleActions` array. Access the action list via `ICamApiProbingCycle`. Helpers: `ProbingCycleHelper` (add/read on the cycle), `ProbingActionHelper` (action properties), `CustomPropGroupProbingActionHelper`.

| Helper on `ICamApiProbingCycle` | Returns | XML type |
|---|---|---|
| `AddSetToolOffsetAction()` | `ICamApiSetToolOffsetProbingAction` | `TSetToolOffsetCycleAction` |
| `AddCheckBrokenToolAction()` | `ICamApiCheckBrokenToolProbingAction` | `TCheckBrokenToolCycleAction` |
| `AddSetWcsAction()` | `ICamApiSetWcsProbingAction` | `TSetWCSCycleAction` |
| `AddCalibrateToolProbeAction()` | `ICamApiCalibrateToolProbeProbingAction` | `TCalibrateToolProbeCycleAction` |
| `AddCalibratePartProbeAction()` | `ICamApiCalibratePartProbeProbingAction` | `TCalibratePartProbeCycleAction` |
| `AddWriteToReportAction()` | `ICamApiWriteToReportProbingAction` | `TWriteToReportCycleAction` |
| `AddCustomPropGroupAction()` | `ICamApiCustomPropGroupProbingAction` | `TProbingCycleCustomPropGroup` |
| `AddCustomPropAction()` | `ICamApiCustomProbingAction` | `TProbingCycleCustomProp` |

`ICamApiProbingAction` is the base interface of every element of the list; its only member is `ActionType` (helper `GetActionType()`), the XML type name of the action. Narrow it with `AsInstanceOf<T>()`.

```csharp
using var cycleCom = itemCom.AsInstanceOf<ICamApiProbingCycle>()!;

// Add actions
using var offsetAction = cycleCom.AddSetToolOffsetAction();
offsetAction.SetToolNumber(1);
offsetAction.SetCorrector1(1);
offsetAction.SetCorrector2(101);

// Enumerate existing actions
int count = cycleCom.GetActionsCount();
for (int i = 0; i < count; i++)
{
    using var actionCom = cycleCom.GetAction(i)!;
    var actionType = actionCom.GetActionType(); // e.g. "TSetToolOffsetCycleAction"

    using var wcsCom = actionCom.AsInstanceOf<ICamApiSetWcsProbingAction>();
    if (wcsCom != null)
        Console.WriteLine($"Set WCS: {wcsCom.GetOffsetMode()} {wcsCom.GetCSNumber()}");
}
```

> **Note (from the example):** the [PartCalibrationWorkflowNet example](#examples) adds a Write To Report action to every cycle it creates — without one the operation is shown incomplete (red). It also uses a generous clearance: too small a clearance makes the cycle invalid.

### ICamApiSetToolOffsetProbingAction (`TSetToolOffsetCycleAction`)

Writes the measured offset into the tool compensation register after probing.

| Helper | Description |
|---|---|
| `GetToolNumber()` / `SetToolNumber(v)` | Tool number whose offset is updated |
| `GetCorrector1()` / `SetCorrector1(v)` | Length corrector register number (typically equals `ToolNumber`) |
| `GetCorrector2()` / `SetCorrector2(v)` | Radius corrector register number (typically 100 + `ToolNumber`) |

### ICamApiCheckBrokenToolProbingAction (`TCheckBrokenToolCycleAction`)

Same properties as `SetToolOffset` (the XML type inherits `TSetToolOffsetCycleAction`): `GetToolNumber()` / `SetToolNumber(v)` — tool to check, `GetCorrector1()` / `SetCorrector1(v)` — length corrector register, `GetCorrector2()` / `SetCorrector2(v)` — radius corrector register. Compares the measured value against the stored offset to detect tool breakage.

### ICamApiSetWcsProbingAction (`TSetWCSCycleAction`)

Activates a work coordinate system (WCS) offset after probing.

| Helper | Description |
|---|---|
| `GetOffsetMode()` / `SetOffsetMode(v)` | How the CS number is determined — `TProbingWcsOffsetMode` (see below) |
| `GetCSNumber()` / `SetCSNumber(v)` | `double`: WCS register number (e.g. 54 for G54); only meaningful when `OffsetMode` is `pwomOneWCS` or `pwomParametrical` |

**TProbingWcsOffsetMode values:**

| Value | Integer | Meaning |
|---|---|---|
| `pwomGlobal` | 0 | Global WCS (no explicit CS number) |
| `pwomOneWCS` | 1 | Explicit WCS number (`CSNumber` specifies the register, e.g. 54) |
| `pwomParametrical` | 2 | Parametrical WCS (`CSNumber` is a parameter reference) |
| `pwomLocalCS` | 3 | Local coordinate system |

### ICamApiCalibrateToolProbeProbingAction / ICamApiCalibratePartProbeProbingAction

`TCalibrateToolProbeCycleAction` calibrates the tool-length probe against a reference tool; `TCalibratePartProbeCycleAction` calibrates the part-measurement probe against a reference surface.

| Helper | Description |
|---|---|
| `GetProbeNumber()` / `SetProbeNumber(v)` | Probe tool number |
| `GetCorrector1()` / `SetCorrector1(v)` | Length corrector register number |
| `GetCorrector2()` / `SetCorrector2(v)` | Radius corrector register number |

### ICamApiWriteToReportProbingAction (`TWriteToReportCycleAction`)

Stores the measured value in a report with a component/feature index.

| Helper | Description |
|---|---|
| `GetComponentNumber()` / `SetComponentNumber(v)` | Component number of the report entry |
| `GetFeatureNumber()` / `SetFeatureNumber(v)` | Feature number of the report entry |

Writing either number switches it to explicit (fixed) mode and stores the value; reading returns the resolved value, `0` if the number is not in explicit mode.

### ICamApiCustomProbingAction (`TProbingCycleCustomProp`)

A single custom property with a postprocessor code and typed value — used both as a standalone action and as a member of a custom property group.

| Helper | Description |
|---|---|
| `GetCaption()` / `SetCaption(v)` | Display caption (`PropCaption` XML field) |
| `GetCode()` / `SetCode(v)` | Postprocessor code (`PropCode` XML field) |
| `GetPropType()` / `SetPropType(v)` | `TProbingCustomPropType`; setting it switches the active value field |
| `GetDoubleValue()` / `SetDoubleValue(v)` | Double value (`DoublePropValue`); the setter also sets `PropType` to `pcptDouble` |
| `GetIntegerValue()` / `SetIntegerValue(v)` | Integer value (`IntegerPropValue`); the setter also sets `PropType` to `pcptInteger` |
| `GetBooleanValue()` / `SetBooleanValue(v)` | Boolean value (`BooleanPropValue`); the setter also sets `PropType` to `pcptBoolean` |
| `GetStringValue()` / `SetStringValue(v)` | String value (`StringPropValue`); the setter also sets `PropType` to `pcptString` |

Each value is only meaningful when `PropType` matches it. The `Set…Value` helpers set `PropType` first and then the value; when writing a value through raw `Invoke`, set `PropType` yourself.

**TProbingCustomPropType values** (match the `PropType` integer stored in XML):

| Value | XML integer | Active value |
|---|---|---|
| `pcptDouble` | 0 | `DoubleValue` |
| `pcptInteger` | 1 | `IntegerValue` |
| `pcptBoolean` | 2 | `BooleanValue` |
| `pcptString` | 3 | `StringValue` |

### ICamApiCustomPropGroupProbingAction (`TProbingCycleCustomPropGroup`)

A named group containing multiple `ICamApiCustomProbingAction` items.

| Helper | Description |
|---|---|
| `GetGroupCaption()` / `SetGroupCaption(v)` | Group display name (`GroupCaption` XML field) |
| `GetPropCount()` | Number of custom properties in the group |
| `GetProp(index)` | `ICamApiCustomProbingAction` at the zero-based index |
| `AddProp()` | Adds a new custom property (`TProbingCycleCustomProp`) to the group and returns it |
| `EnumerateCustomProbingActions()` | Iterates all props in the group; each wrapper is disposed automatically after the loop body |

```csharp
using var group = cycleCom.AddCustomPropGroupAction();
group.SetGroupCaption("Custom Data");

using var propDouble = group.AddProp();
propDouble.SetCaption("Diameter");
propDouble.SetDoubleValue(12.5);

using var propInt = group.AddProp();
propInt.SetCaption("Count");
propInt.SetIntegerValue(3);

using var propBool = group.AddProp();
propBool.SetCaption("Enabled");
propBool.SetBooleanValue(true);

using var propStr = group.AddProp();
propStr.SetCaption("Label");
propStr.SetStringValue("ABC");

// Enumerate — no Dispose() needed in the loop body
foreach (var p in group.EnumerateCustomProbingActions())
{
    var valueStr = p.GetPropType() switch
    {
        TProbingCustomPropType.pcptDouble  => p.GetDoubleValue().ToString("F3"),
        TProbingCustomPropType.pcptInteger => p.GetIntegerValue().ToString(),
        TProbingCustomPropType.pcptBoolean => p.GetBooleanValue().ToString(),
        TProbingCustomPropType.pcptString  => $"\"{p.GetStringValue()}\"",
        _                                  => "?"
    };
    Console.WriteLine($"  \"{p.GetCaption()}\" = {valueStr}");
}
```

### AddCustomPropAction — standalone

Adds a single `ICamApiCustomProbingAction` directly to the cycle (not inside a group):

```csharp
using var prop = cycleCom.AddCustomPropAction();
prop.SetCaption("Tolerance");
prop.SetCode(99);
prop.SetDoubleValue(0.05);
```

---

## Template Libraries

Template libraries (`.scpbl` files) contain pre-configured cycle setups — the primary way users add cycles in the UI. Helpers: `ProbingTemplateHelper`.

**ICamApiProbingTemplateLibrary** — one library:

| Helper | Description |
|---|---|
| `GetCaption()` | Display name of the library |
| `GetTemplateCount()` | Total number of templates in the library (all groups included) |
| `GetTemplate(index)` | `ICamApiProbingTemplate` at the zero-based flat index; wrapper around nil if out of range |

**ICamApiProbingTemplate** — one template:

| Helper | Description |
|---|---|
| `GetCaption()` | Display caption of the template |
| `GetTemplateFileName()` | Internal file path of the template XML — the argument of `AddCycleByTemplate` |

```csharp
// List all libraries and templates
string? templateFileName = null;
int libCount = probingMfCom.GetTemplateLibraryCount();
for (int i = 0; i < libCount; i++)
{
    using var lib = probingMfCom.GetTemplateLibrary(i)!;
    string libName = lib.GetCaption();

    int tmplCount = lib.GetTemplateCount();
    for (int j = 0; j < tmplCount; j++)
    {
        using var tmpl = lib.GetTemplate(j)!;
        string tmplName = tmpl.GetCaption();
        templateFileName ??= tmpl.GetTemplateFileName(); // pass to AddCycleByTemplate
    }
}

// Add a cycle from a template
if (templateFileName != null)
{
    using var newItemCom = probingMfCom.AddCycleByTemplate(templateFileName)!;
    if (newItemCom.IsNull)
        throw new Exception("Cycle could not be created from the template.");
    var typeName = newItemCom.GetXMLTypeName();
}
```

---

## XMLProp Access (Low-level)

Every `ICamApiProbingModelItem` exposes `XMLProp` (`IST_XMLPropPointer`) for direct read/write of any XML field not covered by a typed interface. There is no probing-specific helper for it — wrap the property and use the `XMLPropPointerHelper` methods (`Str` / `SetStr`, `Flt` / `SetFlt`, `Int` / `SetInt`, `Bol` / `SetBol`, `PropExists`, …). See also the XMLProp notes in [nc-simulation.md](nc-simulation.md).

```csharp
using var itemCom = probingMfCom.GetSelectedItem()!;
using var xmlPropCom = itemCom.InvokeAndWrap(i => i.XMLProp);
// Str / SetStr throw if the property does not exist;
// the overloads with ignoreMissing: true return "" / skip instead
string caption = xmlPropCom.Str("CycleCaption");
xmlPropCom.SetStr("CycleCaption", "My Cycle");
```

Prefer the typed interfaces above where they cover a field — e.g. `ICamApiProbingCycle.Caption` instead of `CycleCaption`.

---

## Complete Example

```csharp
using CAMAPI.DotnetHelper;
using CAMAPI.ModelFormerTypes;
using STTypes;

// Get the model former for the active probing operation
using var appCom  = ComWrapper.Create(context.CamApplication);
using var projCom = appCom.GetActiveProject();
using var techCom = projCom.Technologist();
using var opCom   = techCom.CurrentOperation();
using var mfCom   = opCom.ModelFormerJobAssignment();
using var pmfCom  = mfCom.AsInstanceOf<ICamApiModelFormerWithProbingItems>()
    ?? throw new Exception("Not a probing operation.");

// Add a surface cycle and configure it
using var surfCom = pmfCom.AddSurfaceCycle();
surfCom.SetTargetPoint(new TST3DPoint { X = 0, Y = 0, Z = 10 });
surfCom.SetTargetVector(new TST3DPoint { X = 0, Y = 0, Z = -1 });
surfCom.SetClearance(5.0);

// Common cycle properties: narrow the same cycle to ICamApiProbingCycle
using var cyclePropsCom = surfCom.AsInstanceOf<ICamApiProbingCycle>()!;
cyclePropsCom.SetCaption("Top Surface");

// Add a report action to it
using var reportAction = cyclePropsCom.AddWriteToReportAction();
reportAction.SetComponentNumber(1);
reportAction.SetFeatureNumber(1);
```

---

## Probe tools in a machine kit

When editing machine kits (`CAMAPI.MachineKit`), probe tools have their own component types in `TMachineKitComponentType`: `mkctProbe` (28) and `mkctProbingTurn` (56). See [machine-kit.md](machine-kit.md).

---

## Examples

- [`FullWorkflow/PartCalibrationWorkflowNet` → `ProbingCyclesService.cs`](../../FullWorkflow/PartCalibrationWorkflowNet/project/main/Service/ProbingCyclesService.cs) — detects a probing operation by narrowing its model former to `ICamApiModelFormerWithProbingItems`, then adds and configures measuring cycles (with a Write To Report action each) as part of a full part-calibration workflow.
