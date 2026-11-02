# WeldingWorkflowNet — robot welding workflows

Utility extension with two full workflows on the Motoman MA1440 robot welding cell:
seam welding along an edge of a part and spot welding of a sheet lap joint. Each
workflow creates a new project, builds the welding operation through the CAM API,
calculates the toolpath, runs machining simulation and reports any error of these
steps through the utility result status.

## Seam welding workflow

1. Create a new project and set the `MotomanMA1440` cell as its machine.
2. Import the bundled `Data/Part1.igs` into the `Part` group.
3. Stand the part on the table plane. `Part1.igs` takes z −65..0, so the part node is
   shifted up with `ICAMAPIGeometryModel.Transform` until the lowest point of its bound
   box is at Z = 0. X and Y are kept.
4. Mount the part on the rotary table of the cell: `ICamApiWorkpieceSetup.MachineSideConnectorIndex = 1`.
   The model origin lands on the table.
5. Create a `TWeldingOp5D` operation. It keeps its default welding tool.
6. Select the edge `Part\Part1.igs\Edge{Face11,Face7}` and add it to the job assignment
   as a weld seam: `AddSupportedItemsSelected` with the `TWeldSeamModelItem` GUID and
   the `WeldSeam` item id.
7. Turn on the multi-pass override of the seam and set a single root pass on the seam
   through `ICamApiWeldSeamModelItem`.
8. Switch the normal interpolation of the seam to linear:
   `ICamApiCurve5DModelItem.InterpolationMode = aimLinear`.
9. Calculate the toolpath and fast-simulate the project.

## Spot welding workflow

1. Create a new project on the same cell.
2. Import the bundled `Data/LapJoint.stl`: two 3 mm sheets, the lower one at x 0..120,
   the upper one at x 80..200, both y 0..60, overlapping at x 80..120.
3. Mount the part on the rotary table, as above. The sheets already start at z = 0, so the
   table plane step leaves them where they are.
4. Create a `TPointWeldingOp` operation.
5. Give the operation a 5 × 5 mm tool: save a resized copy of its default tool
   (`ToolSection.Tools(0)`) as a `.sc12tool` file and import it for the operation with
   `ICamApiApplication.ImportToolsFromFile`.
6. Get the job assignment as `ICamApiModelFormerWithPointWeldingItems` and set the point
   template: clearance along the gun axis 30 mm, approach and return off.
7. Build the chain weld → move → weld → move → weld with `AddWeldItemAfter` /
   `AddMoveItemAfter`. The spots lie on top of the overlap (x = 88 / 100 / 112, y = 30,
   z = 6), the move points 40 mm above it. Each point is placed by its `Matrix`; the local
   Z axis of the matrix is the gun axis.
8. Calculate the toolpath and fast-simulate the project.

## Notes on the welding API

- The point template (`ClearanceXxx`, `EngageXxx`, `RetractXxx`, `FixVX`) is copied into
  a weld point when the point is created. Set it before adding the points.
- Add the points in order with `AddXxxAfter`. `AddXxxBefore` cannot insert a point in
  front of the first one. To start an empty chain pass `null` to `AddWeldItemAfter`.
- Setting `ICamApiPointWeldingWeldItem.Matrix` / `ICamApiPointWeldingMoveItem.Matrix`
  recalculates the robot axes of the point. Older CAM builds keep the axes the point got
  when it was created, and the robot moves to the wrong place between the spots — use a
  build where the setter recalculates them.
- Do not resize the operation tool through `XMLProp` and `LoadFromXmlProp`: the XML of the
  operation changes, but a new operation keeps the tool it calculates with, and the points
  get robot axes for the old tool length. Import a tool file for the operation with
  `ImportToolsFromFile` instead, and do it before adding the points: their axes are
  calculated when they are placed.
- Select exactly the edge of the seam before `AddSupportedItemsSelected`: without a
  selected edge the operation shows a modal message instead of returning an error.
- A new weld seam gets the "Relative to curve" normal interpolation from the core. On the
  closed edge of `Part1.igs` that mode welds only half of the circle, and the robot runs
  out of its axis limits. Linear interpolation goes all the way round.
- `ICamApiProjectCurveModelItem.Compensated` has no effect on a weld seam that is not a
  5D curve, so the example does not set it.
- `D` of a `TST3DMatrix` is the homogeneous [4,4] term; set it to 1.

## Build

Compile this project with **"./commands/build.cmd"** or menu **"Terminal/Run build task"**
in VSCode. `commands/pack.cmd` creates `bin/Release/WeldingWorkflowNet.dext` with the dll,
the settings file and the `Data` folder.

## Register and run

1. Install the extension on the CAM start page: open **Extensions**, switch to **Manage**
   at the top, click **Install from file** on the right and select the file
   **bin/Debug/WeldingWorkflowNet.settings.json** or the `.dext`.
2. In the utilities list (the **Utilities** button on the top panel or **Ctrl+Shift+E**),
   select **Seam welding workflow** or **Spot welding workflow**. The workflow leaves the
   project in the simulation work mode.
