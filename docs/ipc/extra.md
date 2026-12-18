# Additional IPC Interfaces

This page covers three specialised IPC interface groups that go beyond the core `ICamIpcApplication` API: cloud project integration, functional test automation, and PLM connection management.

All three follow the same general pattern as the core IPC layer: obtain the interface through `ICamIpcApplication` (or a cast thereof), pass `ref TExecuteContext` on every call, and check `ResultStatus` afterwards. Only the PLM manager has a .NET helper (the accessor `appCom.PLMManager()`); the other members are called raw, as below. Connecting and `TExecuteContext` are covered in [connection.md](connection.md).

---

## CAMIPC.CloudsApp — Cloud Project Integration

Defined in: `CAMIPC.CloudsApp.idl`

These interfaces are used by the ENCY cloud service to push cloud-state changes (sharing status, chat notifications, version staleness) into a running ENCY instance over IPC. They are typically consumed by the cloud client process, not by general plugin code.

### ICloudsIpcApplication

Obtained by casting `ICamIpcApplication` to `ICloudsIpcApplication` (if the running instance supports cloud features).

```csharp
using CAMAPI.DotnetHelper;
using CAMAPI.ResultStatus;
using CAMIPC.CloudsApp;
using CAMIPC.ExecuteContext;

// Cast the connected application to ICloudsIpcApplication through the wrapper
// (never against the raw .Instance, which is not safe across the MTA boundary).
// AsInstanceOf returns null when the object does not implement the interface.
using var cloudAppCom = applicationCom.AsInstanceOf<ICloudsIpcApplication>()
    ?? throw new Exception("This ENCY instance does not support cloud integration.");

var ctx = new TExecuteContext();
using var cloudProjectCom = cloudAppCom.InvokeAndWrap(app =>
    app.GetCloudsProject(ref ctx));
if (ctx.ResultStatus.Code == TResultStatusCode.rsError)
    throw new Exception("GetCloudsProject: " + ctx.ResultStatus.Description);
```

`GetCloudsProject` always returns an `ICloudsIpcProject` instance, even if the active project is not currently shared on the cloud.

### ICloudsIpcProject

`ICloudsIpcProject` provides write-only setters that push state from the cloud service into ENCY:

| Method | Description |
|---|---|
| `SetPid(Pid, ref ctx)` | Registers the PID of the cloud client process with ENCY |
| `SetIsShared(IsShared, ref ctx)` | Marks the project as shared (or not) |
| `SetIsOutdated(IsOutdated, ref ctx)` | Signals that a newer version is available on the cloud server |
| `SetHasNewMessages(HasNewMessages, ref ctx)` | Signals that the project has new messages in its chat |
| `SetLastUpdateTime(LastUpdateTime, ref ctx)` | Sets the last update time of the cloud project (`FILETIME`) |

```csharp
ctx = new TExecuteContext();   // a fresh context for the next calls (ctx of the snippet above)

// Tell ENCY the project is now shared
cloudProjectCom.Invoke(p => p.SetIsShared(true, ref ctx));
if (ctx.ResultStatus.Code == TResultStatusCode.rsError)
    throw new Exception(ctx.ResultStatus.Description);

// Tell ENCY there is a newer version on the server
cloudProjectCom.Invoke(p => p.SetIsOutdated(true, ref ctx));
```

> Note: The IDL comment marks `ICloudsIpcApplication` as a temporary interface pending the cloud subsystem's own dedicated IPC mechanism. Treat it as internal API subject to removal in a future version.

---

## CAMIPC.FunctionalTest — Automated Test Runner

Defined in: `CAMIPC.FunctionalTest.idl`

`IIpcFunctionalTest` exposes the operations needed to drive ENCY's built-in functional test infrastructure from an external .NET test harness. It allows starting a new project, importing files, running scenarios defined in `.stjob` files, running toolpath simulation, comparing output against reference ("etalon") files, and generating new reference files. Most of its members carry no comment in the IDL; the descriptions below follow their names.

### Obtaining IIpcFunctionalTest

