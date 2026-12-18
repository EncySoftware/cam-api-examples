# ENCY CAM API Documentation

This documentation is written for Claude instances helping developers write plugins and integrations for ENCY CAM.

## Start here

**What are you building?**

| Task | Where to start |
|---|---|
| In-process plugin (DLL loaded by ENCY) | [CAMAPI overview](api/overview.md) → [Entry points guide](general/extension-entry-points.md) |
| Standalone external app communicating with ENCY | [CAMIPC overview](ipc/overview.md) → [IPC connection guide](ipc/connection.md) |
| Not sure which API to use | See comparison below |
| **ENCY shows an error or crashes when closing** after my plugin ran — undestroyed-objects dialog, `LostObjects_*.txt`, AV on exit | [COM lifetime → Symptoms](general/com-lifetime.md#symptoms-what-a-missing-using-looks-like) — almost always a missing `using` |

## CAMAPI vs CAMIPC

| | CAMAPI | CAMIPC |
|---|---|---|
| **Deployment** | DLL plugin, loaded by ENCY | Standalone .exe, connects via IPC |
| **Trigger** | User clicks button / lifecycle event | Initiated by external app |
| **Performance** | In-process, direct COM calls | IPC overhead per call |
| **Typical use** | Custom operations, UI extensions, solvers | Automation, integration, testing |
| **Entry point** | `IExtension*` interfaces | `IIpcHelper` → `ICamIpcApplication` |

## Documentation map

### Concepts (read these first)
- [Essentials](general/essentials.md) — the rules every extension follows, one line each, with links to the details; read before writing code
- [Extension entry points](general/extension-entry-points.md) — all 7 plugin types, when to use each, full C# boilerplate
- [COM lifetime management](general/com-lifetime.md) — ComWrapper, Invoke vs InvokeAndWrap, ListComWrapper, MTA, event-handler arguments, and what a forgotten `using` looks like at application shutdown
- [Error handling](general/error-handling.md) — TResultStatus, no-exceptions rule, IExtensionLogger
- [UI patterns](general/ui-patterns.md) — Inspector dialog, modal WPF (STA thread), non-modal WPF + IExtensionLazyUnloadable
- [Theming plugin windows](general/theming-plugin-windows.md) — applying the host palette to your own window; WinForms visual-styles pitfalls, scrollbars, title bar
- [Design rules](general/design-rules.md) — how an extension inside ENCY 3 should look and behave: layout, colours, type, components, wording, checklist

### Writing macros
- [Macros](macros/README.md) — authoring a macro body (`ICamApiMacro.Run`, run context, `MacroParams`, `NotifyMacroStep`). Managing/building/running macros from a host is in [api/application.md](api/application.md#icamapimacromanager) (in-process) and [ipc/application.md](ipc/application.md#icamipcmacromanager) (IPC).

### CAMAPI domain reference
- [Application & singletons](api/application.md) — ICamApiApplication, utilities, macros, events, collections
- [Entry points](api/entry-points.md) — every entry-point interface, IExtensionManager, IExtensionStorage, IExtensionLogger, the data folder of an extension, the license check inside an assembly, tech solvers
- [Project](api/project.md) — ICamApiProject, technologist, tech operations, parts, stages, snapshots, etalon projects
- [Geometry](api/geometry.md) — model tree, entities, faces, curves, mesh, coordinate systems, GeomPicker, sketcher, point snapper, nesting
- [CAD](api/cad.md) — CAD modelling: sketches, DXF / GSF import, extrude, revolve, cut / union / intersect, fillet, chamfer, draft, bodies, sketch on a body face
- [PMI](api/pmi.md) — dimensions, tolerances, datums, roughness, notes and threads of imported models and drawings
- [Feature finder](api/feature-finder.md) — automatic recognition of holes, pockets, fillets, chamfers, planes, edges
- [2.5D features of drawings](api/feature25d.md) — outlines, holes, pockets, windows, slots, bosses, turned features and parts of a drawing, with their levels and annotations
- [Tools & machine](api/tools-machine.md) — machining tools, tool lists, tool assemblies, thread libraries, feeds and speeds, machines, workpiece setup, live machine state
- [MachineKit files](api/machine-kit.md) — create, open and edit `.mKit` tool library files and the kit of a registered library: components, connections, parameters, plug and sockets with their placement, models and recognition
- [NC & simulation](api/nc-simulation.md) — NCMaker, Simulator, CLDReceiver, model formers and their items, reading the workpiece back (primitive size and position, bounding box), TechOperationSolver
- [Simulation scene](api/simulation-scene.md) — what the simulation shows as meshes, polylines and node matrices, for a renderer outside ENCY
- [Probing](api/probing.md) — probing operations: measuring cycles, their geometry, actions and templates
- [PLM](api/plm.md) — writing a PLM extension, PLM connections, project upload, tools from PLM
- [UI](api/ui.md) — main form, viewport, view cube, dialogs, SimplePropIterator, CamApiInspectorWindow, the inspector inside your own window, context menus
- [UI automation](api/ui-automation.md) — read and drive the ENCY interface as a user does: element tree, snapshots, actions, operations, watches and events
- [Running works](api/running-works.md) — long works ENCY is running (toolpath calculation, simulation, material removal graph): their list, state, progress and cancellation

### CAMIPC domain reference
- [Connection](ipc/connection.md) — DLL loading, IIpcHelper, TExecuteContext, long-running work, event listeners
- [Application](ipc/application.md) — ICamIpcApplication, paths, extension manager, logger, XmlProp
- [Project](ipc/project.md) — differences from CAMAPI project domain
- [Geometry](ipc/geometry.md) — differences from CAMAPI geometry domain
- [CAD](ipc/cad.md) — differences from CAMAPI CAD domain
- [PMI](ipc/pmi.md) — differences from CAMAPI PMI
- [Feature finder](ipc/feature-finder.md) — differences from CAMAPI feature-finder domain
- [Tools & machine](ipc/tools-machine.md) — differences from CAMAPI tools domain
- [MachineKit files](ipc/machine-kit.md) — differences from CAMAPI MachineKit files
- [NC & simulation](ipc/nc-simulation.md) — differences from CAMAPI NC domain
- [Simulation scene](ipc/simulation-scene.md) — differences from CAMAPI simulation scene
- [UI](ipc/ui.md) — main form, viewport, view cube, PrimeView, PrimeViewModel
- [UI automation](ipc/ui-automation.md) — differences from CAMAPI UI automation: deadlines, the prime, CAM tabs and start page providers, reconnection
- [Running works](ipc/running-works.md) — differences from CAMAPI running works
- [Extra](ipc/extra.md) — CloudsApp, FunctionalTest, Extension.PLM
- [Macros — record & save over IPC](ipc/macros.md) — MacroManager → builder → commands, recording lifecycle, command schema, guard cases

## Key patterns (quick reference)

### Minimal CAMAPI plugin
```csharp
// 1. Implement IExtension + chosen entry point interface
public class MyPlugin : IExtension, IExtensionUtility {
    public IExtensionInfo? Info { get; set; }

    public void Run(IExtensionUtilityContext context, out TResultStatus resultStatus) {
        resultStatus = default;
        try {
            using var appCom = ComWrapper.Create(context.CamApplication);
            using var projectCom = appCom.GetActiveProject();
            // your logic here
        } catch (Exception e) {
            resultStatus.Code = TResultStatusCode.rsError;
            resultStatus.Description = e.Message;
        }
    }
}

// 2. Describe it in the library's *.settings.json (see general/extension-entry-points.md for the format)
```

### Minimal CAMIPC connection
```csharp
// Load CAMIPC.Helper.Cam.dll and take a running ENCY. The full code, the choice of the instance
// and the release order of the helper and its DLL are in ipc/connection.md
var helperDllPtr = NativeLibLoader.LoadDll(helperPath, out var loadResult);
var createHelper = NativeLibLoader.GetProc<CreateHelperDelegate>(helperDllPtr, "CreateHelper");
var helperCom = new ComWrapper<IIpcHelper>(createHelper());
using var instancesCom = helperCom.GetRunningCamAppList();
using var appCom = instancesCom.GetApplication(0);   // pick by IsAlive() / IsWindowed() / process id
using var projectCom = appCom.Project();
```

### COM lifetime rule
```csharp
// Always use 'using' — never store COM objects in fields without explicit lifetime control
using var projectCom = appCom.GetActiveProject();   // correct
var project = appCom.GetActiveProject();             // WRONG — leaks COM reference
```
`ComWrapper<T>` has no finalizer: an undisposed wrapper is never released, and the host reports it (or crashes) when ENCY closes — see [Symptoms](general/com-lifetime.md#symptoms-what-a-missing-using-looks-like).
