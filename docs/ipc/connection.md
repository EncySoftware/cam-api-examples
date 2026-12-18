# Connecting a .NET Application to a Running ENCY Instance

This guide covers connecting a standalone .NET process (console app, WPF app, etc.) to a live ENCY instance via IPC. For in-process plugins loaded by ENCY itself, see the [extension entry points guide](../general/extension-entry-points.md) and [entry-points.md](../api/entry-points.md); the IPC layer is only needed for out-of-process automation.

Reference example: `ApplicationNet/CreateOperations/project/main/CamHelper.cs`. The same connection class is used by:

- [ApplicationNet/CreateOperations](../../ApplicationNet/CreateOperations/project/main/README.md) — creates operations from an external window
- [ApplicationNet/GeometryImporter](../../ApplicationNet/GeometryImporter/project/main/README.md) — imports geometry files
- [ApplicationNet/FullWorkflow3DProject](../../ApplicationNet/FullWorkflow3DProject/project/main/README.md) — file import, operations, simulation and NC generation

---

## Overview

The IPC bridge is provided by `CAMIPC.Helper.Cam.dll`, which ships in the ENCY installation folder. The DLL exposes a single C export, `CreateHelper`, that returns an `IIpcHelper` COM interface (`CAMIPC.Helper`). From there you enumerate running ENCY instances, pick one, and receive an `ICamIpcApplication` that gives access to the CAM API over a socket-based IPC channel.

Most calls that cross the IPC channel take a `ref TExecuteContext` argument; check `executeContext.ResultStatus.Code` after each one. The calls of `ICamIpcApplication` that manage the connection itself (`WaitForStarted`, `StartAsyncWork`, `GetPort`, `Close`, ...) take `out TResultStatus` instead, and properties, `GetInstanceId` and the accessors of most lists (`Count`, `Get(index)`) take neither. The lists of instances and primes are the exception: `ICamIpcListApplication.Get(index, ref ctx)` / `GetByProcessId(processId, ref ctx)` and `ICamIpcListPrimeViewModel.Get(index, ref ctx)` take a context.

The extension methods of `CAMIPC.DotnetHelper` (`IpcHelperHelper`, `ApplicationListHelper`, `ApplicationHelper`, ...) create the context, make the call inside `ComWrapper.Invoke` and throw on `rsError`. The snippets below use them where they exist and show the raw call where a context has to be set up by hand.