```csharp
using CAMAPI.DotnetHelper;
using CAMAPI.Generic.List;
using CAMAPI.ResultStatus;
using CAMIPC.ExecuteContext;
using CAMIPC.FunctionalTest;

// Cast the application to IIpcCamAppTests first
using var testAppCom = applicationCom.AsInstanceOf<IIpcCamAppTests>()
    ?? throw new Exception("This ENCY instance does not expose the test interface.");

var ctx = new TExecuteContext();
using var testCom = testAppCom.InvokeAndWrap(a => a.CreateFunctionalTest(ref ctx));
if (ctx.ResultStatus.Code == TResultStatusCode.rsError)
    throw new Exception("CreateFunctionalTest: " + ctx.ResultStatus.Description);
```

### IIpcFunctionalTest API

```csharp
// Close the current project without saving and load a new empty one
testCom.Invoke(t => t.NewProject(ref ctx));

// Import a file
testCom.Invoke(t => t.Import(@"C:\TestData\Part1.igs", ref ctx));

// Run the scenario of a .stjob file
testCom.Invoke(t => t.Run(@"C:\TestData\Scenarios\FaceMilling.stjob", ref ctx));
if (ctx.ResultStatus.Code == TResultStatusCode.rsError)
    throw new Exception("Scenario failed: " + ctx.ResultStatus.Description);

// Simulate the entire toolpath
testCom.Invoke(t => t.SimulateAll(ref ctx));

// Generate a new etalon (reference output) at the given path
testCom.Invoke(t => t.MakeEtalon(@"C:\TestData\Etalons\FaceMilling", ref ctx));

// Compare current output against the etalon; IgnoreItems (IListString*) names the items to leave out
IListString? ignoreItems = null; // none here
testCom.Invoke(t => t.CompareEtalon(@"C:\TestData\Etalons\FaceMilling", ignoreItems, ref ctx));
if (ctx.ResultStatus.Code == TResultStatusCode.rsError)
    throw new Exception("Etalon mismatch: " + ctx.ResultStatus.Description);
```

Additional methods:

| Method | Purpose |
|---|---|
| `SetMultiprocessorMode(MultiprocessorMode, ref ctx)` | Turn the multiprocessor mode on/off |
| `SetSimulationByGCode(SimulationByGCode, ref ctx)` | Turn simulation by G-code on/off |
| `ResetSimulation(ref ctx)` | Reset the simulation |
| `SimulateAllSmooth(ref ctx)` | Run the smooth simulation of everything |
| `RunScript(ScriptPath, ref ctx)` | Run a script file inside ENCY |
| `SaveStcx(ref ctx)` | Save the current project as `.stcx` |
| `CompareEtalonSources(EtalonPath, IgnoreItems, ref ctx)` | Compare the etalon sources with the generated sources |
| `CheckActiveProjectHasNoIncorrectChars(ref ctx)` | Check that the active project has no incorrect characters |

The methods of the snippet above: `NewProject(ref ctx)`, `Import(ImportFilePath, ref ctx)`, `Run(TestPath, ref ctx)` (`TestPath` is the path to the `.stjob` file), `SimulateAll(ref ctx)`, `MakeEtalon(EtalonPath, ref ctx)`, `CompareEtalon(EtalonPath, IgnoreItems, ref ctx)`.

### Typical Test Harness Pattern

```csharp
public static void RunTest(ComWrapper<ICamIpcApplication> applicationCom, string stjobPath, string etalonPath)
{
    using var testAppCom = applicationCom.AsInstanceOf<IIpcCamAppTests>()
        ?? throw new Exception("Test interface not available.");

    var ctx = new TExecuteContext();
    using var testCom = testAppCom.InvokeAndWrap(a => a.CreateFunctionalTest(ref ctx));
    Check(ctx, "CreateFunctionalTest");

    testCom.Invoke(t => t.NewProject(ref ctx));
    Check(ctx, "NewProject");

    testCom.Invoke(t => t.Run(stjobPath, ref ctx));
    Check(ctx, $"Run({Path.GetFileName(stjobPath)})");

    testCom.Invoke(t => t.SimulateAll(ref ctx));
    Check(ctx, "SimulateAll");

    testCom.Invoke(t => t.CompareEtalon(etalonPath, null, ref ctx));
    Check(ctx, "CompareEtalon");
}

private static void Check(TExecuteContext ctx, string step)
{
    if (ctx.ResultStatus.Code == TResultStatusCode.rsError)
        throw new Exception($"{step} failed: {ctx.ResultStatus.Description}");
}
```

