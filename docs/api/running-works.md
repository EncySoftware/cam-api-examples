# Running Works — CAMAPI Reference

> Follow the long works of ENCY from an extension: toolpath calculations, simulations, project saves, NC generations and material removal calculations. See which works run now, read their progress and state, learn how a work ended by its identifier, and cancel a work through its cancellation token.

**Namespace:** `CAMAPI.RunningWorks`; the toolpath calculation view `ICamApiToolpathCalculationWork` is in `CAMAPI.Technologist`
**Helpers:** `RunningWorkManagerHelper`, `RunningWorkListHelper`, `RunningWorkHelper`, `CancellationTokenHelper`, `ToolpathCalculationWorkHelper` and the kind constants `RunningWorkKind` (`CAMAPI.DotnetHelper`); the accessor `GetRunningWorkManager` is in `ApplicationHelper`
**Over IPC:** the same API; the getters of a work and of a list start with `Get` there — see [`../ipc/running-works.md`](../ipc/running-works.md)

---

## Table of Contents

1. [What a running work is](#1-what-a-running-work-is)
2. [ICamApiRunningWorkManager](#2-icamapirunningworkmanager)
3. [ICamApiRunningWorkList](#3-icamapirunningworklist)
4. [ICamApiRunningWork](#4-icamapirunningwork)
5. [Cancellation — ICamApiCancellationToken](#5-cancellation--icamapicancellationtoken)
6. [Toolpath calculation works — ICamApiToolpathCalculationWork](#6-toolpath-calculation-works--icamapitoolpathcalculationwork)
7. [Kind and enum reference](#7-kind-and-enum-reference)
8. [Full example](#8-full-example)
9. [Errors](#9-errors)
10. [Pitfalls](#10-pitfalls)

---

## 1. What a running work is

- A running work is a long work of ENCY: a toolpath calculation, a simulation, a project save, an NC generation, a calculation of the material removal graph of an operation. `Kind` tells which, as a string ([§7](#7-kind-and-enum-reference)); new kinds may come.
- A work started inside another one is nested in it: its `ParentId` is the `Id` of that work. A top level work has an empty `ParentId`. The calculation of each operation is a nested work of the toolpath calculation.
- `Id` is a GUID string, unique among the works of every ENCY, also after a restart.
- `ICamApiRunningWorkManager` lists the works running now, nested ones too (`GetWorks`, a new snapshot at every call), finds a work by its identifier (`GetWork`) — a running one, or one of the last 100 ended top level works with their nested works — and tells whether a work of some kinds runs (`IsRunning`).
- `Progress` and `State` of a work are read at each call: a work you hold shows how it goes on and how it ended.
- A work is cancelled through its token, `ICamApiCancellationToken` ([§5](#5-cancellation--icamapicancellationtoken)). A nested work has the token of its top level work. The methods of the token can be called from any thread.
- The namespace has no events: read `State` and `Progress` again, or take a new snapshot with `GetWorks`.
- The helpers throw `Exception` with the ENCY message when a call returns `rsError`. See [§9](#9-errors).

---

## 2. ICamApiRunningWorkManager

The long works of the application. It is one object for the application, the same as the singleton extension `Extension.Helper.RunningWorks` gives.

```csharp
using CAMAPI.DotnetHelper;
using CAMAPI.RunningWorks;

// applicationCom: ComWrapper<ICamApiApplication>
using var works = applicationCom.GetRunningWorkManager();   // ComWrapper<ICamApiRunningWorkManager>
```

Code that has no application object takes the manager as the singleton extension and queries `ICamApiRunningWorkManager` from it:

```csharp
using var works = SystemExtensionFactory.GetSingletonExtension<ICamApiRunningWorkManager>(
    RunningWorkManagerHelper.SingletonExtensionId);          // "Extension.Helper.RunningWorks"
```

| Helper method | Returns | Description |
|---|---|---|
| `GetRunningWorkManager()` on `ComWrapper<ICamApiApplication>` | `ComWrapper<ICamApiRunningWorkManager>` | The manager. Throws when ENCY fails to give it |
| `GetWorks()` | `ComWrapper<ICamApiRunningWorkList>` | Works running now, nested ones too, in the order they started. Every call takes a new snapshot |
| `GetWork(id)` | `ComWrapper<ICamApiRunningWork>` | Work by its identifier: a running one, or one of the last 100 ended top level works with their nested works. Throws when this ENCY has no such work: an identifier of another ENCY or of this ENCY before its restart, or a work that ended too long ago |
| `IsRunning(params string[] kinds)` | `bool` | Whether a work of one of the kinds runs, a nested one too. Take the kinds from `RunningWorkKind` |
| `RunningWorkManagerHelper.SingletonExtensionId` | `const string` | `"Extension.Helper.RunningWorks"`, the id of the singleton extension that gives the manager |

> **Direct access (IDL):** `ICamApiApplication.GetRunningWorkManager(out ResultStatus)`; `ICamApiRunningWorkManager.GetWorks(out ResultStatus)` → `ICamApiRunningWorkList`, `GetWork(Id, out ResultStatus)` → `ICamApiRunningWork`, `IsRunning(Kinds, out ResultStatus)` → `boolean`, where `Kinds` is an `IListString` (`CAMAPI.Generic.List`); the helper fills it from its `params string[]`.

Some calls fail while a work of some kind runs; ask `IsRunning` before you start them:

- `ICamApiTechnologist.CalculateToolpath` and `CalculateAllOperationsToolpath` fail while a toolpath calculation runs, in a handler of `ToolpathCalculated` too ([project.md](project.md#icamapitechnologist)).
- `ICamApiVolumeRemovalGraph.Calculate` fails while a toolpath calculation or a simulation runs ([project.md](project.md#material-removal-graph--icamapivolumeremovalgraph)).

```csharp
if (works.IsRunning(RunningWorkKind.ToolpathCalculation, RunningWorkKind.Simulation))
    return;   // the material removal calculation would fail now
```

---

## 3. ICamApiRunningWorkList

A snapshot of the works that ran when `GetWorks` was called, in the order they started.

| Helper method | Returns | Description |
|---|---|---|
| `Count()` | `int` | Number of works |
| `Item(index)` | `ComWrapper<ICamApiRunningWork>` | Work by its index from 0; `IsNull` for an index outside the list |
| `EnumerateWorks()` | `IEnumerable<ComWrapper<ICamApiRunningWork>>` | Iterates the works in the order they started. The enumerator disposes each item after the loop body — do not dispose it yourself, and do not keep it after the loop |

> **Direct access (IDL):** `Count` and the indexed `Item[Index]` are read-only properties of `ICamApiRunningWorkList`, without a status; `Item` is `null` for an index outside the list.

To come back to a work later, keep its `Id` and take the work again with `GetWork`.

---

## 4. ICamApiRunningWork

| Helper method | Returns | Description |
|---|---|---|
| `Id()` | `string` | Identifier of the work, a GUID: unique among the works of every ENCY, also after a restart. Find the work by it with `GetWork` |
| `ParentId()` | `string` | Identifier of the work this one is nested in; empty for a top level work |
| `Kind()` | `string` | Kind of the work, one of `RunningWorkKind` ([§7](#7-kind-and-enum-reference)); new kinds may come |
| `Name()` | `string` | Name of the work for the user; for the calculation of an operation, the name of the operation |
| `Progress()` | `double` | Progress from 0 to 100, read at each call; `-1` when it is not known |
| `Status()` | `string` | Current step of the work for the user; empty when the work does not tell it |
| `State()` | `TCamApiRunningWorkState` | State of the work, read at each call ([§7](#7-kind-and-enum-reference)) |
| `ErrorMessage()` | `string` | Why the work failed; empty unless `State()` is `rwsFailed` |
| `CancellationToken()` | `ComWrapper<ICamApiCancellationToken>` | Token that cancels the work ([§5](#5-cancellation--icamapicancellationtoken)); `IsNull` for a work that does not listen to cancellation. A nested work has the token of its top level work |
| `AsToolpathCalculationWork()` | `ComWrapper<ICamApiToolpathCalculationWork>` | The work as a toolpath calculation ([§6](#6-toolpath-calculation-works--icamapitoolpathcalculationwork)); `IsNull` for a work of another kind |

> **Direct access (IDL):** `Id`, `ParentId`, `Kind`, `Name`, `Progress`, `Status`, `State`, `ErrorMessage` and `CancellationToken` are read-only properties of `ICamApiRunningWork`, without a status. The helpers `ParentId()`, `Name()`, `Status()` and `ErrorMessage()` turn a `null` string into `""`. `AsToolpathCalculationWork()` queries `ICamApiToolpathCalculationWork` from the work.

```csharp
// output: a TextWriter
using var list = works.GetWorks();
foreach (var work in list.EnumerateWorks())
{
    var progress = work.Progress();
    var progressText = progress < 0 ? "?" : $"{progress:0}%";
    var indent = work.ParentId() == "" ? "" : "  ";                 // nested works indented
    output.WriteLine($"{indent}{work.Kind()} \"{work.Name()}\": {progressText} {work.Status()}");
}
```

How a work ended, by the identifier kept while it ran:

```csharp
using var work = works.GetWork(workId);   // throws when the work ended too long ago
if (work.State() == TCamApiRunningWorkState.rwsFailed)
    output.WriteLine($"{work.Name()} failed: {work.ErrorMessage()}");
```

---

## 5. Cancellation — ICamApiCancellationToken

The token of a running work, `CancellationToken()` of the work. `Cancel` cancels every work that has the token.

- A work stops at its next check of the cancellation and ends with `rwsCancelled`. A work that has already done all it had to do ends with `rwsSucceeded`: read `State()` to know how it ended.
- A nested work has the token of its top level work: cancelling it cancels the whole work.
- The user's "Stop" of a calculation in ENCY cancels the token of its work too.
- A cancelled token stays cancelled; the next work has a token of its own. Take the token of the work you want to cancel, not one kept from an earlier work.
- A work that does not listen to cancellation has no token: `CancellationToken()` is `IsNull`.
- The methods of the token can be called from any thread. A call that runs a toolpath calculation (`CalculateToolpath`, `CalculateAllOperationsToolpath`) or a material removal calculation (`ICamApiVolumeRemovalGraph.Calculate`) returns when the calculation is over: such a work is cancelled from another thread with its token.

| Helper method | Returns | Description |
|---|---|---|
| `Cancel()` | `void` | Cancel the works of the token; a second call does nothing |
| `IsCancellationRequested()` | `bool` | Whether `Cancel` was called |
| `CancelWith(cancellationToken)` | `CancellationTokenRegistration` | Cancel the works of the token when the .NET `System.Threading.CancellationToken` is cancelled. Dispose the returned registration before the token wrapper |

> **Direct access (IDL):** `ICamApiCancellationToken.Cancel()` and `IsCancellationRequested()`, without a status.

```csharp
// Cancel the running toolpath calculation
using var list = works.GetWorks();
foreach (var work in list.EnumerateWorks())
{
    if (work.Kind() != RunningWorkKind.ToolpathCalculation || work.ParentId() != "")
        continue;                       // the nested works share the token of this one
    using var token = work.CancellationToken();
    if (!token.IsNull)
        token.Cancel();                 // the work ends with rwsCancelled, or rwsSucceeded when it was done
}
```

Tie the token to a .NET cancellation, for example the Cancel button of your progress window:

```csharp
// work: ComWrapper<ICamApiRunningWork>; cancellation: a CancellationTokenSource of your window
using var token = work.CancellationToken();
if (!token.IsNull)
{
    using var registration = token.CancelWith(cancellation.Token);
    // ... while the registration lives, cancellation.Cancel() cancels the work;
    // the registration is disposed before the token wrapper
}
```

---

## 6. Toolpath calculation works — ICamApiToolpathCalculationWork

A work of the kind `ToolpathCalculation` also gives `ICamApiToolpathCalculationWork` (`CAMAPI.Technologist`): take it with `AsToolpathCalculationWork()` of the work.

| Helper method | Returns | Description |
|---|---|---|
| `GetOperationIds()` | `ComWrapper<IListString>` | Identifiers of the operations of the calculation: of a top level work, the operations it calculates in their order; of a nested work, its one operation. The operations being calculated now are the running nested works |

`Calculated()` and `IsError()` of the operation (`TechOperationHelper`, [project.md](project.md#icamapitechoperation)) tell whether it is calculated; `GetOperationById(id)` of the technologist (`TechnologistHelper`) finds it.

> **Direct access (IDL):** `ICamApiToolpathCalculationWork.GetOperationIds(out ResultStatus)` → `IListString`.

```csharp
using CAMAPI.Technologist;

// work: a ComWrapper<ICamApiRunningWork> of the kind ToolpathCalculation;
// technologistCom: ComWrapper<ICamApiTechnologist> of the project; output: a TextWriter
using var calculation = work.AsToolpathCalculationWork();
if (!calculation.IsNull)
{
    using var ids = calculation.GetOperationIds();
    foreach (var operationId in ids.AsEnumerable())
    {
        using var operation = technologistCom.GetOperationById(operationId);
        output.WriteLine($"{operation.Name()}: calculated {operation.Calculated()}, error {operation.IsError()}");
    }
}
```

---

## 7. Kind and enum reference

### Kinds

`Kind` is a string; the constants are in `RunningWorkKind` (`CAMAPI.DotnetHelper`). New kinds may come: do not treat an unknown kind as an error.

| `RunningWorkKind` constant | `Kind` value | The work |
|---|---|---|
| `ToolpathCalculation` | `"ToolpathCalculation"` | Toolpath calculation: the whole calculation and, nested in it, the calculation of each operation. `ICamApiTechnologist.CalculateToolpath` and `CalculateAllOperationsToolpath` run it. The work also gives `ICamApiToolpathCalculationWork` ([§6](#6-toolpath-calculation-works--icamapitoolpathcalculationwork)) |
| `Simulation` | `"Simulation"` | Simulation of the machining, from its start to its stop |
| `ProjectSave` | `"ProjectSave"` | Save of the project, the autosave too |
| `NCGeneration` | `"NCGeneration"` | NC generation by the postprocessor |
| `VolumeRemovalCalculation` | `"VolumeRemovalCalculation"` | Calculation of the material removal graph of an operation, `ICamApiVolumeRemovalGraph.Calculate` ([project.md](project.md#material-removal-graph--icamapivolumeremovalgraph)) |

### TCamApiRunningWorkState

| Value | Name | Meaning |
|---|---|---|
| 0 | `rwsRunning` | The work runs |
| 1 | `rwsSucceeded` | The work ended and did all it had to do |
| 2 | `rwsFailed` | The work ended with an error: `ErrorMessage` says why |
| 3 | `rwsCancelled` | The work was cancelled by its token or stopped by the user |

---

## 8. Full example

Three helpers of an extension: write the running works, tell how a work ended, cancel the running works of a kind.

```csharp
using System.IO;
using CAMAPI.Application;
using CAMAPI.DotnetHelper;
using CAMAPI.RunningWorks;

public static class RunningWorksReport
{
    /// <summary>
    /// Writes the running works, the nested ones indented
    /// </summary>
    public static void WriteWorks(ComWrapper<ICamApiApplication> applicationCom, TextWriter output)
    {
        using var works = applicationCom.GetRunningWorkManager();
        using var list = works.GetWorks();
        output.WriteLine($"{list.Count()} running works");
        foreach (var work in list.EnumerateWorks())
        {
            var progress = work.Progress();
            var progressText = progress < 0 ? "progress unknown" : $"{progress:0}%";
            var indent = work.ParentId() == "" ? "" : "  ";
            output.WriteLine($"{indent}{work.Kind()} \"{work.Name()}\": {progressText} {work.Status()} [{work.Id()}]");
        }
    }

    /// <summary>
    /// How the work ended, by the identifier kept while it ran
    /// </summary>
    public static string Outcome(ComWrapper<ICamApiRunningWorkManager> works, string workId)
    {
        using var work = works.GetWork(workId);   // throws for a work that ended too long ago
        return work.State() switch
        {
            TCamApiRunningWorkState.rwsRunning => "running",
            TCamApiRunningWorkState.rwsSucceeded => "succeeded",
            TCamApiRunningWorkState.rwsFailed => $"failed: {work.ErrorMessage()}",
            TCamApiRunningWorkState.rwsCancelled => "cancelled",
            _ => work.State().ToString(),
        };
    }

    /// <summary>
    /// Cancels the running top level works of the kind; returns how many were asked to stop
    /// </summary>
    public static int CancelWorks(ComWrapper<ICamApiRunningWorkManager> works, string kind)
    {
        var cancelled = 0;
        using var list = works.GetWorks();
        foreach (var work in list.EnumerateWorks())
        {
            if (work.Kind() != kind || work.ParentId() != "")
                continue;
            using var token = work.CancellationToken();
            if (token.IsNull)
                continue;                  // the work does not listen to cancellation
            token.Cancel();
            cancelled++;
        }
        return cancelled;
    }
}
```

`RunningWorksReport.CancelWorks(works, RunningWorkKind.Simulation)` asks the running simulation to stop; `Outcome` called later with its `Id` tells whether it ended with `rwsCancelled`.

---

## 9. Errors

- Raw COM calls return `TResultStatus`; never let an exception cross back into ENCY ([error-handling.md](../general/error-handling.md)).
- `GetRunningWorkManager`, `GetWorks`, `GetWork`, `IsRunning` and `GetOperationIds` throw `Exception` with the ENCY message when ENCY returns `rsError`. A wrapper whose call failed is released before the throw.
- `GetWork` throws for an identifier this ENCY does not know: of another ENCY, of this ENCY before its restart, or of a work that ended too long ago (older than the last 100 ended top level works).
- The properties of a work and of a list, and the methods of the token, have no status. A `null` result comes as an `IsNull` wrapper: `Item(index)` outside the list, `CancellationToken()` of a work that does not listen to cancellation, `AsToolpathCalculationWork()` of a work of another kind.
- A failed work is not an error of the API: `State()` is `rwsFailed` and `ErrorMessage()` says why.

---

## 10. Pitfalls

- **Kinds are strings, and new ones may come.** Compare with the `RunningWorkKind` constants; skip a kind you do not know.
- **The list is a snapshot.** `GetWorks` lists the works that ran at the call; take a new list to see works that started later. `State()` and `Progress()` of a work are read at each call, so a work of an old list may have ended.
- **`EnumerateWorks` disposes the items.** Keep the `Id`, not the wrapper, and take the work again with `GetWork`; or take it with `Item(index)` and dispose it yourself.
- **Ended works are kept for a while only.** `GetWork` finds the last 100 ended top level works with their nested works; an older one throws.
- **`Progress()` is `-1` when it is not known.** Do not show it as a percentage.
- **`Cancel` is a request.** The work stops at its next check of the cancellation, and a work that has already done everything ends with `rwsSucceeded`; read `State()` for the outcome.
- **One token for the whole work.** Cancelling a nested work cancels its top level work, and a cancelled token never resets: take the token of the work you mean, not an old one.
- **No token, no cancellation.** `CancellationToken()` is `IsNull` for a work that does not listen to cancellation.
- **Calls refused while a work runs.** `CalculateToolpath` and `CalculateAllOperationsToolpath` fail while a toolpath calculation runs, a handler of `ToolpathCalculated` included; `ICamApiVolumeRemovalGraph.Calculate` fails while a toolpath calculation or a simulation runs. Ask `IsRunning` first.
