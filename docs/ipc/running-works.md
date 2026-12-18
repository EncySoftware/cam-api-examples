# Running Works — ENCY CAM IPC

This document describes the IPC (out-of-process) variant of the running works API: a standalone `.exe` sees the
long works of a running ENCY instance — toolpath calculations, simulations, project saves, NC generations, material
removal calculations — follows their progress and state and cancels them.

**Read the CAMAPI reference first:** [`../api/running-works.md`](../api/running-works.md). The behaviour, the kinds,
the states and the cancellation rules are the same; this document covers only the differences.

---

## 1. Overview of IPC differences

| CAMAPI interface | CAMIPC interface |
|---|---|
| `ICamApiRunningWorkManager` | `ICamIpcRunningWorkManager` |
| `ICamApiRunningWorkList` | `ICamIpcRunningWorkList` |
| `ICamApiRunningWork` | `ICamIpcRunningWork` |
| `ICamApiCancellationToken` | `ICamIpcCancellationToken` |
| `ICamApiToolpathCalculationWork` (`CAMAPI.Technologist`) | `ICamIpcToolpathCalculationWork` (`CAMIPC.Technologist`) |

- **Namespaces:** the interfaces are in `CAMIPC.RunningWorks`; the enum `TCamApiRunningWorkState` is shared with
  CAMAPI and stays in `CAMAPI.RunningWorks`, and the kind constants `RunningWorkKind` are in `CAMAPI.DotnetHelper`.
  Import both.
- **Properties become functions with a context:** every property of a work and of a list becomes a `Get…`
  function with `[in, out] TExecuteContext*`; `Cancel` and `IsCancellationRequested` of the token take the context
  too. The methods that take `out TResultStatus` in CAMAPI take the context instead. The helpers create the context
  and throw `Exception` with the ENCY message on `rsError`.
