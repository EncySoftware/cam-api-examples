# ENCY CAM API — Plugin Development Overview

## What is CAMAPI?
CAMAPI is the in-process plugin API. Your plugin (DLL) is loaded by ENCY and called at specific injection points. Plugins can be written in .NET, C++, or Delphi.

## Quick Start
1. Choose your entry point → [Extension Entry Points](../general/extension-entry-points.md)
2. Implement `CAMAPI.ExtensionFactory` class
3. Register your library via JSON config

## Documentation Map
| Topic | File |
|---|---|
| Choosing injection point | [general/extension-entry-points.md](../general/extension-entry-points.md) |
| Extension system (IExtensionManager) | [api/entry-points.md](entry-points.md) |
| Project, Technologist, Operations | [api/project.md](project.md) |
| Geometry (model, import, B-rep, sketcher) | [api/geometry.md](geometry.md) |
| CAD modelling (sketch, extrude, revolve, cut, fillet) | [api/cad.md](cad.md) |
| PMI (dimensions, tolerances, notes, threads) | [api/pmi.md](pmi.md) |
| Feature recognition (holes, pockets, …) | [api/feature-finder.md](feature-finder.md) |
| 2.5D features of drawings | [api/feature25d.md](feature25d.md) |
| Tools & Machine | [api/tools-machine.md](tools-machine.md) |
| MachineKit files (`.mKit` tool libraries) | [api/machine-kit.md](machine-kit.md) |
| NC Generation & Simulation, model formers, reading the workpiece back | [api/nc-simulation.md](nc-simulation.md) |
| Simulation scene for an outside renderer | [api/simulation-scene.md](simulation-scene.md) |
| Probing Operations (measuring cycles) | [api/probing.md](probing.md) |
| PLM integration | [api/plm.md](plm.md) |
| Application, Events, Logger | [api/application.md](application.md) |
| Macros (record, build, replay) | [api/application.md](application.md#icamapimacromanager) · [macros/](../macros/README.md) |
| UI (dialogs, viewport, custom 3D rendering) | [api/ui.md](ui.md) |
| UI automation (drive the ENCY interface as a user) | [api/ui-automation.md](ui-automation.md) |
| Running works (state, progress, cancellation) | [api/running-works.md](running-works.md) |
| COM lifetime (.NET) | [general/com-lifetime.md](../general/com-lifetime.md) |
| Error handling | [general/error-handling.md](../general/error-handling.md) |
| UI patterns (.NET) | [general/ui-patterns.md](../general/ui-patterns.md) |

## Key Concepts
- All COM objects must be wrapped in `ComWrapper<T>` with `using` — see [com-lifetime.md](../general/com-lifetime.md)
- Never throw exceptions across COM boundary — use `TResultStatus` — see [error-handling.md](../general/error-handling.md)
- Entry point determines what context you receive — see [extension-entry-points.md](../general/extension-entry-points.md)
