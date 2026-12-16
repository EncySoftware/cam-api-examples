# UI Automation — ENCY CAM IPC

This document describes the IPC (out-of-process) variant of the UI automation API: a standalone `.exe` walks the
interface of running ENCY processes — the CAM instances, the prime that hosts their tabs and the start page — reads
snapshots of their elements, acts on them and gets events.

**Read the CAMAPI reference first:** [`../api/ui-automation.md`](../api/ui-automation.md). The tree, handles, paths,
snapshots, patterns, operations, watches and enums are the same, and so are the helper method names; this document
covers only the differences and what exists over IPC only: deadlines, several providers and reconnection.

---

## Table of Contents

1. [Overview of IPC differences](#1-overview-of-ipc-differences)
2. [Obtaining the automation](#2-obtaining-the-automation)
3. [Providers of the prime, the CAM tabs and the start page](#3-providers-of-the-prime-the-cam-tabs-and-the-start-page)
4. [Deadlines and the Try forms](#4-deadlines-and-the-try-forms)
5. [Operations](#5-operations)
6. [Events](#6-events)
7. [Direct access (IDL)](#7-direct-access-idl)
8. [Pitfalls specific to IPC](#8-pitfalls-specific-to-ipc)

---

## 1. Overview of IPC differences

| CAMAPI interface | CAMIPC interface |
|---|---|
| `ICamApiUiAutomation` | `ICamIpcUiAutomation` |
| `ICamApiUiElement` | `ICamIpcUiElement` |
| `ICamApiUiOperation` | `ICamIpcUiOperation` |
| `ICamApiUiInvokePattern` | `ICamIpcUiInvokePattern` |
| `ICamApiUiSelectionItemPattern` | `ICamIpcUiSelectionItemPattern` |
| `ICamApiUiSelectionPattern` | `ICamIpcUiSelectionPattern` |
| `ICamApiUiExpandCollapsePattern` | `ICamIpcUiExpandCollapsePattern` |
| `ICamApiUiTogglePattern` | `ICamIpcUiTogglePattern` |
| `ICamApiUiValuePattern` | `ICamIpcUiValuePattern` |
| `ICamApiUiFocusPattern` | `ICamIpcUiFocusPattern` |
| `ICamApiUiScrollPattern` | `ICamIpcUiScrollPattern` |
| `ICamApiUiItemContainerPattern` | `ICamIpcUiItemContainerPattern` |
| `ICamApiUiVirtualizedItemPattern` | `ICamIpcUiVirtualizedItemPattern` |
| `ICamApiHandlerUiElementChanged` | `ICamIpcHandlerUiElementChanged` |
| `ICamApiHandlerUiOperationCompleted` | `ICamIpcHandlerUiOperationCompleted` |
| `ICamApiHandlerUiProviderLinksChanged` | `ICamIpcHandlerUiProviderLinksChanged` |

- **Shared data interfaces.** `ICamApiUiElementSnapshot`, `ICamApiUiSnapshotList`, `ICamApiUiProviderLink` and
  `ICamApiUiProviderLinkList` have no IPC twin: the IPC methods return them as they are, and each comes in one answer —
  a snapshot, a portion, the list of a `FindAll*` search, the snapshots of `GetSnapshots`, the provider links.
- **Namespaces.** The IPC interfaces are in `CAMIPC.UiAutomation`; the enums and the shared data interfaces stay in
  `CAMAPI.UiAutomation`. The .NET readers `UiElementSnapshot`, `UiSnapshotPage`, `UiRect`, `UiProviderLink` and
  `UiElementSnapshotHelper.AllFields` are in `CAMAPI.DotnetHelper`. Import both namespaces of each pair.
- **Helpers.** `CAMIPC.DotnetHelper.UiAutomationHelper`, `UiElementHelper` and `UiOperationHelper` have the methods of
  the CAMAPI helpers with the same names and results, except for operations ([§5](#5-operations)). Most `Try*` forms
  get an overload with a deadline ([§4](#4-deadlines-and-the-try-forms)). Plain forms throw `Exception` with the text
  of the provider, as in CAMAPI.
- **TExecuteContext.** Every method that takes `out ResultStatus` in CAMAPI takes `[in, out] TExecuteContext*` instead;
  the `out Reason` stays. `ICamIpcUiElement.GetSnapshot(Fields, ref ctx)` sets `ResultStatus` to `rsError` only when
  the provider does not answer; the snapshot's `Reason` tells the rest.
- **Properties come with the object.** `ProviderId`, `Kind`, `ProcessId`, `ContractVersion`, `MaxBatchSize` of the
  automation, `Handle`, `ProviderId`, `Role`, `AutomationId` of an element and `Id` of an operation take no call.
- **Patterns come with the object.** An `ICamIpcUiElement` gives its patterns by a local `QueryInterface`, fixed when
  the provider issues the object. `elementCom.Patterns()` reads them as `TCamApiUiCapability` bits without an IPC call;
  `Capabilities` of a snapshot are those of now, and a pattern added since needs a new object through
  `GetElement(handle)`.
- **`uresProviderUnavailable`.** A call the provider does not answer — it is closed, stopping or late — gives this
  reason. The outcome of an action is unknown then: do not repeat a non-idempotent one.
- **GetInstanceId().** `ICamIpcUiAutomation`, `ICamIpcUiElement` and `ICamIpcUiOperation` add `GetInstanceId(): string`
  for IPC routing; you do not call it.
- **Threading.** Call from any thread of your application; the provider reads the interface on its own main thread.
  An operation runs on the main thread of the provider, so `WaitForCompletion` needs no pump over IPC.

---

## 2. Obtaining the automation

Each process with an interface has its own provider:

| Provider | `Kind` | Accessor | Helper |
|---|---|---|---|
| A CAM instance | `upkCam` | `ICamIpcApplicationMainForm.GetUiAutomation(ref ctx)` | `mainFormCom.GetUiAutomation()` (`ApplicationMainFormHelper`) |
| A prime | `upkPrime` | `ICamIpcPrimeViewModel.GetUiAutomation(ref ctx)` | `primeCom.GetUiAutomation()`, `primeCom.TryGetUiAutomation(out description, timeoutMs)` (`PrimeViewModelHelper`) |
| The start page | `upkStartPage` | `ICamStartPageIpcApplication.GetUiAutomation(out Reason, ref ctx)` (`CamStartPageIpc.Application`) | `startPageCom.GetUiAutomation()`, `startPageCom.TryGetUiAutomation(out reason, out description[, timeoutMs])` (`CamStartPageIpcApplicationHelper`) |

- The automation of a prime covers its windows, the project tabs strip and the buttons of its header — **without** the
  CAM and start page windows parked in it. Their trees are separate providers, listed by `GetProviderLinks`
  ([§3](#3-providers-of-the-prime-the-cam-tabs-and-the-start-page)). The prime refuses (`rsError`) while its main
  window does not exist: it is starting or closing.
- The start page answers `uresUnsupported` when it runs no automation and `uresProviderUnavailable` when it does not
  answer. Reach its application with `startPageHelperCom.GetRunningApp(processId)` (`CamStartPageHelper`).
- `ICamIpcPrimeViewModel.GetUnlinkedAppIds(ref ctx)` (helpers `GetUnlinkedAppIds()`,
  `TryGetUnlinkedAppIds(out description, timeoutMs)`) lists the process ids of the CAM the prime holds without a link:
  loading, closing or removed from the tabs while their processes run. A torn-off tab is not there.

The automation of the instance you are connected to:

```csharp
using CAMAPI.DotnetHelper;
using CAMAPI.UiAutomation;
using CAMIPC.DotnetHelper;
using CAMIPC.UiAutomation;

// appCom: ComWrapper<ICamIpcApplication>, see connection.md
using var mainFormCom = appCom.MainForm();
using var automationCom = mainFormCom.GetUiAutomation();   // ComWrapper<ICamIpcUiAutomation>

using var rootCom = automationCom.Root();
foreach (var window in rootCom.GetAllChildren())
    Console.WriteLine($"{window.Role} {window.Path} \"{window.Caption}\" {window.Bounds}");
```

The automation of a prime:

```csharp
// helperCom: ComWrapper<IIpcHelper>, see connection.md
using var primeCom = helperCom.GetPrime(primeProcessId);    // IsNull when no running prime has this id
using var primeAutomationCom = primeCom.GetUiAutomation();
```

Connecting, `IIpcHelper` and primes are covered in [connection.md](connection.md); `ICamIpcApplicationMainForm` and
`ICamIpcPrimeViewModel` in [ui.md](ui.md#icamipcapplicationmainform) and [ui.md](ui.md#icamipcprimeviewmodel).

---

## 3. Providers of the prime, the CAM tabs and the start page

`UiProviderLinkHelper` and `UiProviderSession` find the providers of all running ENCY processes and keep a connection
to one of them.

### Roots of the walk

| Helper method | Returns | Description |
|---|---|---|
| `UiProviderLinkHelper.GetRoots(helperCom)` | `IReadOnlyList<UiProviderRoot>` | Every running prime with its links, then every CAM outside prime with windows. A console CAM has no provider. A CAM is outside prime when no prime links it and no prime holds it without a link. A prime that has exited is left out, and its running CAM count as outside prime. Throws when the walk fails |
| `UiProviderLinkHelper.TryGetRoots(helperCom, out reason, out description[, timeoutMs])` | `IReadOnlyList<UiProviderRoot>?` | The same; `null` with the reason instead of throwing. A prime that is starting is waited for up to 30 s; one that is not ready by then is no root. A live prime that does not answer gives its reason (`uresBusy` when its main thread is busy), a failed call `uresProviderUnavailable`; the text names the process |

| `UiProviderRoot` | Description |
|---|---|
| `Kind` | `upkPrime` or `upkCam` |
| `ProcessId` | Process of the provider |
| `ProviderId` | Id of the session of a prime, read with its links; empty for a CAM: its id comes with the connection |
| `Links` | `IReadOnlyList<UiProviderLink>`: providers embedded into a prime; empty for a CAM |
| `LinksRevision` | Revision of the links of a prime; `0` for a CAM |
| `UnlinkedProcessIds` | Process ids of the CAM the prime holds without a link, in ascending order; such a CAM is no root. Empty for a CAM |

`UiProviderLink` (`ProviderId`, `Kind`, `ProcessId`, `ContractVersion`, `HostHandle`, `IsActive`) is described in the
[CAMAPI reference](../api/ui-automation.md#9-embedded-providers). `HostHandle` is the handle of the element of the
prime that shows the embedded provider; `IsActive` marks the one shown now.

### Connecting straight to a provider

A connection reaches the provider through its own process, not through its parent, and checks its `ProviderId`: the
id is new on each start of a process, so another id on the same process id means another process.

| Helper method | Returns | Description |
|---|---|---|
| `root.Connect(helperCom, knownProviderId = "")` | `ComWrapper<ICamIpcUiAutomation>` | Automation of a root: a prime through `IIpcHelper.GetPrime`, a CAM through `IIpcHelper.GetRunningCamApp`. A CAM root has no `ProviderId`: it is checked against `knownProviderId`, the one of your first connection |
| `root.TryConnect(helperCom, knownProviderId, out reason, out description[, timeoutMs])` | `ComWrapper<ICamIpcUiAutomation>?` | The same; `null` with `uresStaleElement` (another `ProviderId`), `uresUnsupported` (another kind) or `uresProviderUnavailable` (no such process, or it does not answer) |
| `link.Connect(helperCom, knownProviderId = "")` | `ComWrapper<ICamIpcUiAutomation>` | Automation of the CAM of a link. A start page link throws: it is reached only with the start page helper |
| `link.TryConnect(helperCom, knownProviderId, out reason, out description[, timeoutMs])` | `ComWrapper<ICamIpcUiAutomation>?` | The same; `null` with the reasons above |
| `link.Connect(helperCom, startPageHelperCom, knownProviderId = "")` | `ComWrapper<ICamIpcUiAutomation>` | Automation of the CAM or the start page of a link |
| `link.TryConnect(helperCom, startPageHelperCom, knownProviderId, out reason, out description[, timeoutMs])` | `ComWrapper<ICamIpcUiAutomation>?` | The same; `uresUnsupported` for a start page without automation |

`startPageHelperCom` is a `ComWrapper<ICamStartPageIpcHelper>` of `CamStartPageIpc.HelperClient.dll`.

```csharp
using System.Linq;
using CAMAPI.DotnetHelper;
using CAMAPI.UiAutomation;
using CAMIPC.DotnetHelper;

// helperCom: ComWrapper<IIpcHelper>
var roots = UiProviderLinkHelper.GetRoots(helperCom);
foreach (var root in roots)
{
    Console.WriteLine($"{root.Kind} {root.ProcessId} {root.ProviderId}");
    foreach (var link in root.Links)
        Console.WriteLine($"  {link.Kind} {link.ProcessId} active={link.IsActive} host={link.HostHandle}");
}

var prime = roots.First(r => r.Kind == TCamApiUiProviderKind.upkPrime);
var camLink = prime.Links.First(l => l.Kind == TCamApiUiProviderKind.upkCam && l.IsActive);
using var camAutomationCom = camLink.Connect(helperCom);     // the CAM shown in the prime now
```

### UiProviderSession — a provider kept up through its parent

A session holds the connection to a provider embedded into a parent (a CAM or a start page in a prime). It watches the
links of the parent from before it reads them, so no change between the read and the watch is lost. When a call gives
`uresProviderUnavailable`, `TryReconnect` reads the links again and connects to the provider with the same
`ProviderId` only.

| Member | Description |
|---|---|
| `UiProviderSession.Open(helperCom, parentCom, kind, processId, linksChanged = null)` | Open the session with the provider of the kind in the process, linked by the parent. Throws when the parent does not link it or it does not answer, and for a start page |
| `UiProviderSession.Open(helperCom, startPageHelperCom, parentCom, kind, processId, linksChanged = null)` | The same; a start page is reached through the start page helper |
| `UiProviderSession.TryOpen(helperCom, [startPageHelperCom,] parentCom, kind, processId, linksChanged, knownProviderId, out reason, out description, timeoutMs)` | The same, each IPC call of the session within the deadline — `Dispose` included; `null` with the reason instead of throwing. `knownProviderId` empty takes the one in the link now; another `ProviderId` is `uresStaleElement` |
| `Kind`, `ProcessId` | The provider the session is for |
| `ProviderId` | The `knownProviderId`, or the one remembered at the first connection |
| `LinksRevision` | Revision of the links of the parent read last |
| `Automation` | `ComWrapper<ICamIpcUiAutomation>` of the provider now. A reconnection gives a new one and disposes the former |
| `TryReconnect(out reason, out description)` | Read the links of the parent and connect again, after `uresProviderUnavailable` or when the links changed. `false` with `uresNotFound` (the parent links the provider no more: closed, detached), `uresStaleElement` (another `ProviderId`: another process got the process id), `uresProviderUnavailable` (the parent or the provider does not answer) or `uresUnsupported` (the start page of the link runs no automation); the former connection stays then |
| `Dispose()` | Stop watching the links of the parent and drop the connection; an exception of the unregistration does not leave it |

- `linksChanged` is told a new revision of the links of the parent on a thread of the listener, from before the links
  are read. It must not call the providers.
- The caller keeps `parentCom` (and `startPageHelperCom`) alive longer than the session; dispose the session first.
  Call a session from one thread.

```csharp
using var primeAutomationCom = prime.Connect(helperCom);
using var session = UiProviderSession.Open(helperCom, primeAutomationCom, TCamApiUiProviderKind.upkCam,
    camLink.ProcessId);

var root = session.Automation.TryGetRoot(out var reason, out var description, 5000);
if (reason == TCamApiUiResult.uresProviderUnavailable)
{
    root.Dispose();
    if (!session.TryReconnect(out reason, out description))
        throw new Exception($"The CAM is gone: {reason} {description}");
    root = session.Automation.TryGetRoot(out reason, out description, 5000);
}
using (root)
{
    if (reason != TCamApiUiResult.uresOk)
        throw new Exception($"{reason} {description}");
    foreach (var window in root.GetAllChildren())
        Console.WriteLine($"{window.Role} {window.Path}");
}
```

Do not put `session.Automation` in a `using`: the session owns it and replaces it on reconnection.

---

## 4. Deadlines and the Try forms

A `Try*` method of the IPC helpers does not throw when the provider refuses **or does not answer**: it gives the reason
and its text in its `out` parameters, `uresProviderUnavailable` for a failed call without a reason of its own. A `Try*`
method whose last parameter is `timeoutMs` limits each of its IPC calls by this deadline, in ms: `0` — no limit; a
negative value throws `ArgumentOutOfRangeException` before any call. The forms without it pass `0`.

### Forms the CAMAPI helpers do not have

| Helper | Methods |
|---|---|
| `UiAutomationHelper` | `TryGetSnapshots(handles, fields, out reason, out description, timeoutMs)`, `TryGetProviderLinks(out reason, out description[, timeoutMs])`, `TryRegisterHandler(handlerIdent, handler, listener, out description, timeoutMs)`, `TryUnregisterHandler(handlerIdent, out description, timeoutMs)`, `TryUnwatchElement(handlerIdent, handle, out reason, out description, timeoutMs)`, `TryWatchOperation(handlerIdent, operationId, out reason, out description, timeoutMs)` |
| `UiElementHelper` | `Patterns()` → `TCamApiUiCapability`, read locally. Each with `out reason, out description, timeoutMs` as its last parameters: `TryGetParent`, `TryBringIntoView`, `TryAddToSelection`, `TryRemoveFromSelection`, `TryCanSelectMultiple` (→ `bool?`), `TryGetExpandState` (→ `TCamApiUiExpandState?`), `TryExpand`, `TryCollapse`, `TryGetToggleState` (→ `TCamApiUiToggleState?`), `TryGetValue` (→ `string?`), `TrySetValue(value, …)`, `TrySetFocus`, `TryGetScroll`, `TrySetScrollPercent(horizontal, vertical, …)`, `TryRealize` |
| `UiOperationHelper` | `GetState()`, `TryGetState(out reason, out description, timeoutMs)`, `TryCancel(out reason, out description, timeoutMs)` |

### Forms that take timeoutMs only

`TryGetRoot(out reason, out description, timeoutMs)`, `TryFindAllByPath(path, limit, fields, out reason, out description, timeoutMs)`,
`TryFindAllDescendants(automationId, maxDepth, limit, fields, out reason, out description, timeoutMs)` and
`TryFindAllItemsByKey(key, limit, fields, out reason, out description, timeoutMs)` have no overload without the
deadline: pass `0` for no limit.

### Forms with and without the deadline

`TryGetElement`, `TryFindElementByPath`, `TryFindElement`, `TryWatchElement` (automation); `TryGetSnapshot`,
`TryGetChildren`, `TryFindDescendant`, `TryInvokeElement`, `TrySelect`, `TryGetSelection`, `TryToggle`,
`TryFindItemByKey`, `TryGetItems` (element). `TryFindElement(automationId, out reason, out description, timeoutMs)`
reads the root and searches, each within the deadline.

### Rules

- **Actions after `uresProviderUnavailable`.** The outcome is unknown: the provider may still carry the action out. Do
  not repeat a non-idempotent action; read the state instead.
- **`TryGetScroll(out reason, out description, timeoutMs)`** returns
  `(HorizontalScrollPercent, VerticalScrollPercent, HorizontalViewSize, VerticalViewSize)?`. It makes four IPC calls:
  it lasts up to four deadlines, and the values may come from different moments.
- **`TryRegisterHandler`** returns `false` and the text when the ident is registered already or waits for the answer of
  CAM, or the provider is stopping, closed or late; it gives no reason code. After `false` the outcome may be unknown —
  the provider may still take the registration later — so unregister the ident then. Use an ident of your own that is
  unique, for example with a `Guid` inside: a refusal does not tell an ident held by another caller from an unknown
  outcome.
- **`TryWatchOperation`** returns `false` with `uresInvalidArgument` when the provider has no handler with the ident,
  `uresNotFound` when it has no such operation, `uresProviderUnavailable` when it does not answer. After
  `uresProviderUnavailable` the provider may still take the watch; `TryUnregisterHandler` of the ident drops it with
  the other watches.
- **`TryUnregisterHandler`** returns `false` when the provider refuses or is gone.

```csharp
using var buttonCom = automationCom.TryFindElement(buttonId, out var reason, out var description, 3000);
if (reason != TCamApiUiResult.uresOk)
    return;                                                   // uresNotFound, uresAmbiguous, uresBusy, ...
using var operationCom = buttonCom.TryInvokeElement(out reason, out description, 3000);
if (reason == TCamApiUiResult.uresProviderUnavailable)
    Console.WriteLine("No answer: the click may still happen, do not press again");
```

---

## 5. Operations

`ICamIpcUiOperation` has no `State`, `Reason` and `Description` properties: `GetState` reads all three in one call. The
provider carries the operation out whether your process holds the object or not.

| Helper method | Returns | Description |
|---|---|---|
| `Id()` | `string` | Id of the operation, for `WatchOperation`; known without a call |
| `GetState()` | `(TCamApiUiOperationState State, TCamApiUiResult Reason, string Description)` | State now with the reason and its text of a failed or cancelled operation. Throws when the provider no longer remembers the operation or does not answer |
| `TryGetState(out reason, out description, timeoutMs)` | the same tuple, nullable | `null` with `uresNotFound` (forgotten) or `uresProviderUnavailable` |
| `State()` | `TCamApiUiOperationState` | `GetState().State` |
| `IsFinished()` | `bool` | `uosCompleted`, `uosFailed` or `uosCancelled` |
| `Cancel()` | `void` | Cancel the operation that has not started yet; throws when it has |
| `TryCancel(out reason, out description, timeoutMs)` | `bool` | The same; `false` with the reason of the provider (the operation has started, for example), `uresNotFound` or `uresProviderUnavailable`. After `uresProviderUnavailable` the operation may be cancelled: `TryGetState` tells |
| `WaitForCompletion(timeout)` | `TCamApiUiOperationState` | Ask the state every 100 ms until the operation finishes or the time runs out. No `pump` parameter: the operation runs on the main thread of the provider |

### UiOperationWaiter — wait for the event instead of polling

`UiOperationWaiter` registers one handler on the automation and watches each operation it waits for. Several threads
may wait for one operation.

| Member | Description |
|---|---|
| `new UiOperationWaiter(automationCom, listener = null)` | Register the handler; `null` takes the default listener of the application |
| `Wait(operationCom, timeout)` | Wait for the end of the operation. Returns the final state, or the state now when the time ran out: the outcome is unknown then, do not repeat the action |
| `Dispose()` | Unregister the handler. A provider that is gone by then is not an error, and an exception of the unregistration does not leave `Dispose` |

```csharp
using var waiter = new UiOperationWaiter(automationCom);
using var buttonCom = automationCom.FindElement(buttonId);
using var operationCom = buttonCom.InvokeElement();
var state = waiter.Wait(operationCom, TimeSpan.FromSeconds(10));
if (state != TCamApiUiOperationState.uosCompleted)
{
    var (_, reason, description) = operationCom.GetState();
    Console.WriteLine($"{state}: {reason} {description}");
}
```

---

## 6. Events

| Helper method | Description |
|---|---|
| `RegisterHandler(handlerIdent, handler, listener = null)` | Register a `UiAutomationIpcEventHandler` for the events of the `ICamIpcHandlerUi*` interfaces it implements; `null` takes the default listener of the application. Throws when the ident is registered already — unregister it first to change the handler — and while an earlier registration of the ident waits for the answer of CAM |
| `UnregisterHandler(handlerIdent)` | Unregister the handler; the provider drops its watches |
| `WatchElement`, `UnwatchElement`, `WatchOperation` | As in CAMAPI; the ident is one registered by `RegisterHandler` of this object |

`UiAutomationIpcEventHandler` has the callbacks of the CAMAPI handler — `ElementChanged`, `OperationCompleted`,
`ProviderLinksChanged` — and no constructor parameter. The callbacks fire on a thread of the listener; the provider
does not wait for them (`GetTimeOut` returns `-1`).

```csharp
var ident = "MyClient.UiWatch." + Guid.NewGuid().ToString("N");
var handler = new UiAutomationIpcEventHandler
{
    ElementChanged = (handle, changes, subtreeRevision) =>
        Console.WriteLine($"{handle}: {changes}"),
    ProviderLinksChanged = revision =>
        Console.WriteLine($"Links changed, revision {revision}")
};
automationCom.RegisterHandler(ident, handler);
automationCom.WatchElement(ident, panelHandle, TCamApiUiWatchScope.uwsChildren);
// ...
automationCom.UnregisterHandler(ident);
```

Unregister every handler before `IIpcHelper.Shutdown` ([connection.md](connection.md#step-3-the-camhelper-wrapper-class)).

---

## 7. Direct access (IDL)

The raw calls take `ref TExecuteContext` (`CAMIPC.ExecuteContext`) in place of `out TResultStatus`; check both
`Reason` and `ResultStatus` after each call. A failed call with `Reason` left at `uresOk` means the provider did not
answer — the helpers report it as `uresProviderUnavailable`.

```csharp
using CAMAPI.ResultStatus;
using CAMIPC.ExecuteContext;

var executeContext = new TExecuteContext();
executeContext.ExecuteSettings.Timeout = 5000;                // ms; the helpers pass 0 for no limit
var reason = TCamApiUiResult.uresOk;
using var elementCom = automationCom.InvokeAndWrap(a => a.FindElementByPath(path, out reason, ref executeContext));
if (reason == TCamApiUiResult.uresOk && executeContext.ResultStatus.Code == TResultStatusCode.rsError)
    reason = TCamApiUiResult.uresProviderUnavailable;
```

| Interface | Members |
|---|---|
| `ICamIpcUiAutomation` | `ProviderId`, `Kind`, `ProcessId`, `ContractVersion`, `MaxBatchSize`; `GetRoot(out Reason, ref ctx)`, `GetElement(Handle, out Reason, ref ctx)`, `FindElementByPath(Path, out Reason, ref ctx)`, `FindAllByPath(Path, Limit, Fields, out Reason, ref ctx)`, `GetSnapshots(Handles, Fields, out Reason, ref ctx)`, `GetProviderLinks(out Reason, ref ctx)`, `WatchElement(HandlerIdent, Handle, Scope, out Reason, ref ctx)`, `UnwatchElement(HandlerIdent, Handle, out Reason, ref ctx)`, `WatchOperation(HandlerIdent, OperationId, out Reason, ref ctx)`, `RegisterHandler(HandlerIdent, Handler: ICamIpcEventHandler, Listener: ICamIpcEventListener, ref ctx)`, `UnregisterHandler(HandlerIdent, ref ctx)` |
| `ICamIpcUiElement` | `Handle`, `ProviderId`, `Role`, `AutomationId`; `GetSnapshot(Fields, ref ctx)`, `GetParent(out Reason, ref ctx)`, `GetChildren(ContinuationToken, Limit, Fields, out Reason, ref ctx)`, `FindDescendant(AutomationId, MaxDepth, out Reason, ref ctx)`, `FindAllDescendants(AutomationId, MaxDepth, Limit, Fields, out Reason, ref ctx)`, `BringIntoView(out Reason, ref ctx)` |
| `ICamIpcUiOperation` | `Id`; `GetState(out OperationReason, out Description, out Reason, ref ctx)` → `TCamApiUiOperationState`, `Cancel(out Reason, ref ctx)` |
| Patterns | The methods of the CAMAPI patterns, each with `out Reason, ref ctx` |

`RegisterHandler` of the IPC automation has no list of event names: the handler gets the events of the
`ICamIpcHandlerUi*` interfaces it implements. After `rsError` with a positive `Timeout`, unregister the ident — a
unique one.

---

## 8. Pitfalls specific to IPC

- **Each call is a round trip.** Read many elements with `GetSnapshots` and lists with the `FindAll*` and `GetAll*`
  helpers: each answer carries the whole batch or portion.
- **No negative deadline.** `-1` in `ExecuteSettings.Timeout` sends a call asynchronously, without the result. The
  helpers refuse a negative `timeoutMs` with `ArgumentOutOfRangeException`.
- **A process id is not an identity.** Compare `ProviderId`: a new process may get the id of one that has exited.
  `Connect` / `TryConnect` and `UiProviderSession` check it for you.
- **The prime tree stops at the tabs.** A CAM tab and the start page are other providers; follow
  `GetProviderLinks` and connect to them.
- **The start page needs its own helper.** Without `ICamStartPageIpcHelper` a start page link gives
  `uresUnsupported`.
- **`session.Automation` changes.** Read it after each `TryReconnect`; do not dispose it yourself.
- **Unique idents.** Registrations are per ident on the provider; a refused or unanswered registration may still be
  taken later. Put a `Guid` in your idents and unregister them on shutdown.