- **Helper names:** the helpers of the manager, of the token and of the toolpath calculation work keep the CAMAPI
  names; the helpers of a work and of a list start with `Get` ([§3](#3-helper-names)).
- **GetInstanceId():** every interface adds `GetInstanceId(): string` for IPC routing; you do not call it.
- **The manager** comes from `ICamIpcApplication.GetRunningWorkManager(ref TExecuteContext)`, which mirrors
  `ICamApiApplication.GetRunningWorkManager` ([§2](#2-obtaining-the-manager)). The IPC IDL names no singleton
  extension for it: `RunningWorkManagerHelper.SingletonExtensionId` belongs to the CAMAPI helper.
- **`Cancel` runs on a worker thread of ENCY:** ENCY takes the call there, so it is not held by a calculation on
  the main thread. The other calls go where their context sends them, as every IPC call
  ([connection.md](connection.md#texecutecontext)).

---

## 2. Obtaining the manager

`ICamIpcApplication.GetRunningWorkManager(ref TExecuteContext)`; the helper is in
`CAMIPC.DotnetHelper.ApplicationHelper` and throws when ENCY fails to give the manager.

```csharp
using CAMAPI.DotnetHelper;    // ComWrapper, RunningWorkKind
using CAMAPI.RunningWorks;    // TCamApiRunningWorkState
using CAMIPC.DotnetHelper;
using CAMIPC.RunningWorks;    // ICamIpc* interfaces

// appCom: ComWrapper<ICamIpcApplication>, see connection.md
using var works = appCom.GetRunningWorkManager();   // ComWrapper<ICamIpcRunningWorkManager>

using var list = works.GetWorks();                   // a new snapshot at every call
foreach (var work in list.EnumerateWorks())          // each item is disposed after the loop body
{
    var progress = work.GetProgress();               // -1 when it is not known
    Console.WriteLine($"{work.GetKind()} \"{work.GetName()}\" {work.GetState()} {progress:0} {work.GetStatus()}");
}
```

---

## 3. Helper names

| CAMAPI helper | CAMIPC helper | Raw IPC call |
|---|---|---|
| `GetRunningWorkManager()` on the application | `GetRunningWorkManager()` | `ICamIpcApplication.GetRunningWorkManager(ref ctx)` |
| `GetWorks()` | `GetWorks()` | `GetWorks(ref ctx)` → `ICamIpcRunningWorkList` |
| `GetWork(id)` | `GetWork(id)` | `GetWork(Id, ref ctx)` → `ICamIpcRunningWork` |
| `IsRunning(params string[] kinds)` | `IsRunning(params string[] kinds)` | `IsRunning(Kinds, ref ctx)`, `Kinds` an `IListString` |
| `Count()` | `GetCount()` | `GetCount(ref ctx)` |
| `Item(index)` | `GetItem(index)` | `GetItem(Index, ref ctx)` |
| `EnumerateWorks()` | `EnumerateWorks()` | — |
| `Id()`, `ParentId()`, `Kind()`, `Name()` | `GetId()`, `GetParentId()`, `GetKind()`, `GetName()` | the functions of the same names with `ref ctx` |
| `Progress()`, `Status()`, `State()`, `ErrorMessage()` | `GetProgress()`, `GetStatus()`, `GetState()`, `GetErrorMessage()` | the functions of the same names with `ref ctx` |
| `CancellationToken()` | `GetCancellationToken()` | `GetCancellationToken(ref ctx)` → `ICamIpcCancellationToken` |
| `AsToolpathCalculationWork()` | `AsToolpathCalculationWork()` | a cast to `ICamIpcToolpathCalculationWork` |
| `Cancel()`, `IsCancellationRequested()`, `CancelWith(cancellationToken)` | the same | `Cancel(ref ctx)`, `IsCancellationRequested(ref ctx)` |
| `GetOperationIds()` | `GetOperationIds()` | `GetOperationIds(ref ctx)` → `IListString` |

- `GetItem(index)`, `GetCancellationToken()` and `AsToolpathCalculationWork()` give an `IsNull` wrapper for a
  `null` result, as in CAMAPI. The string getters return `""` for a `null` string.
- `GetWork(id)` throws when this ENCY has no such work: an identifier of another ENCY or of this ENCY before its
  restart, or a work that ended too long ago.
- The operations of `GetOperationIds()` tell themselves whether they are calculated:
  `ICamIpcTechOperation.GetCalculated` (helper `Calculated()`) and `GetIsError`.

> **Direct access (IDL):** `work.Invoke(w => { var ctx = new TExecuteContext(); var state = w.GetState(ref ctx); ... })`
> — check `ctx.ResultStatus.Code` yourself after each raw call. `TExecuteContext` is in `CAMIPC.ExecuteContext`.

---

## 4. Following and cancelling a toolpath calculation

`CalculateAllOperationsToolpath` of the technologist runs a work of the kind `ToolpathCalculation`. Sent with
`ExecuteSettings.Timeout = -1` — the helper `CalculateAllOperationsToolpathAsync` — the call returns once ENCY
queues the calculation; follow the work through the manager then and cancel it with its token. How the call
itself ended comes through `WaitForAsyncWork` ([connection.md](connection.md#asynchronous-calls-and-iasyncresult),
[project.md](project.md#calculating-toolpaths-over-ipc)).

```csharp
using CAMAPI.DotnetHelper;    // ComWrapper, RunningWorkKind
using CAMAPI.RunningWorks;    // TCamApiRunningWorkState
using CAMIPC.Application;     // ICamIpcApplication
using CAMIPC.DotnetHelper;
using CAMIPC.RunningWorks;    // ICamIpcRunningWorkManager
using CAMIPC.Technologist;    // ICamIpcTechnologist

public static class CalculationWatcher
{
    /// <summary>
    /// Calculates every toolpath, writes the progress and cancels the calculation when it runs longer than the limit
    /// </summary>
    public static void CalculateWithLimit(ComWrapper<ICamIpcApplication> appCom,
        ComWrapper<ICamIpcTechnologist> technologistCom, TimeSpan limit)
    {
        using var works = appCom.GetRunningWorkManager();
        if (works.IsRunning(RunningWorkKind.ToolpathCalculation))
            throw new InvalidOperationException("A toolpath calculation runs already");

        var startedByUs = !appCom.IsAsyncWorkStarted();
        if (startedByUs)
            appCom.StartAsyncWork();
        try
        {
            technologistCom.CalculateAllOperationsToolpathAsync(true);   // returns once ENCY queues the calculation

            // The work is listed once the calculation starts; IsBusy turns false when ENCY has done the queued call
            var workId = "";
            while (workId == "" && appCom.IsBusy())
            {
                workId = FindTopLevelWork(works, RunningWorkKind.ToolpathCalculation);
                if (workId == "")
                    Thread.Sleep(100);
            }

            if (workId != "")
            {
                using var work = works.GetWork(workId);
                var deadline = DateTime.UtcNow + limit;
                while (work.GetState() == TCamApiRunningWorkState.rwsRunning)   // read at each call
                {
                    var progress = work.GetProgress();
                    Console.WriteLine(progress < 0 ? work.GetStatus() : $"{progress:0}% {work.GetStatus()}");
                    if (DateTime.UtcNow > deadline)
                    {
                        using var token = work.GetCancellationToken();
                        if (!token.IsNull)
                            token.Cancel();   // a second Cancel does nothing
                    }
                    Thread.Sleep(500);
                }
                Console.WriteLine(work.GetState() == TCamApiRunningWorkState.rwsFailed
                    ? $"Failed: {work.GetErrorMessage()}"
                    : work.GetState().ToString());
            }

            while (appCom.IsBusy())
                Thread.Sleep(200);
            try
            {
                appCom.WaitForAsyncWork(5000);   // how the call ended
            }
            catch (Exception e)
            {
                Console.WriteLine($"The calculation call ended with an error: {e.Message}");
            }
        }
        finally
        {
            if (startedByUs)
                appCom.StopAsyncWork();
        }
    }

    /// <summary>
    /// Identifier of the running top level work of the kind, or "" when there is none
    /// </summary>
    private static string FindTopLevelWork(ComWrapper<ICamIpcRunningWorkManager> works, string kind)
    {
        using var list = works.GetWorks();
        foreach (var work in list.EnumerateWorks())
        {
            if (work.GetKind() == kind && work.GetParentId() == "")
                return work.GetId();
        }
        return "";
    }
}
```

The work stays reachable by its `Id` after it ended, while it is among the last 100 ended top level works: a client
that comes back later to the same ENCY, before its restart, reads the outcome with `GetWork(id).GetState()`.

---

## 5. Pitfalls specific to IPC

- **Each getter is a round trip to ENCY.** Listing many works with all their getters makes many calls: read only
  what you need, and poll at a modest rate.
- **A blocking call holds the connection.** A blocking `CalculateAllOperationsToolpath` holds the IPC connection
  of the application until the calculation is over ([project.md](project.md#calculating-toolpaths-over-ipc)). To
  follow and cancel the calculation, send it with `Timeout = -1` and follow its work
  ([§4](#4-following-and-cancelling-a-toolpath-calculation)).
- **The material removal calculation holds the connection too.** `ICamIpcVolumeRemovalGraph.Calculate` returns
  when the calculation is over and holds the IPC connection of the application all the while; its work of the kind
  `VolumeRemovalCalculation` can be cancelled with its token from another connection ([project.md](project.md#material-removal-graph--icamipcvolumeremovalgraph)).
- **Identifiers belong to one ENCY.** `GetWork` of an identifier taken from another instance, or from this one
  before its restart, throws.
- **Shared names.** `RunningWorkKind` and `TCamApiRunningWorkState` come from the CAMAPI namespaces; the helper
  classes `RunningWorkHelper`, `RunningWorkListHelper`, `RunningWorkManagerHelper`, `CancellationTokenHelper` and
  `ToolpathCalculationWorkHelper` exist in both `CAMAPI.DotnetHelper` and `CAMIPC.DotnetHelper`. Call them as
  extension methods; name the class only with its namespace.
