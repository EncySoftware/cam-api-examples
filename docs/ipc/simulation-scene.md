# Simulation Scene — ENCY CAM IPC

This document describes the IPC (out-of-process) variant of the simulation scene: a standalone `.exe` reads what
the simulation of a project in a running ENCY instance shows, to draw it in its own renderer.

**Read the CAMAPI reference first:** [`../api/simulation-scene.md`](../api/simulation-scene.md). The objects,
generations, revisions, frames, coordinates and rules are the same; this document covers only the differences.

---

## 1. Overview of IPC differences

| CAMAPI interface | CAMIPC interface |
|---|---|
| `ICamApiSimulationScene` | `ICamIpcSimulationScene` |
| `ICamApiSimulationSceneObject` | `ICamIpcSimulationSceneObject` |
| `ICamApiSimulationSceneMesh` | `ICamIpcSimulationSceneMesh` |
| `ICamApiSimulationScenePolyline` | `ICamIpcSimulationScenePolyline` |
| `ICamApiSimulationSceneFrame` | `ICamIpcSimulationSceneFrame` |
| `ICamApiHandlerSimulationSceneChanged` | `ICamIpcHandlerSimulationSceneChanged` |
| `ICamApiHandlerSimulationSceneFrame` | `ICamIpcHandlerSimulationSceneFrame` |
| `ICamApiSimulationSceneStockCells` | — none: over IPC a stock block is read whole through its mesh |

- **Not over IPC:** `ICamIpcSimulationSceneFrame` has no `Time`, and there are no stock cells
  (`ClearedRevision`, `CopyChangedCells`, `CopyChangedTriangles`, `CopyChangedEdges`).
- **Namespaces:** interfaces are in `CAMIPC.SimulationScene`; the enum `TCamApiSimulationSceneObjectKind` is
  shared with CAMAPI and stays in `CAMAPI.SimulationScene`. Import both. `ComWrapper` is in `CAMAPI.DotnetHelper`.