---

## CAMIPC.Extension.PLM — PLM Connection Management

Defined in: `CAMIPC.Extension.PLM.idl`

`IIpcPLMManager` is the IPC mirror of CAMAPI's `IPLMManager`: it lets an external process find the PLM integration connections registered in a running ENCY instance. PLM connections link ENCY projects to external Product Lifecycle Management systems through PLM extensions. The CAMAPI side and the PLM members of the other interfaces are described in [../api/plm.md](../api/plm.md#7-ency-side-iplmmanager-and-iplmapplication).

### Obtaining IIpcPLMManager

`ICamIpcApplication.GetPLMManager(ref ctx)`; helper `appCom.PLMManager()` (throws on `rsError`):

```csharp
using CAMAPI.DotnetHelper;
using CAMAPI.ResultStatus;
using CAMIPC.DotnetHelper;
using CAMIPC.ExecuteContext;
using CAMIPC.Extension.PLM;

using var plmManagerCom = applicationCom.PLMManager();
```

### IIpcPLMManager API

| Method | Description |
|---|---|
| `GetInstanceId() → string` | IPC instance identifier of this PLM manager (used in IPC messages) |
| `FindFirstConnectionByExtensionType(ExtensionTypeId, ref ctx) → string` | The first connection of the given PLM extension type, as a connection id |
| `GetConnectionsByExtensionType(ExtensionTypeId, ref ctx) → string` | The connections of the given PLM extension type. CAMAPI returns an `IPLMConnectionsList`; over IPC the list comes back as one string, whose format the IDL does not describe |
| `FindConnectionsByParameter(ExtensionTypeId, ParameterId, Value, ref ctx) → string` | The connections of the given PLM extension type whose connection parameter `ParameterId` equals `Value`, compared ignoring case; only connection parameters are searched, login parameters never are. Lets an external caller pick the connection by what it knows (for example the name of the PLM database) instead of the connection name configured on this machine. CAMAPI returns an `IPLMConnectionsList` ([`IPLMManager`](../api/plm.md#iplmmanager)); over IPC the names of the connections come back in one string, separated by `;` |

```csharp
// plmExtensionTypeId: the id of the PLM extension
var ctx = new TExecuteContext();
string connectionId = plmManagerCom.Invoke(m =>
    m.FindFirstConnectionByExtensionType(plmExtensionTypeId, ref ctx));
if (ctx.ResultStatus.Code == TResultStatusCode.rsError)
    throw new Exception("FindFirstConnectionByExtensionType: " + ctx.ResultStatus.Description);

if (string.IsNullOrEmpty(connectionId))
    throw new Exception("No connection of this PLM extension in this ENCY instance.");
```

Finding the connections by a parameter of the connection — there is no helper, so the call is raw:

```csharp
// parameterId: a connection parameter of the PLM extension; value: the value the connection must have
string names = plmManagerCom.Invoke(m =>
{
    var executeContext = new TExecuteContext();
    return (m.FindConnectionsByParameter(plmExtensionTypeId, parameterId, value, ref executeContext),
        executeContext.ResultStatus);
});   // throws on rsError
string[] connectionNames = names.Split(';', StringSplitOptions.RemoveEmptyEntries);
```

The `ExtensionTypeId` parameter is the unique identifier string registered by the PLM extension plugin in ENCY's extension registry (the `id` of its description, `IExtensionTypeInfo.Id`). It is defined by the PLM extension author and documented in that extension's specification.

The connection id is what the PLM methods of the application take: `ICamIpcApplication.OpenProjectFromPLM(PLMItemId, ConnectionId, ref ctx)` and `ImportToolsFromPLM(ExtensionTypeId, ItemIds, ConnectionId, OperationID, ref ctx)` (helpers `appCom.OpenProjectFromPLM(plmItemId, connectionId)` and `appCom.ImportToolsFromPLM(extensionTypeId, itemIds, connectionId = "", operationID = "")`) — see [application.md](application.md#remote-application-methods-require-texecutecontext). With an empty `ConnectionId`, `ImportToolsFromPLM` uses the only connection of the extension type and fails when there are several.
