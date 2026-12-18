# Simulation Scene — CAMAPI Reference

> Read what the simulation of a project shows — machine nodes, tools and their holders, parts, workpieces, fixtures, the machining result and the toolpath trace — as triangle meshes, polylines and per-frame node matrices, to draw it in a renderer outside ENCY. The scene only reads: playing, resetting and checking the simulation stay with `ICamApiSimulator` ([nc-simulation.md](nc-simulation.md#icamapisimulator--machining-simulation)).

**Namespace:** `CAMAPI.SimulationScene`
**Helper:** `SimulationSceneHelper` (`CAMAPI.DotnetHelper`), including the accessor `AsSimulationScene` on `ComWrapper<ICamApiProject>`
**Over IPC:** the same API with the same helper names and a few differences — see [`../ipc/simulation-scene.md`](../ipc/simulation-scene.md)

---

## Table of Contents

1. [How the scene works](#1-how-the-scene-works)
2. [Getting the scene](#2-getting-the-scene)
3. [ICamApiSimulationScene](#3-icamapisimulationscene)
4. [Scene objects](#4-scene-objects)
5. [Coordinates, nodes and matrices](#5-coordinates-nodes-and-matrices)
6. [Events and frames](#6-events-and-frames)
7. [Enum reference](#7-enum-reference)
8. [Full example](#8-full-example)
9. [Errors](#9-errors)
10. [Pitfalls](#10-pitfalls)

---

## 1. How the scene works

- The scene is a separate object of the application, fetched by `QueryInterface` from `ICamApiProject`. A null result means the project has no scene. The scene does not lead back to the project through `QueryInterface`.
- It shows projects in millimetres simulated on one channel.
- **Objects exist only while a handler is registered.** `SceneObjectCount` is `0` until the first `RegisterHandler`, which makes the scene collect the objects; they are dropped soon after the last handler is unregistered. Register a handler first and read the objects when it gets `SimulationSceneChanged`.
- **Generation.** It grows each time the objects are collected again: another machine, setup, workpiece, part, fixture, tool or toolpath, or a reset of the simulation. No other scene of the application has had or will have the same generation, except `0`, the generation of a scene whose objects are not collected yet. The index of an object is valid within one generation only; its `Id` names it across generations.
- Within one generation objects are only appended and an index always names the same object. The points of the toolpath trace are only appended too.
- **Revision.** Each object has one; it grows each time the content of the object changes. Frames name the changed objects with their new revision.
- **Snapshot.** An object returned by `GetSceneObject` describes the state at the moment of the call: all its properties and its content. A later change of the object does not show in it; call `GetSceneObject` again.
- **Frames.** While the simulation plays, a registered handler gets frames: the world matrices of the nodes and the list of changed objects. A frame carries no content of objects: the client reads the content itself and gets the latest state.

---

## 2. Getting the scene

```csharp
using CAMAPI.DotnetHelper;
using CAMAPI.SimulationScene;

using var applicationCom = ComWrapper.Create(context.CamApplication);
using var projectCom = applicationCom.GetActiveProject();
using var sceneCom = projectCom.AsSimulationScene();   // ComWrapper<ICamApiSimulationScene>
if (sceneCom.IsNull)
    throw new InvalidOperationException("The project has no simulation scene");
```

| Helper method | Returns | Description |
|---|---|---|
| `AsSimulationScene()` on `ComWrapper<ICamApiProject>` | `ComWrapper<ICamApiSimulationScene>` | The scene of the project; a null wrapper (`IsNull`) when the project has no scene |

A registered handler reads the scene through its wrapper after the registering method has returned. Keep that wrapper in a field and dispose it after `UnregisterHandler` — see [§8](#8-full-example).

> **Direct access (IDL):** `ICamApiProject` has no property for the scene; it is a `QueryInterface`: `projectCom.InvokeAndWrap(p => p as ICamApiSimulationScene)`.

---

## 3. ICamApiSimulationScene

| Helper method | Returns | Description |
|---|---|---|
| `Generation()` | `int` | Generation of the scene: grows each time the objects are collected again; unique among the scenes of the application, except `0` (objects not collected yet) |
| `SceneObjectCount()` | `int` | Number of scene objects; `0` while no handler is registered |
| `GetSceneObject(index, generation)` | `ComWrapper<ICamApiSimulationSceneObject>` | Object at `index` (`0 .. SceneObjectCount-1`) of `generation`, as it is at the moment of the call. A null wrapper when the scene has another generation by now. Fails when `index` is out of range of that generation |
| `RegisterHandler(handlerIdent, handler, params events)` | `void` | Register a handler of the scene events. No event names means all of them |
| `UnregisterHandler(handlerIdent)` | `void` | Unregister the handler registered with `handlerIdent`; an unknown `handlerIdent` is ignored |

> **Direct access (IDL):** properties `Generation`, `SceneObjectCount`; `GetSceneObject(Index, Generation)`; `RegisterHandler(HandlerIdent, Handler, Events: IListString, out ResultStatus)`; `UnregisterHandler(HandlerIdent, out ResultStatus)`.

### Reading one generation

`GetSceneObject` takes the generation the client is reading. When the scene has moved to another generation, it returns null instead of an object of the new one, so the objects read with one `Generation` never mix two generations. The client drops what it read of the old generation and reads the scene again after `SimulationSceneChanged`, which comes for every new generation.

### RegisterHandler

- `handler` implements `ICamApiEventHandler` and `ICamApiHandlerSimulationSceneChanged`, `ICamApiHandlerSimulationSceneFrame` or both ([§6](#6-events-and-frames)).
- `events` names the events to get: `"SimulationScene_Changed"`, `"SimulationScene_Frame"`. An empty list means all of them. These are event names, not the interface names or GUIDs that `ICamApiApplication.RegisterHandler` takes.
- Registering a `handlerIdent` again replaces its handler.
- Registration runs on the main thread of the application; called on another thread, it waits for the main thread. The first registration collects the scene objects.
- Fails, leaving nothing registered, when the scene cannot be shown (the project is not in millimetres, the simulation has more than one channel) or its objects cannot be collected.
- Each registered handler has a delivery thread of its own, never the thread the simulation runs on. Its calls come from that thread, in order, so a slow handler holds back neither the simulation nor other handlers.
- Delivery is always asynchronous: `GetAsyncMode` of the handler is not asked.
- A handler whose call fails (raises an error) is unregistered.
- Keep the handler object alive while it is registered.

### UnregisterHandler

After `UnregisterHandler` the scene starts no new call to the handler, except a call its delivery thread was already starting; a call already running finishes. So one more call may come after `UnregisterHandler` returns.

---

## 4. Scene objects

### ICamApiSimulationSceneObject

| Helper method | Returns | Description |
|---|---|---|
| `Id()` | `string` | Identifier, unique within the scene, for example `"machine-3"`, `"part/0"`, `"stock/1/42"`. Names the object across generations |
| `Kind()` | `TCamApiSimulationSceneObjectKind` | What the object is ([§7](#7-enum-reference)) |
| `ParentNodeId()` | `string` | `Id` of the node whose system holds the vertices of the object; empty for a node itself ([§5](#5-coordinates-nodes-and-matrices)) |
| `Color()` | `int` | Color as a 32-bit `$00BBGGRR` value (Delphi `TColor`), without alpha |
| `Revision()` | `int` | Revision of the state this object describes |
| `AsMesh()` | `ComWrapper<ICamApiSimulationSceneMesh>` | Triangles of the object; a null wrapper for an object without triangles |
| `AsPolyline()` | `ComWrapper<ICamApiSimulationScenePolyline>` | The toolpath trace; a null wrapper for an object without a polyline |

- The content comes through `QueryInterface` on the same object and describes the same state as it. `asokPartPlacement` objects have neither a mesh nor a polyline. Check `IsNull` instead of deciding by `Kind`.
- A stock block (`asokStockBlock`) also gives its cells, `ICamApiSimulationSceneStockCells`, to read only what changed — see [below](#icamapisimulationscenestockcells).
- Color channels: red `color & 0xFF`, green `(color >> 8) & 0xFF`, blue `(color >> 16) & 0xFF`.

### ICamApiSimulationSceneMesh

| Member | Returns | Description |
|---|---|---|
| `ReadVertices()` (helper) | `(float[] Coords, float[] Normals)` | X, Y, Z of each vertex and the unit normal of each vertex: 3 floats per vertex in each array |
| `ReadTriangles()` (helper) | `int[]` | Three vertex indices per triangle, counter-clockwise seen from outside |
| `ReadEdges()` (helper) | `float[]` | Edge lines: X, Y, Z of both ends of each line, 6 floats per line, in the system of the vertices |
| `VertexCount`, `TriangleCount`, `EdgeCount` (properties) | `int` | Read through `meshCom.Invoke(m => m.VertexCount)` |

- Vertices are shared by the triangles that meet at them with the same normal, so a smooth surface keeps smooth normals.
- **Edge lines** are the lines ENCY draws over the faces along the edges of the bodies of the object (a machine node, a tool, a holder). `EdgeCount` is `0` and `ReadEdges` returns an empty array for a mesh without them.
- What the helpers call: `CopyVertices(Coords, CoordCapacity, Normals, NormalCapacity)`, `CopyTriangles(Indices, IndexCapacity)` and `CopyEdges(Coords, CoordCapacity)` take `IntPtr` buffers of 32-bit floats or indices; a capacity counts floats or indices, and `Normals` may be `IntPtr.Zero`. They return the size a buffer needs (`3 * VertexCount`, `3 * TriangleCount`, `6 * EdgeCount`) and write only when every passed buffer holds that many; otherwise nothing is written. The pointers are used only during the call.

### ICamApiSimulationScenePolyline

| Member | Returns | Description |
|---|---|---|
| `ReadPoints(first = 0)` (helper) | `(float[] Coords, byte[] RapidFlags)` | Points from the point `first` (`0 .. PointCount`) on: X, Y, Z of each point, and one byte per point — `1` when the move to the point is a rapid move, `0` otherwise |
| `PointCount` (property) | `int` | Number of points |

- The trace has one point per simulation step and grows while the simulation plays.
- Within one generation points are only appended: a client that keeps the points it has read passes their number as `first` and copies only the new ones.
- What the helper calls: `CopyPoints(First, Coords, CoordCapacity)` returns `3 * (PointCount - First)`, `CopyRapidFlags(First, Flags, FlagCapacity)` returns `PointCount - First`; the buffer rules are those of the mesh.

### ICamApiSimulationSceneStockCells

Cells of a block of the machining result (`asokStockBlock`): its triangles cell of the stock grid by cell, each cell with the revision of the block in which it last changed. While the simulation plays, a frame changes only the cells the tool touched: a client that keeps the cells it has read takes only those changed since its revision, instead of the whole block from `ICamApiSimulationSceneMesh`. Implemented by the same object as the `ICamApiSimulationSceneObject` of a stock block and fetched from it by `QueryInterface`; it describes the same state as that object. No helper covers it:

```csharp
// A null wrapper for an object that is not a stock block
using var cellsCom = objectCom.InvokeAndWrap(o => o as ICamApiSimulationSceneStockCells);
```

| Member | Returns | Description |
|---|---|---|
| `ClearedRevision` (property) | `int` | Revision in which the block lost all its cells (the stock was taken again); `0` when it never did |
| `CopyChangedCells(SinceRevision, Keys, KeyCapacity, TriangleCounts, CountCapacity)` | `int` | Copies the cells changed after `SinceRevision`: `Keys` gets the 64-bit number of each cell in the stock grid, `TriangleCounts` the number of its triangles as 32-bit integers, `0` for a cell that lost its triangles. Capacities count items. Returns the number of such cells |
| `CopyChangedTriangles(SinceRevision, Coords, CoordCapacity, Colors, ColorCapacity)` | `int` | Copies the triangles of the cells changed after `SinceRevision`, cell after cell in the order of `CopyChangedCells`: `Coords` gets X, Y, Z of the three corners of each triangle as 32-bit floats (9 floats a triangle), counter-clockwise seen from outside, `Colors` the color of each triangle as a 32-bit `$00BBGGRR` value. `Colors` may be `IntPtr.Zero`. `CoordCapacity` counts floats, `ColorCapacity` colors. Returns the number of triangles |
| `CopyChangedEdges(SinceRevision, Alphas, AlphaCapacity)` | `int` | Copies one byte per triangle of the cells changed after `SinceRevision`, in the order of `CopyChangedTriangles`: `0` when the simulation draws no edge line along the triangle, otherwise the opacity of the line along its first side (from its first corner to the second), `1` (faint) to `255`. `AlphaCapacity` counts bytes. Returns the number of triangles |

- Buffer rules are those of the mesh: a method writes only when every passed buffer holds what it returns, and uses the pointers only during the call.
- **Triangle colors.** A triangle has the color the simulation gives the surface cut by an operation; elsewhere, the color of the object.
- **Edge opacity.** The sharper the edge of the surface, the more opaque the line.
- **Keeping the cells.** Keep, per block, the cells by key and the revision they were read at. When a frame names the block with a new revision, read the object again, then:
  1. If your cells are of a revision earlier than `ClearedRevision`, drop them all: the cells changed since such a revision are all the cells the block has.
  2. Read the cells changed since your revision: each replaces the cell of the same key; a cell with `0` triangles has lost them.
  3. Take the `Revision` of the object as the revision of your cells.

```csharp
using System.Runtime.InteropServices;
using CAMAPI.DotnetHelper;
using CAMAPI.SimulationScene;

/// <summary>One changed cell of a stock block: its key, 9 floats and one color per triangle.</summary>
public sealed record StockCell(long Key, float[] Coords, int[] Colors);

/// <summary>Cells of the block changed after sinceRevision; a cell without triangles has lost them.</summary>
static StockCell[] ReadChangedCells(ComWrapper<ICamApiSimulationSceneStockCells> cellsCom, int sinceRevision)
{
    var cellCount = cellsCom.Invoke(c => c.CopyChangedCells(sinceRevision, IntPtr.Zero, 0, IntPtr.Zero, 0));
    var triangleCount = cellsCom.Invoke(c => c.CopyChangedTriangles(sinceRevision, IntPtr.Zero, 0, IntPtr.Zero, 0));
    var keys = new long[cellCount];
    var triangleCounts = new int[cellCount];
    var coords = new float[9 * triangleCount];
    var colors = new int[triangleCount];
    if (cellCount > 0)
    {
        var keysHandle = GCHandle.Alloc(keys, GCHandleType.Pinned);
        var countsHandle = GCHandle.Alloc(triangleCounts, GCHandleType.Pinned);
        var coordsHandle = GCHandle.Alloc(coords, GCHandleType.Pinned);
        var colorsHandle = GCHandle.Alloc(colors, GCHandleType.Pinned);
        try
        {
            var keysPtr = keysHandle.AddrOfPinnedObject();
            var countsPtr = countsHandle.AddrOfPinnedObject();
            var coordsPtr = coordsHandle.AddrOfPinnedObject();
            var colorsPtr = colorsHandle.AddrOfPinnedObject();
            cellsCom.Invoke(c => c.CopyChangedCells(sinceRevision, keysPtr, cellCount, countsPtr, cellCount));
            cellsCom.Invoke(c => c.CopyChangedTriangles(sinceRevision, coordsPtr, coords.Length, colorsPtr, colors.Length));
        }
        finally
        {
            keysHandle.Free();
            countsHandle.Free();
            coordsHandle.Free();
            colorsHandle.Free();
        }
    }

    var result = new StockCell[cellCount];
    var first = 0;
    for (var i = 0; i < cellCount; i++)
    {
        var count = triangleCounts[i];
        result[i] = new StockCell(keys[i], coords.AsSpan(9 * first, 9 * count).ToArray(),
            colors.AsSpan(first, count).ToArray());
        first += count;
    }
    return result;
}
```

---

## 5. Coordinates, nodes and matrices

- Coordinates are in millimetres.
- A **node** is an object with an empty `ParentNodeId`. Its vertices are in its own system, which the frame matrix of the node places in the world. By the descriptions of the kinds, machine nodes, tools and part placements are nodes ([§7](#7-enum-reference)); decide by `ParentNodeId`, not by `Kind`.
- An object with a `ParentNodeId` has its vertices in the system of that node: workpieces, parts, fixtures, the toolpath trace and stock blocks in the system of their `asokPartPlacement` node, a tool holder in the system of its `asokTool` node.
- A frame has one matrix per node, `NodeCount` of them, in the order of the indices of the nodes among the scene objects. The matrix of an object is the matrix of its node (itself, or the node named by `ParentNodeId`).
- A matrix is 16 doubles, row by row, for row vectors: a point `p` goes to the world as `p * M`, the translation is the fourth row. This is the same memory as a column-major matrix for column vectors.
- A node hidden in the frame (a tool not working now) has a matrix of all zeros. Only the tool working in a frame has a non-zero matrix there.

```csharp
// World position of the vertex (x, y, z) of an object whose node has its matrix at m[offset .. offset + 15]
static (double X, double Y, double Z) ToWorld(double[] m, int offset, float x, float y, float z) =>
    (x * m[offset] + y * m[offset + 4] + z * m[offset + 8] + m[offset + 12],
     x * m[offset + 1] + y * m[offset + 5] + z * m[offset + 9] + m[offset + 13],
     x * m[offset + 2] + y * m[offset + 6] + z * m[offset + 10] + m[offset + 14]);
```

---

## 6. Events and frames

| Handler interface | Event name | Method | Comes |
|---|---|---|---|
| `ICamApiHandlerSimulationSceneChanged` | `SimulationScene_Changed` | `SimulationSceneChanged(handlerIdent)` | First call a registered handler gets; then each time the scene gets a new generation |
| `ICamApiHandlerSimulationSceneFrame` | `SimulationScene_Frame` | `SimulationSceneFrame(handlerIdent, frame)` | The simulation has moved on. After `SimulationSceneChanged` the handler also gets a frame with the current position of the machine and the current machining result, without waiting for Play |

### SimulationSceneChanged

The scene has to be read whole: read `Generation`, then `SceneObjectCount` and every object with `GetSceneObject` of that generation, and drop what you read before. It comes when the objects were collected again (another machine, setup, workpiece, part, fixture, tool or toolpath, a reset of the simulation) and their indices changed. When they cannot be collected (the project went to inches, the simulation got a second channel), the new generation has no objects; the scene tries again at the next reset or Play.

### ICamApiSimulationSceneFrame

The frame object stays valid after the call.

| Member | Returns | Description |
|---|---|---|
| `Number` | `int` | Number of the frame; grows from frame to frame |
| `Generation` | `int` | Generation of the scene the frame belongs to |
| `NodeCount` | `int` | Number of node matrices: one per scene object with an empty `ParentNodeId` |
| `ReadNodeMatrices()` (helper) | `double[]` | World matrices of the nodes, 16 doubles per node ([§5](#5-coordinates-nodes-and-matrices)) |
| `ChangedObjectCount` | `int` | Number of objects whose content changed since the previous frame the handler got |
| `ChangedObjectIndex[i]` / `ChangedObjectRevision[i]` | `int` | Index in `GetSceneObject` of a changed object, and the revision it has in this frame |
| `ReadChangedObjects()` (helper) | `(int Index, int Revision)[]` | All changed objects of the frame |
| `Time` | `double` | Milliseconds of a steady clock of ENCY at the moment the simulation was at the pose of the frame |

- `ReadNodeMatrices` and `ReadChangedObjects` extend the raw `ICamApiSimulationSceneFrame`, not a `ComWrapper`: call them on the handler argument, for example `frameCom.Invoke(f => f.ReadNodeMatrices())`.
- Drop a frame whose `Generation` is not the one you read: its indices do not match your objects.
- Read the changed objects with the `Generation` of the frame: a frame left behind by a newer generation then gives a null wrapper instead of foreign objects.
- An index at or above the `SceneObjectCount` you know names a new object of the same generation. `Index` and `Generation` together name an object; its `Id` names it across generations.
- **Frame time.** Frames reach a handler later than the simulation was at their pose, each by its own delay: a client that plays them keeps their spacing by `Time`, read with `frameCom.Invoke(f => f.Time)`. Only the differences between frames of one ENCY instance mean anything.
- What the helper calls: `CopyNodeMatrices(Matrices, MatrixCapacity)` returns `16 * NodeCount` and writes only when the buffer holds that many.

### A busy handler

Frames that come while the handler is busy are merged into one, with the matrices of the latest frame and the changed objects of all of them, each with its latest revision. What waits for a busy handler is one frame of matrices and the list of changed objects, never more than one entry per object.

### Main thread

After a reset of the simulation the objects are collected on the main thread of the application once it is free. A client that waits on the main thread for `SimulationSceneChanged` has to let it process its messages meanwhile, for example with `ProcessMessages()` of the main form (`ApplicationMainFormHelper`).

---

## 7. Enum reference

### TCamApiSimulationSceneObjectKind

Values are only appended at the end: skip an object whose `Kind` you do not know.

| Value | Name | Object |
|---|---|---|
| 0 | `asokMachineNode` | Node of the machine: one moving body. The node `machine-base` is the fixed base |
| 1 | `asokTool` | Cutting tool. Only the tool working in a frame has a non-zero matrix there |
| 2 | `asokWorkpiece` | Initial workpiece of a part, in the system of its `asokPartPlacement` node. Once stock blocks of the same part have triangles, they show the machining result instead. A part simulated on a turning or solid stock gets no stock blocks: its initial workpiece stays all the time |
| 3 | `asokPart` | Model of a part, in the system of its `asokPartPlacement` node |
| 4 | `asokFixture` | Fixture body, in the system of its `asokPartPlacement` node |
| 5 | `asokToolpath` | Trace of the tool point over the played simulation, one point per simulation step, in the system of its `asokPartPlacement` node. Grows while the simulation plays |
| 6 | `asokStockBlock` | Block of the machining result (a cube of cells of the stock grid), in the system of its `asokPartPlacement` node. Changes while the simulation plays; may become empty. Only a part simulated on the voxel stock of milling has stock blocks |
| 7 | `asokToolHolder` | Holder of a tool, in the system of its `asokTool` node |
| 8 | `asokPartPlacement` | Node without geometry that places a part, or the fixtures of a setup, in the machine |

---

## 8. Full example

A copy of the scene kept by one handler: it reads the scene whole on `SimulationSceneChanged`, re-reads the objects a frame names with a new revision, appends only the new points of the toolpath trace, and finds the matrix of each object for drawing.

```csharp
using CAMAPI.Application;
using CAMAPI.DotnetHelper;
using CAMAPI.EventHandler;
using CAMAPI.SimulationScene;

/// <summary>Copy of one scene object: enough to draw it.</summary>
public sealed record SceneItem(string Id, TCamApiSimulationSceneObjectKind Kind, string ParentNodeId,
    int Color, int Revision, float[] Coords, float[] Normals, int[] Triangles, byte[] RapidFlags);

/// <summary>
/// Keeps a copy of the simulation scene. Both events of one handler come in order from its own delivery
/// thread, so the copy needs no lock while only the handler touches it.
/// </summary>
public sealed class SceneMirror : ICamApiEventHandler, ICamApiHandlerSimulationSceneChanged,
    ICamApiHandlerSimulationSceneFrame
{
    private readonly ComWrapper<ICamApiSimulationScene> _sceneCom;
    private readonly SortedDictionary<int, SceneItem> _items = new();
    private int _generation = -1;
    private volatile bool _stopped;

    public SceneMirror(ComWrapper<ICamApiSimulationScene> sceneCom)
    {
        _sceneCom = sceneCom;
    }

    /// <summary>Call before UnregisterHandler: one more call may still come after it.</summary>
    public void Stop()
    {
        _stopped = true;
    }

    // Not asked by the scene: its delivery is always asynchronous
    public bool GetAsyncMode(string interfaceUid) => true;

    public void SimulationSceneChanged(string handlerIdent)
    {
        if (_stopped)
            return;
        try
        {
            _items.Clear();
            _generation = _sceneCom.Generation();
            var count = _sceneCom.SceneObjectCount();
            for (var index = 0; index < count; index++)
            {
                // false: a newer generation already, its own SimulationSceneChanged follows
                if (!ReadItem(index, _generation))
                    return;
            }
        }
        catch (Exception)
        {
            // Log it: an exception leaving the handler unregisters it
        }
    }

    public void SimulationSceneFrame(string handlerIdent, ICamApiSimulationSceneFrame frame)
    {
        if (_stopped)
            return;
        try
        {
            using var frameCom = ComWrapper.Create(frame);
            if (frameCom.Invoke(f => f.Generation) != _generation)
                return;   // its indices belong to another generation

            foreach (var (index, revision) in frameCom.Invoke(f => f.ReadChangedObjects()))
            {
                if (_items.TryGetValue(index, out var known) && known.Revision == revision)
                    continue;
                if (!ReadItem(index, _generation))
                    return;
            }

            Draw(frameCom.Invoke(f => f.ReadNodeMatrices()));
        }
        catch (Exception)
        {
            // Log it
        }
    }

    private bool ReadItem(int index, int generation)
    {
        using var objectCom = _sceneCom.GetSceneObject(index, generation);
        if (objectCom.IsNull)
            return false;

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
                // Points are only appended within a generation: copy the new ones
                _items.TryGetValue(index, out var known);
                var (newCoords, newFlags) = polylineCom.ReadPoints(known?.RapidFlags.Length ?? 0);
                coords = known == null ? newCoords : known.Coords.Concat(newCoords).ToArray();
                rapidFlags = known == null ? newFlags : known.RapidFlags.Concat(newFlags).ToArray();
            }
        }

        _items[index] = new SceneItem(objectCom.Id(), objectCom.Kind(), objectCom.ParentNodeId(),
            objectCom.Color(), objectCom.Revision(), coords, normals, triangles, rapidFlags);
        return true;
    }

    private void Draw(double[] matrices)
    {
        // Nodes are the objects with an empty ParentNodeId, in the order of their indices
        var nodeOffsets = new Dictionary<string, int>();
        foreach (var item in _items.Values)
        {
            if (item.ParentNodeId.Length == 0)
                nodeOffsets[item.Id] = 16 * nodeOffsets.Count;
        }

        foreach (var item in _items.Values)
        {
            if (!Enum.IsDefined(typeof(TCamApiSimulationSceneObjectKind), item.Kind))
                continue;   // a kind added later: not drawn, but still counted among the nodes above
            var node = item.ParentNodeId.Length == 0 ? item.Id : item.ParentNodeId;
            if (!nodeOffsets.TryGetValue(node, out var offset) || offset + 16 > matrices.Length
                || IsHidden(matrices, offset))
                continue;
            // Hand item.Coords, item.Normals, item.Triangles (or item.Coords and item.RapidFlags of the
            // toolpath trace) and the matrix at matrices[offset .. offset + 15] to the renderer
        }
    }

    private static bool IsHidden(double[] matrices, int offset)
    {
        for (var i = 0; i < 16; i++)
        {
            if (matrices[offset + i] != 0)
                return false;
        }
        return true;
    }
}

/// <summary>Registers the mirror on the scene of the active project; dispose it to stop.</summary>
public sealed class SceneMirrorHost : IDisposable
{
    private const string HandlerIdent = "MyExtension.SceneMirror";
    private readonly ComWrapper<ICamApiSimulationScene> _sceneCom;
    private readonly SceneMirror _mirror;

    // Create it on the main thread, for example in IExtensionUtility.Run
    public SceneMirrorHost(ComWrapper<ICamApiApplication> applicationCom)
    {
        using var projectCom = applicationCom.GetActiveProject();
        _sceneCom = projectCom.AsSimulationScene();
        if (_sceneCom.IsNull)
        {
            _sceneCom.Dispose();
            throw new InvalidOperationException("The project has no simulation scene");
        }

        _mirror = new SceneMirror(_sceneCom);
        try
        {
            // No event names: both events. Fails for a project in inches or a simulation on several channels
            _sceneCom.RegisterHandler(HandlerIdent, _mirror);
        }
        catch
        {
            _sceneCom.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        _mirror.Stop();
        _sceneCom.UnregisterHandler(HandlerIdent);
        _sceneCom.Dispose();
    }
}
```

---

## 9. Errors

- The helpers `RegisterHandler` and `UnregisterHandler` throw `Exception` with the ENCY message when ENCY returns `rsError`. A failed `RegisterHandler` leaves nothing registered.
- `GetSceneObject` returns a null wrapper — not an error — when the scene has another generation. An index out of range of that generation fails, and the call throws.
- `ReadVertices`, `ReadTriangles` and `ReadEdges` throw `InvalidOperationException` when the copy returns another size than the size they asked for first.
- A handler method must not let an exception out: a failing call unregisters the handler. Catch inside every handler method ([error-handling.md](../general/error-handling.md)).

---

## 10. Pitfalls

- **Nothing to read before a handler.** `SceneObjectCount` is `0` until a handler is registered; read the objects in `SimulationSceneChanged`.
- **Indices belong to a generation.** After `SimulationSceneChanged` every index may name another object; match objects across generations by `Id`.
- **Inches and several channels.** `RegisterHandler` fails for them. When the project goes to inches or the simulation gets a second channel later, the new generation has no objects until a reset or Play can collect them again.
- **Waiting on the main thread.** After a reset the objects are collected on the main thread once it is free: do not wait there for `SimulationSceneChanged` without processing messages.
- **One more call after `UnregisterHandler`.** Set a stopped flag first and return from every handler method while it is set ([com-lifetime.md](../general/com-lifetime.md#event-handler-arguments)).
- **Unknown kinds still count as nodes.** There is one matrix per object with an empty `ParentNodeId`, whatever its kind: when you skip an object of a kind you do not know, still count it when you match matrices to nodes.
- **Zero matrices.** A hidden node (a tool not working now) has an all-zero matrix; skip it and the objects in its system.
- **Color is BGR.** `Color` is `$00BBGGRR`: red is the low byte.
- **Workpiece and stock blocks.** On the voxel stock of milling, once the stock blocks of a part have triangles they show the machining result instead of its `asokWorkpiece`. On a turning or solid stock there are no stock blocks and the initial workpiece stays all the time.
- **A cleared stock block.** Before merging the changed cells of a block, compare `ClearedRevision` with the revision of the cells you keep: when yours are earlier, drop them all ([ICamApiSimulationSceneStockCells](#icamapisimulationscenestockcells)).
- **A slow handler sees fewer positions.** It does not slow the simulation down, but merged frames carry only the latest matrices.