`CAMIPC.IpcInteraction` (IPC servers, message senders, JSON parsers, request executors, the event-listener manager, the instance-state wait, the path of the log file of the instance, network pairing of devices) and `IIpcHelperInternal` are internal plumbing of the helper DLL and of ENCY itself; client code does not call them. The interface of `CAMIPC.IpcInteraction` a client does meet is `IIpcLogger`, the type of `IIpcHelper.Logger` ([below](#primes)).

The log file is an example of that plumbing at work: the process that runs an IPC instance publishes the path of its log file in the IPC settings of the instance (`IIpcInteraction.SetApplicationLogFilePath`, again whenever the file changes), and the clients of the instance read it there (`IIpcInteraction.GetApplicationLogFilePath`). A client gets it as `ICamIpcApplication.GetLogFilePath` (helper `appCom.GetLogFilePath()`, see [application.md](application.md#remote-application-methods-require-texecutecontext)).

`CAMIPC.Singletons` declares `ICamIpcPaths` — the folders of the instance and `GetInstanceId`, reached as `ICamIpcApplication.Paths` (helper `appCom.Paths()`); see [application.md](application.md#icamipcpaths).

---

## Step 1: Load the DLL and Create IIpcHelper

```csharp
using System.IO;
using CAMAPI.DotnetHelper;
using CAMIPC.Helper;
using CAMHelper.NativeLibUtils;

// Declared at class level:
// private delegate IntPtr CreateHelperDelegate();

// Adjust path to match the installed ENCY version
const string camFolder = @"C:\Program Files\ENCY Software\ENCY 3\Bin64";
var helperPath = Path.Combine(camFolder, "CAMIPC.Helper.Cam.dll");

if (!File.Exists(helperPath))
    throw new FileNotFoundException($"CAMIPC.Helper.Cam.dll not found at: {helperPath}");

// Load the native DLL
var helperDllPtr = NativeLibLoader.LoadDll(helperPath, out var loadResult);
if (helperDllPtr == IntPtr.Zero || loadResult != 0)
    throw new Exception($"Failed to load CAMIPC.Helper.Cam.dll: error code {loadResult}");

// Bind the CreateHelper export
var createHelper = NativeLibLoader.GetProc<CreateHelperDelegate>(helperDllPtr, "CreateHelper");

// Obtain IIpcHelper — wrap immediately for deterministic release
var helperCom = new ComWrapper<IIpcHelper>(createHelper());
```

`NativeLibLoader` is a thin P/Invoke wrapper provided in the ENCY helper NuGet package. `FreeDll` must be called on the pointer when the application exits (see the `CamHelper` dispose chain below).

---

## Step 2: Enumerate Running Instances

`IIpcHelper.GetRunningCamAppList` returns an `ICamIpcListApplication`. Each element is an `ICamIpcApplication` representing one running ENCY process.

```csharp
using CAMAPI.DotnetHelper;
using CAMIPC.Application;
using CAMIPC.DotnetHelper;

using var instancesCom = helperCom.GetRunningCamAppList();   // throws on rsError
if (instancesCom.Count() == 0)
    throw new Exception("No running ENCY instance found. Start ENCY first.");

// The order of the list means nothing: pick the instance you need, e.g. a windowed one
ComWrapper<ICamIpcApplication>? applicationCom = null;
for (var i = 0; i < instancesCom.Count() && applicationCom == null; i++)
{
    var candidateCom = instancesCom.GetApplication(i);
    if (candidateCom.IsAlive() && candidateCom.IsWindowed())
        applicationCom = candidateCom;
    else
        candidateCom.Dispose();
}
```

The same call without the helpers shows where the context goes:

```csharp
using CAMAPI.ResultStatus;
using CAMIPC.ExecuteContext;

var executeContext = new TExecuteContext();
using var instancesCom = helperCom.InvokeAndWrap(helper =>
    helper.GetRunningCamAppList(ref executeContext));
if (executeContext.ResultStatus.Code == TResultStatusCode.rsError)
    throw new Exception(executeContext.ResultStatus.Description);
```

What the list contains:

- The instances started from the **same installation** as this helper DLL, windowed and console ones. Tell them apart by `IsWindowed`.
- The call does not wait. An instance the helper does not know yet is listed once its IPC is ready, not while it is starting or exiting. An instance it knows stays listed while its process runs — check `IsAlive` before using it.
- `RunNewConsoleApp` and `RunNewWinApp` ([below](#launching-a-new-ency-instance)) do wait for the instance they start.

If you need a specific instance by process ID, use `helperCom.GetRunningCamApp(processId)` (raw: `IIpcHelper.GetRunningCamApp(processId, ref executeContext)`), which does not wait either, or `instancesCom.GetByProcessId(processId)` on a list you already have. `ApplicationListHelper.EnumerateList()` walks a list; each yielded wrapper is disposed when the iterator advances.

---

## Step 3: The CamHelper Wrapper Class

In practice, wrap the entire connection lifecycle in a disposable class. The dispose order is critical: the application COM object must be released before the helper, and the helper before the DLL is unloaded.

```csharp
using System;
using System.IO;
using CAMAPI.DotnetHelper;
using CAMHelper.NativeLibUtils;
using CAMIPC.Application;
using CAMIPC.DotnetHelper;
using CAMIPC.Helper;

public class CamHelper : IDisposable
{
    private readonly ComWrapper<IIpcHelper> _helper;
    private readonly ComWrapper<ICamIpcApplication>? _application;
    private readonly IntPtr _helperDllPtr;

    private delegate IntPtr CreateHelperDelegate();

    public ComWrapper<ICamIpcApplication> GetApplication() =>
        _application ?? throw new Exception("ENCY application not connected");

    public CamHelper()
    {
        const string camFolder = @"C:\Program Files\ENCY Software\ENCY 3\Bin64";
        var helperPath = Path.Combine(camFolder, "CAMIPC.Helper.Cam.dll");
        if (!File.Exists(helperPath))
            throw new FileNotFoundException($"CAMIPC.Helper.Cam.dll not found: {helperPath}");

        _helperDllPtr = NativeLibLoader.LoadDll(helperPath, out var loadResult);
        if (_helperDllPtr == IntPtr.Zero || loadResult != 0)
            throw new Exception($"Failed to load helper DLL: error code {loadResult}");

        var proc = NativeLibLoader.GetProc<CreateHelperDelegate>(_helperDllPtr, "CreateHelper");
        _helper = new ComWrapper<IIpcHelper>(proc());

        using var instancesCom = _helper.GetRunningCamAppList();
        if (instancesCom.Count() == 0)
            throw new Exception("No running ENCY instance found.");
        // Index 0 as in the example; the order means nothing, see Step 2 to pick one
        _application = instancesCom.GetApplication(0);
    }

    public void Dispose()
    {
        // Dispose order matters: unregister your event handlers first,
        // then application, Shutdown, helper, DLL
        _application?.Dispose();
        _helper.Shutdown();
        _helper.Dispose();
        NativeLibLoader.FreeDll(_helperDllPtr);
    }
}
```

`IIpcHelper.Shutdown(ref executeContext)` (helper: `Shutdown()`) finishes the work with the helper: it stops the event listeners of every helper of this DLL and waits for their threads. Call it after the event handlers are unregistered and before the helper and its DLL are released. Called inside an event handler it fails — the handler's thread cannot wait for itself. `ExecuteSettings.Timeout` limits the wait for running handlers and server stops; `0` means 5 seconds, not an endless wait.

Usage:

```csharp
// In a WPF application (STA), set this before constructing CamHelper
ComWrapperSettings.ApplicationApartmentState = ApartmentState.STA;

using var cam = new CamHelper();
var appCom = cam.GetApplication();
using var projectCom = appCom.Project();   // throws when there is no active project
```

---

## Waiting for the Instance

An instance found in the list or just started may not be ready for every call yet. These members of `ICamIpcApplication` tell where it is:

| Member | Helper (`ApplicationHelper`) | Meaning |
|---|---|---|
| `WaitForLoadingStarted(timeout, out ResultStatus)` | `WaitForLoadingStarted(timeout)` | Waits until the instance has passed the license check and started loading. From then on it accepts `RegisterHandler`, so the start progress (`ICamIpcHandlerApplicationUpdateStartProgress`) can be followed; the first stages may be reported before a handler registered right after this wait gets them. `0` checks without waiting |
| `WaitForStarted(timeout, out ResultStatus)` | `WaitForStarted(timeout)` | Waits until the instance has initialized and is ready to answer requests. Wait for it before working with a project |
| `IsAlive` | `IsAlive()` | The instance runs and can answer IPC requests. A stored reference may outlive the instance — closing the project in a windowed instance ends the instance while the prime stays — so check it before working through a stored reference |
| `IsMainFormReady` | `IsMainFormReady()` | Reading `MainForm` succeeds right now. Narrower than `IsAlive`: the main form is published later, so `IsAlive` can be true while `MainForm` is unavailable. Does not block; always false for a console instance |
| `GetMainFormTimeOut(timeout)` | `GetMainFormTimeOut(timeout)` | The main form, waiting up to `timeout` ms |
| `ProcessId` | `ProcessId()` | Kept on the client side, so it is returned even when the instance is gone |

---

## TExecuteContext

`TExecuteContext` (`CAMIPC.ExecuteContext`) is a struct that accompanies most IPC calls. It carries two fields:

```
TExecuteContext
├── ExecuteSettings: TExecuteSettings
│   ├── ThreadHandle: integer   // 0 = main thread (default)
│   └── Timeout: integer        // ms for the whole call; 0 (default) = no limit; -1 = send asynchronously
└── ResultStatus: TResultStatus
    ├── Code: TResultStatusCode // rsSuccess | rsError
    └── Description: string     // error message when Code == rsError
```

**Always create a fresh `TExecuteContext` (or reset it) before a group of related calls, and check `ResultStatus.Code` after each call that can fail:**

```csharp
var executeContext = new TExecuteContext();
// Optionally configure: executeContext.ExecuteSettings.Timeout = 30000; // 30 s

using var projectCom = applicationCom.InvokeAndWrap(app =>
    app.GetActiveProject(ref executeContext));

if (executeContext.ResultStatus.Code == TResultStatusCode.rsError)
    throw new Exception("GetActiveProject failed: " + executeContext.ResultStatus.Description);
```

`ThreadHandle` selects which thread inside ENCY processes the call. The default (0) is the main thread. Most API calls must run on the main thread. `ICamIpcApplication.RegisterWorkingThread(threadHandle, out ResultStatus)` / `UnregisterWorkingThread(threadHandle, out ResultStatus)` (helpers `RegisterWorkingThread(threadHandle)` / `UnregisterWorkingThread(threadHandle)`) register and remove a thread that processes asynchronous commands.

`Timeout` limits the whole call, in milliseconds. `0` (the default) and negative values other than `-1` mean no limit; `-1` queues the command and answers at once ([below](#asynchronous-calls-and-iasyncresult)). A call that timed out may still run in ENCY.

The helpers pass a fresh default context, except those that set it up for a worker thread or an asynchronous send ([below](#asynchronous-calls-and-iasyncresult)). Some helpers take a deadline of their own, a `timeoutMs` parameter, and put it into `ExecuteSettings.Timeout`: `0` means no limit, and a negative value throws `ArgumentOutOfRangeException`, since `-1` would send the call asynchronously. When a call needs other settings (a longer timeout, an asynchronous send), make the raw call inside `Invoke` as above.

---

## Asynchronous Calls and IAsyncResult

A call is sent **asynchronously** by setting `ExecuteSettings.Timeout = -1`: ENCY queues the command and answers at once, before executing it. This keeps the IPC connection of your application free while the work runs. It is needed when your application has to take part in that work — for example, when a synchronous event handler of yours calls back into ENCY during it (see [below](#icamipceventlistener--subscribing-to-ency-events)), or when an operation that makes machine CLData waits inside the calculation for frames your application sends. The helpers that send asynchronously also set `ExecuteSettings.ThreadHandle = 1`.

The immediate answer only says that ENCY took the command on. How it ended is asked for separately, on `ICamIpcApplication`:

| Member | Helper (`ApplicationHelper`) | Purpose |
|---|---|---|
| `StartAsyncWork(out ResultStatus)` | `StartAsyncWork()` | Start the local IPC server that receives the answers of asynchronous commands. Without it ENCY has nowhere to send them. A success may come without a listener: check `IsAsyncWorkStarted`, without it the results of `Timeout = -1` are lost |
| `WaitForAsyncWork(timeout, out ResultStatus)` | `WaitForAsyncWork(timeoutMs)` | Wait for the asynchronous command **this thread** sent last and report how it ended. Error when the command failed, when nothing was sent asynchronously from this thread, or when the answer did not arrive in time |
| `IsAsyncWorkStarted` | `IsAsyncWorkStarted()` | Whether `StartAsyncWork` is in effect. Code that only borrows the answers must leave the listener as it found it: stopping a listener the application started itself cuts it off from its own answers |
| `StopAsyncWork(out ResultStatus)` | `StopAsyncWork()` | Stop the local server; waits for a `StartAsyncWork` or `StopAsyncWork` of this application running on another thread |
| `IsBusy` | `IsBusy()` | ENCY is answering an IPC request; counts the asynchronous work it has taken on and not finished |

Pattern — what `TechnologistHelper.CalculateAllOperationsToolpathSync` does:

```csharp
using CAMAPI.DotnetHelper;
using CAMAPI.ResultStatus;
using CAMIPC.DotnetHelper;
using CAMIPC.ExecuteContext;

// appCom: ComWrapper<ICamIpcApplication>; technologistCom: ComWrapper<ICamIpcTechnologist>
var startedByUs = !appCom.IsAsyncWorkStarted();
if (startedByUs)
    appCom.StartAsyncWork();
try
{
    technologistCom.Invoke(t =>
    {
        var ctx = new TExecuteContext();
        ctx.ExecuteSettings.ThreadHandle = 1;
        ctx.ExecuteSettings.Timeout = -1;              // queue and answer at once
        t.CalculateAllOperationsToolpath(true, ref ctx);
        if (ctx.ResultStatus.Code == TResultStatusCode.rsError)
            throw new Exception(ctx.ResultStatus.Description);
    });

    while (appCom.IsBusy())
        Thread.Sleep(200);
    appCom.WaitForAsyncWork(5000);                       // throws if the calculation failed
}
finally
{
    if (startedByUs)
        appCom.StopAsyncWork();
}
```

Ready-made helpers: `technologistCom.CalculateAllOperationsToolpathAsync(calcLinksBetweenOperations)` and `technologistCom.CalculateAllOperationsToolpathSync(appCom, calcLinksBetweenOperations, timeoutMs = 600000, pollMs = 200)` (`TechnologistHelper`), `nestingCom.RunAsync(appCom, autoAddSheets, startTimeoutMs)` (`NestingHelper`, on an `ICamIpcNesting`). `CalculateAllOperationsToolpathSync` throws `TimeoutException` when ENCY is still busy after `timeoutMs`, and an exception when the calculation raised; an operation that simply did not compute is marked as failed in the project while the calculation ends normally, so read the result off the operations. Not every call can be sent asynchronously: `ICamIpcUserAccount.GetAccessToken` answers `rsError` at once with `Timeout = -1`.

**`IAsyncResult`.** `CAMIPC.AsyncResult` declares `IAsyncResult` (`WaitFor(timeout) → boolean`, `GetResult(timeout) → IUnknown*`, `GetResultStatus(timeout) → TResultStatus`) and `IAsyncAnswersListener` (`Port`, `GetResult(messageId, timeout, out ret) → boolean`), but no method of the public IPC interfaces returns them. Asynchronous results come through `WaitForAsyncWork` as shown above.

Use async calls for operations that block the ENCY main thread for extended periods (toolpath calculation, simulation, G-code generation). For quick property reads and object traversal, synchronous calls are preferred.

---

## ICamIpcEventListener — Subscribing to ENCY Events

To receive events from a running ENCY instance you need a **listener** — a local server in your process that ENCY sends events to over a socket. `ICamIpcEventListener` (`CAMIPC.EventHandler`) exposes its `ListenerIdent` and the `Port` it listens on.

The pattern:

1. Take a listener from the application: `appCom.GetDefaultListener()` for the default one, or `appCom.CreateListener()` for a separate one (raw: `GetDefaultListener()`, `CreateListener(ref ctx)`).
2. Write a handler class that implements `ICamIpcEventHandler` plus one or more handler interfaces (`ICamIpcHandlerApplication…` — see [application.md](application.md#ipc-application-event-handlers); other objects have their own).
3. Register it on the object whose events you want, passing the listener: `appCom.RegisterHandler(handlerIdent, handler, listener)` (raw: `RegisterHandler(handlerIdent, handler, listener, ref ctx)`). `ICamIpcApplicationMainForm`, `ICamIpcProject`, `ICamIpcTechnologist` and other objects have the same `RegisterHandler` / `UnregisterHandler` pair.
4. Implement `ICamIpcEventHandler.GetTimeOut(interfaceUid)` — the time ENCY waits for the handler of that interface: `-1` (the default) for async (fire-and-forget), `0` for infinite wait, a positive value for a millisecond timeout. Some events accept only a synchronous handler (`GetTimeOut` ≥ 0), for example `ToolpathCalculated` on the technologist; the registration fails otherwise.

```csharp
using CAMAPI.DotnetHelper;
using CAMIPC.Application;
using CAMIPC.DotnetHelper;
using CAMIPC.EventHandler;
using CAMIPC.Project;

public class MyAppHandler : ICamIpcEventHandler, ICamIpcHandlerApplicationAfterLoadProject
{
    public int GetTimeOut(string interfaceUid) => -1; // async, ENCY doesn't wait for us

    public void ApplicationAfterLoadProject(string handlerIdent, ICamIpcProject project)
    {
        using var projectCom = ComWrapper.Adopt(project);
        Console.WriteLine($"Project loaded ({handlerIdent})");
    }
}

// Registration (appCom: ComWrapper<ICamIpcApplication>)
var handler = new MyAppHandler();
using var listenerCom = appCom.GetDefaultListener();
listenerCom.Invoke(listener => appCom.RegisterHandler("my-app-handler", handler, listener));

// Shutting down
appCom.UnregisterHandler("my-app-handler");
```

Rules for synchronous handlers (`GetTimeOut` ≥ 0):

- While ENCY waits for the handler, its main thread is busy: a call from the handler that ENCY runs on its main thread waits until the handler returns or the time is over, and with `GetTimeOut` = `0` both sides wait for each other for good.
- While your application waits for a blocking call of its own, calls that a synchronous handler makes to ENCY wait too. If the handler must call ENCY, send the call that triggers the event asynchronously (`Timeout = -1`, [above](#asynchronous-calls-and-iasyncresult)).

Registration and unregistration must be paired. Always call `UnregisterHandler` when shutting down and then `IIpcHelper.Shutdown` ([Step 3](#step-3-the-camhelper-wrapper-class)), otherwise the ENCY process may hold a connection open. The listeners themselves are managed by `IIpcEventListenerManager` of the internal `CAMIPC.IpcInteraction` library; client code does not call it.

---

## Error Handling in IPC

IPC errors surface through `TExecuteContext.ResultStatus` — the same `TResultStatus` used everywhere in the API. Check it after every call:

```csharp
private static void CheckStatus(TExecuteContext ctx, string callName)
{
    if (ctx.ResultStatus.Code == TResultStatusCode.rsError)
        throw new Exception($"{callName} failed: {ctx.ResultStatus.Description}");
}

// Usage:
var ctx = new TExecuteContext();
using var projCom = applicationCom.InvokeAndWrap(app => app.GetActiveProject(ref ctx));
CheckStatus(ctx, nameof(ICamIpcApplication.GetActiveProject));
```

Common failure causes over IPC:
- ENCY process exited between `GetRunningCamAppList` and the actual call — the call returns `rsError` with a connection error description. `IsAlive` turns false; `ProcessId` stays readable.
- Timeout exceeded — increase `ExecuteContext.ExecuteSettings.Timeout` (`0` means no limit). The call that timed out may still run in ENCY.
- Calling on the wrong thread handle — use the default (0) unless you have a specific reason to target another thread.

---

## Launching a New ENCY Instance

Instead of connecting to an existing instance, you can launch a new one (`args` is the command line of the new instance):

```csharp
// Console mode (headless, no window, no prime)
using var consoleAppCom = helperCom.RunNewConsoleApp("");

// Window mode: creates a prime and runs the instance inside it
using var winAppCom = helperCom.RunNewWinApp("");
```

Both methods wait for the instance they start before returning; the raw forms are `RunNewConsoleApp(args, ref executeContext)` and `RunNewWinApp(args, ref executeContext)`. Use [`WaitForStarted`](#waiting-for-the-instance) before working with a project.

To shut down a process you started:

```csharp
// Ask the instance to close; returns the list of error strings
using var errorsCom = winAppCom.Close(false);

// Or kill the process
helperCom.KillCamApp(consoleAppCom.ProcessId());
```

`KillCamApp(processId, ref ctx)` (helper `KillCamApp(processId)`, throws on `rsError`) kills the process and waits up to 5 seconds for its end — a windowed instance through its prime. No such process is a success; a process that is no ENCY of this installation, a denied access or a process still running after the wait are errors.

### Primes

A windowed instance lives in a prime — the window that hosts the instance tabs and the start page. `IIpcHelper` reaches primes too; the prime object, `ICamIpcPrimeViewModel`, is described in [ui.md](ui.md#icamipcprimeviewmodel).

| Method | Helper | Description |
|---|---|---|
| `CreatePrime(args, ref ctx) → ICamIpcPrimeViewModel*` | — | Starts a new prime |
| `GetPrime(processId, ref ctx) → ICamIpcPrimeViewModel*` | `GetPrime(processId)` | An existing prime by process ID; the helper returns a null wrapper (`IsNull`) when no running prime has this ID, for instance the ID of an ENCY instance |
| `GetPrimes(ref ctx) → ICamIpcListPrimeViewModel*` | `GetPrimes()`, `TryGetPrimes(out primesCom, out description)` | Primes started from the same installation as this helper. A prime that is exiting is not listed; one that is starting is waited for, and one that does not become ready in time is not listed (the call still succeeds). `TryGetPrimes` returns `false`, a null list and the error text instead of throwing; it waits up to 30 s for a starting prime |
| `KillPrime(processId, ref ctx)` | — | Kills the prime process |
| `GetPrimeView(primeViewModel, ref ctx)` | — | **Deprecated:** `ICamIpcPrimeView` is not implemented and the call returns no object. To start an instance in a prime use `ICamIpcPrimeViewModel.CreateApplication` |

`IIpcHelper.Logger` (read/write) is the `IIpcLogger` used for logging the IPC interaction — see [application.md](application.md#iipclogger).