- **Helper:** `CAMIPC.DotnetHelper.SimulationSceneHelper` has the methods of the CAMAPI helper with the same names
  and results, except:

  | CAMAPI helper | CAMIPC helper |
  |---|---|
  | `GetSceneObject(index, generation)` | `GetSceneObject(index, generation, firstPoint = 0)` — see [§4](#4-reading-objects-and-the-toolpath-trace) |
  | `RegisterHandler(handlerIdent, handler, params events)` | `RegisterHandler(handlerIdent, handler, listener)` — see [§3](#3-handlers-and-listeners) |
  | `ReadPoints(first = 0)` on the polyline | `ReadPoints()` — the points the object carries, from `FirstPoint()` on |
  | — | `FirstPoint()` on the polyline: index of the first point the data carry |

- **TExecuteContext:** `GetSceneObject`, `RegisterHandler` and `UnregisterHandler` take `[in, out] TExecuteContext*`;
  the helpers create the context and throw `Exception` on `rsError`. The properties take no context.
- **GetInstanceId():** every interface except the two handler interfaces adds `GetInstanceId(): string` for IPC
  routing; you do not call it. For an object, its mesh and its polyline it is the `Id` of the scene object; for a
  frame it is made of the frame number; for the scene it identifies the object in ENCY.
- **Data as Base64:** no pointers cross the process boundary. The mesh, the polyline and the frame give their data
  as Base64 text of the same binary layout the CAMAPI copy methods write: `GetVertexData`, `GetNormalData`,
  `GetTriangleData`, `GetEdgeData`, `GetPointData`, `GetRapidFlagData`, `GetNodeMatrixData`. The helpers
  `ReadVertices`, `ReadTriangles`, `ReadEdges`, `ReadPoints` and `ReadNodeMatrices` decode it into the same arrays
  as in CAMAPI. The counts stay properties: `VertexCount`, `TriangleCount`, `EdgeCount` of the mesh, `PointCount`
  and `FirstPoint` of the polyline.
- **One call per object:** `GetSceneObject` brings the whole state and content of the object in one call;
  reading its properties and content afterwards does not go to ENCY. A frame comes whole in the event, too.

---

## 2. Obtaining the scene

The scene is fetched by `QueryInterface` from `ICamIpcProject`; null means the project has no scene. The helper is
`AsSimulationScene()` on `ComWrapper<ICamIpcProject>`.

```csharp
using CAMAPI.DotnetHelper;      // ComWrapper
using CAMAPI.SimulationScene;   // TCamApiSimulationSceneObjectKind
using CAMIPC.DotnetHelper;
using CAMIPC.SimulationScene;   // ICamIpcSimulationScene*

// appCom: ComWrapper<ICamIpcApplication>, see connection.md
using var projectCom = appCom.Project();            // throws when there is no active project
var sceneCom = projectCom.AsSimulationScene();      // ComWrapper<ICamIpcSimulationScene>
if (sceneCom.IsNull)
{
    sceneCom.Dispose();
    throw new InvalidOperationException("The project has no simulation scene");
}
```

**The scene object does not live as long as the project.** ENCY drops it, and with it the registered handlers,
whenever any of its projects is destroyed, not only the project of the scene. The client learns of it only from a
failing call; then it fetches the scene from the project again and registers its handler again.

---

## 3. Handlers and listeners

- `RegisterHandler(handlerIdent, handler, listener)` takes no list of event names. The handler implements
  `ICamIpcEventHandler` and `ICamIpcHandlerSimulationSceneChanged`, `ICamIpcHandlerSimulationSceneFrame` or both.
- `listener` `null` means the default listener ([connection.md](connection.md#icamipceventlistener--subscribing-to-ency-events)).
- The handler methods are called on a thread of the event listener.
- Otherwise registration works as `ICamApiSimulationScene.RegisterHandler`, whose delivery is always asynchronous:
  return `-1` (asynchronous) from `GetTimeOut`.
- A handler whose listener stops answering is unregistered by ENCY, as a CAMAPI handler whose call fails; register
  it again.

```csharp
using CAMAPI.DotnetHelper;
using CAMIPC.EventHandler;
using CAMIPC.SimulationScene;

public sealed class SceneWatcher : ICamIpcEventHandler, ICamIpcHandlerSimulationSceneChanged,
    ICamIpcHandlerSimulationSceneFrame
{
    public int GetTimeOut(string interfaceUid) => -1;   // asynchronous

    public void SimulationSceneChanged(string handlerIdent)
    {
        // Read the scene whole, as in CAMAPI
    }

    public void SimulationSceneFrame(string handlerIdent, ICamIpcSimulationSceneFrame frame)
    {
        using var frameCom = ComWrapper.Create(frame);
        var matrices = frameCom.Invoke(f => f.ReadNodeMatrices());    // 16 doubles per node
        var changed = frameCom.Invoke(f => f.ReadChangedObjects());   // (Index, Revision)[]
    }
}

// Registration: keep the handler in a field while it is registered; null is the default listener
_watcher = new SceneWatcher();
sceneCom.RegisterHandler("MyApp.SceneWatcher", _watcher, null);
```

The frame helpers `ReadNodeMatrices` and `ReadChangedObjects` extend the raw `ICamIpcSimulationSceneFrame`, as in
CAMAPI.

---

## 4. Reading objects and the toolpath trace

`GetSceneObject(index, generation, firstPoint)` returns the object with its whole content, as it is at the moment
of the call; a null wrapper when the scene has another generation by now, as in CAMAPI.

- **firstPoint.** For a polyline the points come from `firstPoint` on (`0 .. PointCount`): a client that keeps the
  points it has read asks only for the new ones. A `firstPoint` outside that range fails the call, as in CAMAPI. It
  is ignored for other objects.
- On `ICamIpcSimulationScenePolyline`, `PointCount` is the number of points of the whole polyline and
  `FirstPoint` the index of the first point the data carry.
- **Large objects.** No single answer of ENCY exceeds a fixed size: a larger object comes in several answers within
  this one call, all of the one state the first answer read. ENCY keeps those answers for a while and only for a
  few objects; when it lets them go before they are read, the call reads the object again by itself, and fails
  only when that happens several times in a row.

The `SceneMirror` of the [CAMAPI full example](../api/simulation-scene.md#8-full-example) works over IPC with the
`ICamIpc*` types, `GetTimeOut` instead of `GetAsyncMode`, and this `ReadItem`:

```csharp
private bool ReadItem(int index, int generation)
{
    // Ask the toolpath trace only for the points not read yet
    _items.TryGetValue(index, out var known);
    using var objectCom = _sceneCom.GetSceneObject(index, generation, known?.RapidFlags.Length ?? 0);
    if (objectCom.IsNull)
        return false;   // a newer generation: its SimulationSceneChanged follows

    var coords = Array.Empty<float>();
    var normals = Array.Empty<float>();
    var triangles = Array.Empty<int>();
    var rapidFlags = Array.Empty<byte>();
    using (var meshCom = objectCom.AsMesh())
    {
        if (!meshCom.IsNull)
        {
            (coords, normals) = meshCom.ReadVertices();
            triangles = meshCom.ReadTriangles();
        }
    }
    using (var polylineCom = objectCom.AsPolyline())
    {
        if (!polylineCom.IsNull)
        {
            var (newCoords, newFlags) = polylineCom.ReadPoints();   // from polylineCom.FirstPoint() on
            var appended = known != null && polylineCom.FirstPoint() > 0;
            coords = appended ? known!.Coords.Concat(newCoords).ToArray() : newCoords;
            rapidFlags = appended ? known!.RapidFlags.Concat(newFlags).ToArray() : newFlags;
        }
    }

    _items[index] = new SceneItem(objectCom.Id(), objectCom.Kind(), objectCom.ParentNodeId(),
        objectCom.Color(), objectCom.Revision(), coords, normals, triangles, rapidFlags);
    return true;
}
```

Here `_sceneCom` is a `ComWrapper<ICamIpcSimulationScene>`.

---

## 5. Pitfalls specific to IPC

- **A scene that fails after another project closed.** ENCY drops the scene and its handlers whenever any of its
  projects is destroyed; fetch the scene from the project again and register again.
- **A listener that stops answering** gets its handler unregistered; register it again.
- **Each `GetSceneObject` is a round trip with the whole content as Base64.** Read again only the objects a frame
  names with a new revision, and ask the toolpath trace only for its new points. A changed stock block comes whole:
  there are no stock cells over IPC.
- Unregister the handler and dispose the scene wrapper before you disconnect from ENCY.
