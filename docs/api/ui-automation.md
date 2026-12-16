# UI Automation — CAMAPI Reference

> Read and drive the interface of ENCY as a user does: walk the tree of its windows and elements, read their state, text and screen bounds in snapshots, press buttons, select tabs and rows, expand rows, toggle check boxes, enter values, scroll, and get events when an element changes or an action ends.

**Namespace:** `CAMAPI.UiAutomation`
**Helpers:** `UiAutomationHelper`, `UiElementHelper`, `UiOperationHelper`, `UiAutomationEventHandler` and the .NET readers `UiElementSnapshot`, `UiSnapshotPage`, `UiRect`, `UiProviderLink` (`CAMAPI.DotnetHelper`); the accessor `GetUiAutomation` is in `ApplicationMainFormHelper`
**Over IPC:** the same API, plus deadlines and the walk over several processes — see [`../ipc/ui-automation.md`](../ipc/ui-automation.md)

---

## Table of Contents

1. [Concepts](#1-concepts)
2. [ICamApiUiAutomation](#2-icamapiuiautomation)
3. [ICamApiUiElement — finding and walking](#3-icamapiuielement--finding-and-walking)
4. [Snapshots](#4-snapshots)
5. [Collections in portions](#5-collections-in-portions)
6. [Patterns — what an element can do](#6-patterns--what-an-element-can-do)
7. [Operations](#7-operations)
8. [Watches and events](#8-watches-and-events)
9. [Embedded providers](#9-embedded-providers)
10. [Enum reference](#10-enum-reference)
11. [Full example](#11-full-example)
12. [Errors](#12-errors)
13. [Pitfalls](#13-pitfalls)

---

## 1. Concepts

- **Provider.** The automation of the interface of one process (`ICamApiUiAutomation`). In an extension it is the automation of the ENCY instance the extension runs in: `ICamApiApplicationMainForm.UiAutomation`. `ProviderId` names its session and is new on each start of the process.
- **Tree.** The root element has the windows of the process as its children. Only elements with an id (`AutomationId`) are in the tree; the children of an element without an id take its place.
- **Handle.** `ICamApiUiElement.Handle` is the identity of an element at the provider within one session. Keep handles, not element objects, between calls: `GetElement(handle)` gives the element again, `GetSnapshots(handles)` reads many at once.
- **Path.** The ids of an element and its ancestors joined by `/`; a `/` or `\` inside an id is escaped with `\`. `FindElementByPath` takes the path from the root.
- **Element object.** `ICamApiUiElement` stands over its handle: each call finds the element anew. Its role, id and the patterns it gives through `QueryInterface` are fixed when the provider issues the object. An element that is gone gives `uresStaleElement` or `uresNotFound`.
- **Snapshot.** The data of an element read on the main thread at one moment (`ICamApiUiElementSnapshot`): identity, state bits, bounds, caption, hint and revisions. You ask only for the groups you need.
- **Patterns.** What an element can do — click, select, expand, toggle, enter a value, take the focus, scroll, list items, realize. Each `ucXxx` bit of `Capabilities` has a pattern interface the element object gives through `QueryInterface` ([§6](#6-patterns--what-an-element-can-do)).
- **Operation.** Every action is deferred to the main thread and returns an `ICamApiUiOperation` at once. It runs after the messages already queued, in a modal loop too. Read its state, wait for it or get an event when it ends ([§7](#7-operations)).
- **Threads.** `ICamApiUiAutomation` takes calls from any thread; the provider reads the interface on its main thread.
- **Outcome.** Each call has an `out Reason` of type `TCamApiUiResult`. A call that fails also sets `ResultStatus` to `rsError` with the text; an item of a list carries its outcome as data. The helpers throw on a refusal; their `Try*` forms return the reason and its text instead ([§12](#12-errors)).

---

## 2. ICamApiUiAutomation

```csharp
using CAMAPI.Application;
using CAMAPI.DotnetHelper;
using CAMAPI.UiAutomation;

// applicationCom: ComWrapper<ICamApiApplication>, see entry-points.md
using var mainFormCom = applicationCom.MainForm();
using var automationCom = mainFormCom.GetUiAutomation();   // ComWrapper<ICamApiUiAutomation>
if (automationCom.IsNull)
    return;                                                  // the application has no interface automation
```

`GetUiAutomation` gives a null wrapper when the application has none. The main form is described in [ui.md](ui.md#icamapiapplicationmainform).

### Properties

| Helper method | Returns | Description |
|---|---|---|
| `ProviderId()` | `string` | Id of the session of the provider: new on each start of the process |
| `Kind()` | `TCamApiUiProviderKind` | Kind of the provider |
| `ProcessId()` | `int` | Process of the provider |
| `ContractVersion()` | `int` | Version of the contract the provider follows |
| `MaxBatchSize()` | `int` | Most handles of `GetSnapshots` and most snapshots of a portion |

### Finding elements

| Helper method | Returns | Description |
|---|---|---|
| `Root()` | `ComWrapper<ICamApiUiElement>` | Root of the tree: its children are the windows of the process |
| `TryGetRoot(out reason, out description)` | `ComWrapper<ICamApiUiElement>` | The same; a null wrapper and `uresBusy` when the main thread does not take the call within its wait |
| `GetElement(handle)` | `ComWrapper<ICamApiUiElement>` | Element of the handle; throws when the handle is stale or the element is not there |
| `TryGetElement(handle, out reason, out description)` | `ComWrapper<ICamApiUiElement>` | The same; a null wrapper with `uresStaleElement` or `uresNotFound` |
| `FindElementByPath(path)` | `ComWrapper<ICamApiUiElement>` | Element at the path from the root; throws when there is none or several |
| `TryFindElementByPath(path, out reason, out description)` | `ComWrapper<ICamApiUiElement>` | The same; `uresNotFound`, or `uresAmbiguous` when several fit |
| `FindAllByPath(path, limit, fields = AllFields)` | `UiSnapshotPage` | Elements at the path through every twin on the way — the matches `FindElementByPath` refuses as `uresAmbiguous`: a snapshot of each with its handle and path. `limit` is 1..`MaxBatchSize`; `TotalCount` is `-1` when the search stopped at the limit. None is an empty list |
| `TryFindAllByPath(path, limit, fields, out reason, out description)` | `UiSnapshotPage?` | The same; `null` when the provider refuses |
| `FindElement(automationId)` | `ComWrapper<ICamApiUiElement>` | Element with the id anywhere in the windows: `Root().FindDescendant(automationId)`. Throws when there is none or several |
| `TryFindElement(automationId, out reason, out description)` | `ComWrapper<ICamApiUiElement>` | The same without throwing for the search (the root is still read with `Root()`) |
| `GetSnapshots(handles, fields = AllFields)` | `IReadOnlyList<UiElementSnapshot>` | Snapshots of the elements of the handles, read at one moment. At most `MaxBatchSize` handles. A stale handle gives its item a `Reason`, not an exception. Fields `0` read only the generations and revisions |
| `GetProviderLinks()` | `(IReadOnlyList<UiProviderLink> Links, long Revision)` | Providers embedded into this one ([§9](#9-embedded-providers)) |

Events and watches are in [§8](#8-watches-and-events).

> **Direct access (IDL):** `ICamApiApplicationMainForm.UiAutomation` (property); `ICamApiUiAutomation`: properties `ProviderId`, `Kind`, `ProcessId`, `ContractVersion`, `MaxBatchSize`; `GetRoot(out Reason, out ResultStatus)`, `GetElement(Handle, out Reason, out ResultStatus)`, `FindElementByPath(Path, out Reason, out ResultStatus)`, `FindAllByPath(Path, Limit, Fields, out Reason, out ResultStatus)` → `ICamApiUiSnapshotList`, `GetSnapshots(Handles: IListString, Fields, out Reason, out ResultStatus)` → `ICamApiUiSnapshotList`, `GetProviderLinks(out Reason, out ResultStatus)` → `ICamApiUiProviderLinkList`, `WatchElement`, `UnwatchElement`, `WatchOperation`, `RegisterHandler`, `UnregisterHandler`. `Fields` is an `integer` of `TCamApiUiSnapshotField` bits.

---

## 3. ICamApiUiElement — finding and walking

| Helper method | Returns | Description |
|---|---|---|
| `Handle()` | `string` | Handle of the element: its identity at the provider |
| `Role()` | `TCamApiUiRole` | Role, fixed when the object is issued |
| `AutomationId()` | `string` | Id of the element |
| `GetSnapshot(fields = AllFields)` | `UiElementSnapshot` | Snapshot now; throws when there is none: the element is stale, not there, or the provider is busy |
| `TryGetSnapshot(fields, out reason, out description)` | `UiElementSnapshot?` | The same; `null` with the reason |
| `GetParent()` | `ComWrapper<ICamApiUiElement>` | Parent; the root for a window. The root itself has no parent (`uresNotFound`) |
| `GetChildren(continuationToken = "", limit = 0, fields = AllFields)` | `UiSnapshotPage` | One portion of the children **shown now** ([§5](#5-collections-in-portions)) |
| `TryGetChildren(continuationToken, limit, fields, out reason, out description)` | `UiSnapshotPage?` | The same; `null` with the reason |
| `GetAllChildren(fields = AllFields)` | `IReadOnlyList<UiElementSnapshot>` | Every portion of the children; read anew when they change between portions |
| `FindDescendant(automationId, maxDepth = 0)` | `ComWrapper<ICamApiUiElement>` | Descendant with the id not deeper than `maxDepth` levels, `0` — any depth. Throws when there is none or several |
| `TryFindDescendant(automationId, maxDepth, out reason, out description)` | `ComWrapper<ICamApiUiElement>` | The same; a null wrapper with `uresNotFound` or `uresAmbiguous` |
| `FindAllDescendants(automationId, maxDepth, limit, fields = AllFields)` | `UiSnapshotPage` | The matches `FindDescendant` refuses as `uresAmbiguous`: a snapshot of each with its handle and path. `limit` is 1..`MaxBatchSize`, another value is `uresInvalidArgument`; `usfIdentity` is always added to `fields`; `TotalCount` is `-1` when the search stopped at the limit; no portions. None is an empty list |
| `TryFindAllDescendants(automationId, maxDepth, limit, fields, out reason, out description)` | `UiSnapshotPage?` | The same; `null` when the provider refuses |
| `BringIntoView()` | `ComWrapper<ICamApiUiOperation>` | Show the element: switch the tabs and expand the rows above it, scroll to it |

`ICamApiUiElement.ProviderId` (the session of the provider of the element) has no helper: `elementCom.Invoke(e => e.ProviderId)`.

Walk the tree to learn the ids and paths of the elements you need; a child snapshot carries the handle to go on with:

```csharp
static void Dump(ComWrapper<ICamApiUiAutomation> automationCom, ComWrapper<ICamApiUiElement> elementCom,
    TextWriter output, int depth)
{
    foreach (var child in elementCom.GetAllChildren())
    {
        output.WriteLine($"{new string(' ', depth * 2)}{child.Role} {child.Path} \"{child.Caption}\"");
        using var childCom = automationCom.TryGetElement(child.Handle, out var reason, out _);
        if (reason == TCamApiUiResult.uresOk)
            Dump(automationCom, childCom, output, depth + 1);   // gone meanwhile: skipped
    }
}

using var rootCom = automationCom.Root();
Dump(automationCom, rootCom, output, 0);
```

When a search is ambiguous, list the candidates and pick one by its path:

```csharp
using var elementCom = automationCom.TryFindElementByPath(path, out var reason, out var description);
if (reason == TCamApiUiResult.uresAmbiguous)
{
    var matches = automationCom.FindAllByPath(path, automationCom.MaxBatchSize());
    foreach (var match in matches.Items)
        output.WriteLine($"{match.Path} {match.Bounds}");
}
else if (reason != TCamApiUiResult.uresOk)
    output.WriteLine($"{path}: {reason} {description}");
```

> **Direct access (IDL):** properties `Handle`, `ProviderId`, `Role`, `AutomationId`; `GetSnapshot(Fields)` → `ICamApiUiElementSnapshot` (no status: its `Reason` tells why there is none); `GetParent(out Reason, out ResultStatus)`, `GetChildren(ContinuationToken, Limit, Fields, out Reason, out ResultStatus)`, `FindDescendant(AutomationId, MaxDepth, out Reason, out ResultStatus)`, `FindAllDescendants(AutomationId, MaxDepth, Limit, Fields, out Reason, out ResultStatus)`, `BringIntoView(out Reason, out ResultStatus)` → `ICamApiUiOperation`.

---

## 4. Snapshots

A snapshot is read on the main thread at one moment. The groups not asked keep their defaults. The helpers read `ICamApiUiElementSnapshot` into a .NET `UiElementSnapshot` at once and release the COM object.

### Groups of fields — TCamApiUiSnapshotField

| Bit | Fills |
|---|---|
| `usfIdentity` (1) | `Role`, `AutomationId`, `Path`, `Capabilities` |
| `usfState` (2) | `States` |
| `usfGeometry` (4) | Bounds and visible bounds |
| `usfText` (8) | `Caption`, `Hint` |
| `usfSubtree` (16) | `SubtreeRevision`. The provider counts it only for a subtree it can compare at once; for a larger one the bit is not set in `Fields` of the snapshot |

`UiElementSnapshotHelper.AllFields` — every group but `usfSubtree` — is the default of the helpers. The generation and the revisions are read always.

### UiElementSnapshot

| Property | Type | Description |
|---|---|---|
| `Handle` | `string` | Handle of the element |
| `Reason` | `TCamApiUiResult` | `uresOk`, or why there is no snapshot: `uresStaleElement`, `uresNotFound`, `uresBusy` |
| `Fields` | `TCamApiUiSnapshotField` | Groups filled |
| `Generation` | `long` | Generation of the element: a new one means another element at the same place |
| `PropertiesRevision` | `long` | Revision of the properties and of the states other than the geometry |
| `ChildrenRevision` | `long` | Revision of the set of the children shown |
| `CollectionRevision` | `long` | Revision of the logical collection of a container; `0` when it has none |
| `GeometryRevision` | `long` | Revision of the bounds, showing and being on the screen |
| `SubtreeRevision` | `long` | Revision of the whole subtree; `0` when `usfSubtree` was not asked or the subtree is too large |
| `Role` | `TCamApiUiRole` | Role |
| `AutomationId` | `string` | Id |
| `Path` | `string` | Ids of the element and its ancestors joined by `/` |
| `Capabilities` | `TCamApiUiCapability` | Bits of what the element can do |
| `States` | `TCamApiUiStateFlag` | Bits of its state |
| `Bounds` | `UiRect?` | The whole element on the screen; `null` when it is not shown |
| `VisibleBounds` | `UiRect?` | The part not cut off by the scrolled areas and containers of its window; `null` when nothing is left |
| `Caption` | `string` | Text the element shows |
| `Hint` | `string` | Hint of the element |
| `Has(state)` | `bool` | The element has the state bit |
| `Can(capability)` | `bool` | The element has the capability bit |

`UiRect` (`Left`, `Top`, `Width`, `Height`) is in physical pixels of the virtual desktop.

- **Revisions are compared only for equality.** Keep the revision you read; a different value means the group changed. Do not compare them by size.
- **`Generation`** tells another element at the same place from the one you read.
- **Batch reads.** `GetSnapshots(handles, fields)` reads up to `MaxBatchSize` elements at one moment. With fields `0` it reads only the generations and revisions — a cheap way to see which elements changed.

```csharp
// knownRevisions: Dictionary<string, long> of the PropertiesRevision read earlier, by handle
var snapshots = automationCom.GetSnapshots(knownRevisions.Keys, (TCamApiUiSnapshotField)0);
foreach (var snapshot in snapshots)
{
    if (snapshot.Reason != TCamApiUiResult.uresOk)
        output.WriteLine($"{snapshot.Handle}: {snapshot.Reason}");     // gone: find it again
    else if (snapshot.PropertiesRevision != knownRevisions[snapshot.Handle])
        output.WriteLine($"{snapshot.Handle} changed");
}
```

> **Direct access (IDL):** `ICamApiUiElementSnapshot`: `Handle`, `Reason`, `Fields`, `Generation`, `PropertiesRevision`, `ChildrenRevision`, `CollectionRevision`, `GeometryRevision`, `SubtreeRevision`, `Role`, `AutomationId`, `Path`, `Capabilities`, `States`, `HasBounds`, `BoundsLeft`, `BoundsTop`, `BoundsWidth`, `BoundsHeight`, `HasVisibleBounds`, `VisibleLeft`, `VisibleTop`, `VisibleWidth`, `VisibleHeight`, `Caption`, `Hint`. Helper: `snapshotCom.Read()` (`UiElementSnapshotHelper`).

---

## 5. Collections in portions

Children (`GetChildren`), selected elements (`GetSelection`) and the items of a container (`GetItems`) are read in portions of `ICamApiUiSnapshotList`:

| `UiSnapshotPage` | `ICamApiUiSnapshotList` | Description |
|---|---|---|
| `Items` | `Count`, `Item[Index]` | Snapshots of the portion |
| `NextToken` | `NextToken` | Token of the next portion; empty when there is none, and for a batch |
| `ContainerRevision` | `ContainerRevision` | Revision of the collection the portion was read from; a token of another revision is stale |
| `TotalCount` | `TotalCount` | Number of the elements of the whole collection; `-1` when unknown |

- Pass `""` for the first portion, then the `NextToken` of the previous one.
- `limit` `0` takes the default size; more than `MaxBatchSize` is cut.
- When the collection changed since the token was issued, the call gives `uresStaleToken`: read it from the start.
- The `GetAll*` helpers (`GetAllChildren`, `GetAllSelection`, `GetAllItems`) read every portion and start again on `uresStaleToken`, up to `UiSnapshotListHelper.MaxReadAttempts` (3) times; any other refusal throws. `UiSnapshotListHelper.ReadAll(tryReadPage)` does the same for your own `UiTryReadPage` delegate.

```csharp
var token = "";
do
{
    // containerCom: ComWrapper<ICamApiUiElement> of a list with ucItemContainer
    var page = containerCom.TryGetItems(token, 0,
        TCamApiUiSnapshotField.usfIdentity | TCamApiUiSnapshotField.usfText, out var reason, out var description);
    if (page == null)
        throw new Exception($"{reason}: {description}");   // uresStaleToken: start again with ""
    foreach (var item in page.Items)
        output.WriteLine($"{item.AutomationId} \"{item.Caption}\"");
    token = page.NextToken;
} while (token != "");
```

---

## 6. Patterns — what an element can do

Each capability bit has a pattern interface; the element object gives it through `QueryInterface`. The helpers below take the element wrapper and query the pattern for you.

- The plain form throws `InvalidCastException` when the element object has no such pattern, before any call, and `Exception` with the text of the provider when the provider refuses.
- A `Try*` form answers `uresUnsupported` without a call and without an exception when the object has no such pattern.
- An action returns `ComWrapper<ICamApiUiOperation>` ([§7](#7-operations)). The provider may refuse it at once — the reason of the call — or the operation may end later as `uosFailed` with its own `Reason`.

| Pattern interface | Bit | For | Helper methods |
|---|---|---|---|
| `ICamApiUiInvokePattern` | `ucInvoke` | A button | `InvokeElement()`, `TryInvokeElement(out reason, out description)` |
| `ICamApiUiSelectionItemPattern` | `ucSelectionItem` | A tab, a row: an element selected in its container | `Select()`, `TrySelect(out reason, out description)`, `AddToSelection()`, `RemoveFromSelection()`, `GetSelectionContainer()` |
| `ICamApiUiSelectionPattern` | `ucSelection` | A set of tabs, an inspector: a container with selected elements | `CanSelectMultiple()`, `GetSelection(continuationToken = "", limit = 0, fields = AllFields)`, `TryGetSelection(continuationToken, limit, fields, out reason, out description)`, `GetAllSelection(fields = AllFields)` |
| `ICamApiUiExpandCollapsePattern` | `ucExpandCollapse` | A row with children, a button with a drop-down menu | `GetExpandState()`, `Expand()`, `Collapse()` |
| `ICamApiUiTogglePattern` | `ucToggle` | A check box | `GetToggleState()`, `Toggle()` |
| `ICamApiUiValuePattern` | `ucValue` | An element with a value the user enters as text | `GetValue()`, `SetValue(value)` |
| `ICamApiUiFocusPattern` | `ucFocus` | An element that takes the input focus | `SetFocus()` |
| `ICamApiUiScrollPattern` | `ucScroll` | An element whose content scrolls | `GetHorizontalScrollPercent()`, `GetVerticalScrollPercent()`, `GetHorizontalViewSize()`, `GetVerticalViewSize()`, `SetScrollPercent(horizontal, vertical)` |
| `ICamApiUiItemContainerPattern` | `ucItemContainer` | A container whose items exist whether shown or not | `FindItemByKey(key)`, `TryFindItemByKey(key, out reason, out description)`, `FindAllItemsByKey(key, limit, fields = AllFields)`, `TryFindAllItemsByKey(key, limit, fields, out reason, out description)`, `GetItems(continuationToken = "", limit = 0, fields = AllFields)`, `TryGetItems(continuationToken, limit, fields, out reason, out description)`, `GetAllItems(fields = AllFields)` |
| `ICamApiUiVirtualizedItemPattern` | `ucVirtualizedItem` | An item of a container that shows only some of its items | `Realize()` |

The click helper is `InvokeElement`, not `Invoke`: `Invoke` is the method of `ComWrapper` that runs a raw call.

### What each action does

| IDL method | Behaviour |
|---|---|
| `Invoke` | Clicks the element as the user does; fails when the element is not on the screen or is disabled |
| `Select` | Selects the element alone, as a click does; `uresRejected` when the application refuses, for example a tab it does not let switch to |
| `AddToSelection` / `RemoveFromSelection` | Add the element to / remove it from the selection of a container that selects several |
| `GetSelectionContainer` | The container whose selection the element belongs to |
| `CanSelectMultiple` | The container lets several of its elements be selected at once |
| `Expand` | Shows the children: a row expands, a button opens its menu, which leaving it with the mouse does not close. `uresRejected` when the row stays collapsed or the menu is empty |
| `Collapse` | Hides the children; `uresRejected` when the row stays expanded or the menu stays open |
| `GetExpandState` | `TCamApiUiExpandState` now |
| `Toggle` | Switches the check box to the next state as a click does; the handlers of the application see the new state |
| `GetToggleState` | `TCamApiUiToggleState` now |
| `GetValue` | The value as the element shows it |
| `SetValue` | Enters the value as the user does; `uresReadOnly` when it cannot be changed |
| `SetFocus` | Moves the input focus to the element; `uresRejected` when it does not take it |
| `Get…ScrollPercent` | Position in percent; `-1` when the element does not scroll that way |
| `Get…ViewSize` | Size of the visible part in percent of the whole; `-1` when it does not scroll that way |
| `SetScrollPercent` | Scrolls to the position in percent, 0..100; `-1` leaves the axis as it is |
| `FindItemByKey` | Item with the key (its `AutomationId`), shown or not; `uresAmbiguous` when there are several |
| `FindAllItemsByKey` | The items `FindItemByKey` refuses as `uresAmbiguous`, as `FindAllDescendants` lists them; `uresUnsupported` when the matches of the key cannot be listed |
| `GetItems` | A portion of the items, shown or not |
| `Realize` | Makes the item a shown element |

### Children and items

`GetChildren` lists the elements **shown now**. A container with `ucItemContainer` also has a logical collection (`GetItems`, `FindItemByKey`) with items that are not shown. Such an item is not realized: `ustRealized` is not set, and an action on it gives `uresNotRealized` — realize it first.

```csharp
using var itemCom = containerCom.FindItemByKey(key);
var item = itemCom.GetSnapshot(TCamApiUiSnapshotField.usfIdentity | TCamApiUiSnapshotField.usfState);
if (!item.Has(TCamApiUiStateFlag.ustRealized) && item.Can(TCamApiUiCapability.ucVirtualizedItem))
{
    using var realizeCom = itemCom.Realize();
    realizeCom.WaitForCompletion(TimeSpan.FromSeconds(5), pump);
}
using var showCom = itemCom.BringIntoView();
showCom.WaitForCompletion(TimeSpan.FromSeconds(5), pump);
```

`pump` is explained in [§7](#7-operations).

> **Direct access (IDL):** each pattern method takes `out Reason, out ResultStatus`; actions return `ICamApiUiOperation`. Raw call: `using var patternCom = elementCom.AsInstanceOfOrThrow<ICamApiUiTogglePattern>(); patternCom.Invoke(p => (p.GetToggleState(out _, out var status), status));`

---

## 7. Operations

An action is deferred to the main thread: it runs after the messages already queued, in a modal loop too. The call returns an `ICamApiUiOperation` at once; the provider remembers how it ended after you release it.

| Helper method | Returns | Description |
|---|---|---|
| `Id()` | `string` | Id of the operation, for `WatchOperation` |
| `State()` | `TCamApiUiOperationState` | State now |
| `Reason()` | `TCamApiUiResult` | Why the operation failed or was cancelled; `uresOk` otherwise |
| `Description()` | `string` | Text of the reason |
| `IsFinished()` | `bool` | `uosCompleted`, `uosFailed` or `uosCancelled` |
| `Cancel()` | `void` | Cancel the operation that has not started yet; throws when it has (`uresInvalidArgument`) |
| `WaitForCompletion(timeout, pump = null)` | `TCamApiUiOperationState` | Check the state again and again until the operation finishes or the time runs out. Returns the final state, or `uosPending` / `uosRunning` when the time ran out |

**Waiting on the main thread.** The action runs on the main thread of ENCY. Code that waits for it on that thread — an extension entry point, a handler called on the main thread — passes `pump`, for example `() => mainFormCom.ProcessMessages()`; else the operation never starts. A background thread passes no pump.

```csharp
using var buttonCom = automationCom.FindElement(buttonId);
using var operationCom = buttonCom.InvokeElement();
var state = operationCom.WaitForCompletion(TimeSpan.FromSeconds(10), () => mainFormCom.ProcessMessages());
switch (state)
{
    case TCamApiUiOperationState.uosCompleted:
        break;
    case TCamApiUiOperationState.uosFailed:
    case TCamApiUiOperationState.uosCancelled:
        output.WriteLine($"{operationCom.Reason()}: {operationCom.Description()}");
        break;
    default:
        output.WriteLine("Still pending or running: the outcome is unknown, do not press again");
        break;
}
```

To be told instead of waiting, watch the operation ([§8](#8-watches-and-events)).

> **Direct access (IDL):** `ICamApiUiOperation`: properties `Id`, `State`, `Reason`, `Description`; `Cancel(out Reason, out ResultStatus)` — `Reason` is `uresInvalidArgument` when the operation has started already.

---

## 8. Watches and events

Register one handler under your ident, then watch elements and operations with that ident.

| Helper method | Description |
|---|---|
| `RegisterHandler(handlerIdent, handler)` | Register a `UiAutomationEventHandler` for every event it implements. An ident registered already is refused (throws) and its registration stays: to change the handler, unregister it first |
| `UnregisterHandler(handlerIdent)` | Unregister the handler; its watches go with it. Off the main thread the call returns at once and an event may still come until the handler is dropped there; a registration of the same ident made after the call stays |
| `TryUnregisterHandler(handlerIdent)` | The same; `false` when the provider refuses. Off the main thread the provider does not refuse it |
| `WatchElement(handlerIdent, handle, scope = uwsElement)` | Tell the handler when the element changes in the scope. While anything is watched, the provider compares every 100 ms |
| `TryWatchElement(handlerIdent, handle, scope, out reason, out description)` | The same; `false` and `uresUnsupported` for `uwsChildren` or `uwsSubtree` too large to compare |
| `UnwatchElement(handlerIdent, handle)` | Stop telling the handler about the element; `uresNotFound` when the handler does not watch it |
| `WatchOperation(handlerIdent, operationId)` | Tell the handler when the operation finishes; at once when it has finished already. `uresNotFound` when the provider no longer remembers the operation |

### Scope — TCamApiUiWatchScope

| Value | Follows |
|---|---|
| `uwsElement` (0) | The element itself and the set of its children |
| `uwsChildren` (1) | The element and the data of its direct children; refused for too many children to compare |
| `uwsSubtree` (2) | The element and all elements below it; refused for a subtree too large to compare |

### UiAutomationEventHandler

| Member | Description |
|---|---|
| `UiAutomationEventHandler(async = true)` | By default the callbacks fire asynchronously on a background thread. `async: false` calls them on the main thread of ENCY, where they must not wait |
| `ElementChanged` | `Action<string, TCamApiUiChange, long>`: handle, bits of what changed, the subtree revision (for `uwsSubtree`, `0` otherwise). The element changed since the last read or event: read it again |
| `OperationCompleted` | `Action<string, TCamApiUiOperationState, TCamApiUiResult, string>`: operation id, `uosCompleted` / `uosFailed` / `uosCancelled`, reason, its text |
| `ProviderLinksChanged` | `Action<long>`: the new revision of the list of embedded providers ([§9](#9-embedded-providers)); no watch is needed for it |

`TCamApiUiChange` bits: `ucgProperties` (1) — properties or states other than the geometry; `ucgChildren` (2) — the children shown, or an element below the watched one in its scope; `ucgGeometry` (4) — bounds, visible bounds, showing or being on the screen; `ucgRemoved` (8) — the element is gone and the watch is dropped; `ucgReset` (16) — the provider cannot tell what changed in the scope: read it again; `ucgCollection` (32) — the logical collection of a container.

```csharp
const string ident = "MyExtension.UiWatch";
var handler = new UiAutomationEventHandler
{
    ElementChanged = (handle, changes, subtreeRevision) =>
    {
        if ((changes & TCamApiUiChange.ucgRemoved) != 0)
            Console.WriteLine($"{handle} is gone");
        else
            Console.WriteLine($"{handle} changed: {changes}");
    },
    OperationCompleted = (operationId, state, reason, description) =>
        Console.WriteLine($"{operationId}: {state} {reason} {description}")
};
automationCom.RegisterHandler(ident, handler);
automationCom.WatchElement(ident, panelHandle, TCamApiUiWatchScope.uwsChildren);
automationCom.WatchOperation(ident, operationCom.Id());
// ...
automationCom.UnregisterHandler(ident);   // drops its watches too
```

> **Direct access (IDL):** `RegisterHandler(HandlerIdent, Handler: ICamApiEventHandler, Events: IListString, out ResultStatus)` — `Events` are names of events, empty for all the handler implements (the helper passes an empty list); `UnregisterHandler(HandlerIdent, out ResultStatus)`; `WatchElement(HandlerIdent, Handle, Scope, out Reason, out ResultStatus)`; `UnwatchElement(HandlerIdent, Handle, out Reason, out ResultStatus)`; `WatchOperation(HandlerIdent, OperationId, out Reason, out ResultStatus)`. Handler interfaces: `ICamApiHandlerUiElementChanged.UiElementChanged(HandlerIdent, Handle, Changes, SubtreeRevision)`, `ICamApiHandlerUiOperationCompleted.UiOperationCompleted(HandlerIdent, OperationId, State, Reason, Description)`, `ICamApiHandlerUiProviderLinksChanged.UiProviderLinksChanged(HandlerIdent, Revision)`.

---

## 9. Embedded providers

The tree of a provider may go on in another provider, for example the page of a tab of the shell (`urEmbeddedSurface`). `GetProviderLinks()` lists such providers with the revision of the list; a handler with `ProviderLinksChanged` is told a new revision.

| `UiProviderLink` | Description |
|---|---|
| `ProviderId` | Id of the session of the embedded provider |
| `Kind` | `TCamApiUiProviderKind` of the embedded provider |
| `ProcessId` | Its process |
| `ContractVersion` | Version of the contract it follows |
| `HostHandle` | Handle of the element of this provider the embedded one is shown in |
| `IsActive` | The embedded provider is the one shown now |

An embedded provider runs in its own process; reach its tree over IPC — see [`../ipc/ui-automation.md`](../ipc/ui-automation.md#3-providers-of-the-prime-the-cam-tabs-and-the-start-page).

> **Direct access (IDL):** `ICamApiUiProviderLinkList` (`Count`, `Item[Index]`, `Revision`) of `ICamApiUiProviderLink` (`ProviderId`, `Kind`, `ProcessId`, `ContractVersion`, `HostHandle`, `IsActive`). Helper: `listCom.Read()` (`UiProviderLinkListHelper`).

---

## 10. Enum reference

The numeric values are fixed. A new role may be appended; read an unknown one as `urCustom`.

### TCamApiUiRole

| Value | Name | Meaning |
|---|---|---|
| 0 | `urUnknown` | Root of the tree, or an element of no known kind |
| 1 | `urWindow` | Top window of the application |
| 2 | `urDialog` | Modal window |
| 3 | `urPanel` | Container of other elements |
| 4 | `urGroup` | Container with a frame and a caption |
| 5 | `urToolBar` | Bar of buttons |
| 6 | `urEmbeddedSurface` | Area another provider draws in, for example the page of a tab of the shell |
| 7 | `urTabControl` | Set of tabs |
| 8 | `urTabItem` | Tab of a set of tabs |
| 9 | `urMenu` | Menu |
| 10 | `urMenuItem` | Item of a menu |
| 11 | `urTree` | Tree, an inspector of parameters too |
| 12 | `urTreeItem` | Row of a tree or of an inspector |
| 13 | `urList` | List |
| 14 | `urListItem` | Item of a list |
| 15 | `urGrid` | Table |
| 16 | `urRow` | Row of a table |
| 17 | `urCell` | Cell of a table |
| 18 | `urColumnHeader` | Header of a column of a table |
| 19 | `urButton` | Button |
| 20 | `urToggleButton` | Button that stays pressed |
| 21 | `urCheckBox` | Check box |
| 22 | `urRadioButton` | Radio button |
| 23 | `urEdit` | Field for text |
| 24 | `urComboBox` | Drop-down list |
| 25 | `urSlider` | Slider |
| 26 | `urSpinEdit` | Field for a number with arrows |
| 27 | `urText` | Text the user reads |
| 28 | `urImage` | Picture |
| 29 | `urProgress` | Indicator of progress |
| 30 | `urViewport` | 3D view |
| 31 | `urCustom` | Element of a kind the contract does not name |

### TCamApiUiResult

| Value | Name | Meaning |
|---|---|---|
| 0 | `uresOk` | Done |
| 1 | `uresNotFound` | The element is not there now |
| 2 | `uresAmbiguous` | Several elements fit; the text lists their paths for a human, the `FindAll*` methods list the elements |
| 3 | `uresStaleElement` | The handle is of another session or generation, or was forgotten: find the element again |
| 4 | `uresNotRealized` | The item of a virtualized container is not shown: realize it first |
| 5 | `uresNotVisible` | The element is not shown or not on the screen |
| 6 | `uresDisabled` | The element or one of its containers is disabled |
| 7 | `uresReadOnly` | The value of the element cannot be changed |
| 8 | `uresBlockedByModal` | A modal window blocks the window of the element |
| 9 | `uresUnsupported` | The element cannot do it, or the provider cannot count it |
| 10 | `uresBusy` | The application rebuilds the element, is busy with an action of its own, or its main thread does not take the call within its wait. Nothing was done: try again later |
| 11 | `uresTimeout` | Reserved; a call with no answer within the call deadline ends with `uresProviderUnavailable` |
| 12 | `uresCancelled` | The operation was cancelled |
| 13 | `uresProviderUnavailable` | Set by the IPC client: the provider is closed, stopping or late. The outcome of an action is unknown: do not repeat a non-idempotent one |
| 14 | `uresInvalidArgument` | An argument is wrong; the text tells which |
| 15 | `uresRejected` | The application refused the action, for example a tab it does not let switch to |
| 16 | `uresStaleToken` | The collection changed since the token was issued: read it from the start |

### TCamApiUiStateFlag

| Bit | Name | Meaning |
|---|---|---|
| 1 | `ustRealized` | The element exists as a shown element, not only as an item of a virtualized container |
| 2 | `ustShowing` | The element, its containers and its window are shown |
| 4 | `ustInViewport` | The middle of the element is on the screen, not covered by another element of its window |
| 8 | `ustEnabled` | The element and all its containers are enabled |
| 16 | `ustBlockedByModal` | A modal window blocks the window of the element |
| 32 | `ustFocusable` | The element can take the input focus |
| 64 | `ustFocused` | The element has the input focus |
| 128 | `ustSelected` | The element is selected in its container |
| 256 | `ustReadOnly` | The value of the element cannot be changed |
| 512 | `ustBusy` | The application rebuilds the element now. An application busy with an action of its own does not mark its elements; it refuses the actions with `uresBusy` |
| 1024 | `ustExpanded` | The row is expanded |
| 2048 | `ustToggledOn` | The check box is on |
| 4096 | `ustToggleIndeterminate` | The check box is in the third state |

### TCamApiUiSnapshotField

See [§4](#4-snapshots): `usfIdentity` (1), `usfState` (2), `usfGeometry` (4), `usfText` (8), `usfSubtree` (16).

### TCamApiUiCapability

| Bit | Name | Pattern |
|---|---|---|
| 1 | `ucInvoke` | `ICamApiUiInvokePattern` |
| 2 | `ucSelectionItem` | `ICamApiUiSelectionItemPattern` |
| 4 | `ucSelection` | `ICamApiUiSelectionPattern` |
| 8 | `ucExpandCollapse` | `ICamApiUiExpandCollapsePattern` |
| 16 | `ucToggle` | `ICamApiUiTogglePattern` |
| 32 | `ucValue` | `ICamApiUiValuePattern` |
| 64 | `ucFocus` | `ICamApiUiFocusPattern` |
| 128 | `ucScroll` | `ICamApiUiScrollPattern` |
| 256 | `ucItemContainer` | `ICamApiUiItemContainerPattern` |
| 512 | `ucVirtualizedItem` | `ICamApiUiVirtualizedItemPattern` |

### TCamApiUiChange

See [§8](#8-watches-and-events): `ucgProperties` (1), `ucgChildren` (2), `ucgGeometry` (4), `ucgRemoved` (8), `ucgReset` (16), `ucgCollection` (32).

### TCamApiUiExpandState

| Value | Name | Meaning |
|---|---|---|
| 0 | `uexCollapsed` | The children are hidden |
| 1 | `uexExpanded` | The children are shown |
| 2 | `uexPartiallyExpanded` | Some of the children are shown |
| 3 | `uexLeaf` | The element has no children |

### TCamApiUiToggleState

| Value | Name |
|---|---|
| 0 | `utsOff` |
| 1 | `utsOn` |
| 2 | `utsIndeterminate` — the third state |

### TCamApiUiOperationState

| Value | Name | Meaning |
|---|---|---|
| 0 | `uosPending` | Waits in the queue of the main thread; can be cancelled |
| 1 | `uosRunning` | Runs on the main thread |
| 2 | `uosCompleted` | Done |
| 3 | `uosFailed` | Not done; `Reason` and `Description` tell why |
| 4 | `uosCancelled` | Cancelled before it started |

### TCamApiUiWatchScope

See [§8](#8-watches-and-events): `uwsElement` (0), `uwsChildren` (1), `uwsSubtree` (2).

### TCamApiUiProviderKind

| Value | Name | Meaning |
|---|---|---|
| 0 | `upkUnknown` | Not known |
| 1 | `upkCam` | The CAM application |
| 2 | `upkPrime` | The shell with the tabs of the CAM applications |
| 3 | `upkStartPage` | The start page |

---

## 11. Full example

A utility extension lists the windows of ENCY and presses a button found by its id. It runs on the main thread, so it pumps while it waits for the click.

```csharp
using System;
using System.IO;
using CAMAPI.Application;
using CAMAPI.DotnetHelper;
using CAMAPI.UiAutomation;

public static class UiAutomationExample
{
    public static void Run(ComWrapper<ICamApiApplication> applicationCom, string buttonId, TextWriter output)
    {
        using var mainFormCom = applicationCom.MainForm();
        using var automationCom = mainFormCom.GetUiAutomation();
        if (automationCom.IsNull)
        {
            output.WriteLine("The application has no interface automation");
            return;
        }

        using (var rootCom = automationCom.Root())
        {
            foreach (var window in rootCom.GetAllChildren())
                output.WriteLine($"{window.Role} {window.Path} \"{window.Caption}\" {window.Bounds}");
        }

        using var buttonCom = automationCom.TryFindElement(buttonId, out var reason, out var description);
        if (reason == TCamApiUiResult.uresAmbiguous)
        {
            using var searchRootCom = automationCom.Root();
            var matches = searchRootCom.FindAllDescendants(buttonId, 0, automationCom.MaxBatchSize());
            foreach (var match in matches.Items)
                output.WriteLine($"Candidate: {match.Path}");
            return;
        }
        if (reason != TCamApiUiResult.uresOk)
        {
            output.WriteLine($"{buttonId}: {reason} {description}");
            return;
        }

        using var operationCom = buttonCom.TryInvokeElement(out reason, out description);
        if (reason != TCamApiUiResult.uresOk)
        {
            output.WriteLine($"Not pressed: {reason} {description}");   // disabled, not visible, blocked...
            return;
        }

        // The click runs on the main thread of ENCY, which is this thread: pump while waiting
        var state = operationCom.WaitForCompletion(TimeSpan.FromSeconds(10), () => mainFormCom.ProcessMessages());
        if (state == TCamApiUiOperationState.uosFailed)
            output.WriteLine($"Failed: {operationCom.Reason()} {operationCom.Description()}");
        else
            output.WriteLine($"Operation {operationCom.Id()}: {state}");
    }
}
```

---

## 12. Errors

- Raw COM calls return `Reason` and `TResultStatus`; never let an exception cross back into ENCY ([error-handling.md](../general/error-handling.md)).
- A refused call sets `ResultStatus` to `rsError` with the text and gives the code in `Reason`. The plain helpers throw `Exception` with that text; a pattern helper on an element object without the pattern throws `InvalidCastException` first.
- A `Try*` helper does not throw when the provider refuses: it returns `false`, `null` or a null wrapper (`IsNull`) and gives the reason and its text in its last two `out` parameters. Dispose a returned wrapper in any case.
- `GetSnapshot` has no status: `Reason` of the snapshot tells why there is none. In a list, each item carries its own `Reason`; a stale handle in `GetSnapshots` does not fail the call.
- `uresBusy`: nothing was done; try again later. `uresStaleElement`: find the element again by id or path.

---

## 13. Pitfalls

- **Keep handles, not objects.** An element object is fixed when issued: a pattern the element gained since needs a new object — `GetElement(handle)`. Compare `Capabilities` of a fresh snapshot with what you expect.
- **Ids are not unique.** `FindElement`, `FindDescendant`, `FindElementByPath` and `FindItemByKey` refuse several matches with `uresAmbiguous`; their `FindAll*` pairs list the matches with paths.
- **Children are what is shown.** Items of a virtualized container that are not shown are not children: use `GetItems` / `FindItemByKey` and `Realize`.
- **Waiting on the main thread.** Without `pump` an operation waited for on the main thread never starts, and `WaitForCompletion` returns `uosPending` at the timeout.
- **A timed-out wait is not a failure.** `uosPending` / `uosRunning` after the timeout mean the outcome is unknown: do not repeat the action.
- **Revisions.** Compare them only for equality. `SubtreeRevision` is `0` unless `usfSubtree` was asked and the subtree was small enough.
- **Big watches are refused.** `uwsChildren` and `uwsSubtree` give `uresUnsupported` for a scope too large to compare; watch a smaller element.
- **One ident, one registration.** Registering an ident twice fails and keeps the first registration; unregister before you register again.
- **Bounds** are physical pixels of the virtual desktop, not client pixels of a window.
