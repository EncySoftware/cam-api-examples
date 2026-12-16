# ExtensionOperationWeldSeamNet usage example

This example demonstrates an extension operation with weld seams in its job assignment: the operation gets the **Weld seam** button of the Welding 5D/6D job assignment, the button adds a seam on every chain of the selected edges, and the solver builds the toolpath from the seams.

The example needs SDK `EncySoftware.CAMAPI.Sdk.Net` 3.0.23 or newer, the first version whose ENCY supports the weld seam in an extension operation: in older ENCY builds the button adds nothing.

# How it works

1. `InitSolver` registers `WeldSeamJobAssignment` on the operation with `RegisterHandler`. The handler implements `ICamApiHandlerTechOperationInitModelFormers`: ENCY calls its `InitModelFormers(ModelFormer)` with the job assignment of the operation every time it initializes it — when the operation is created and when it is loaded with a project. `FinalizeSolver` unregisters the handler.
2. `InitModelFormers` passes a callback `ICamApiModelFormerMakeSupportedItems` to `MakeSupportedItems` of the job assignment. Its `MakeSupportedItems(Items)` declares the weld seam among the supported items:

   ```csharp
   items.AddItem("WeldSeam", new Guid("{2885DB62-016F-4027-9758-47E875A5B970}"), "TWeldSeamModelItem",
       "Weld seam", "", "", true, null);
   ```

   The arguments are the id of the button, the type and the type name of the item — the weld seam of the Welding operations, the caption, the hint, the icon file, `AllowDoubleItems` and the XML properties of the item.
3. The job assignment of the operation gets the **Weld seam** button. As in Welding 5D/6D, it adds a seam on every chain of the selected edges. From the API the same button is `AddSupportedItemsSelected`; it returns all the seams it added:

   ```csharp
   using var seamsCom = jobAssignmentCom.AddSupportedItemsSelected(
       new Guid("{2885DB62-016F-4027-9758-47E875A5B970}"), "WeldSeam");
   ```

4. `MakeWorkPath` reads the seams from `ModelFormerJobAssignment` of the operation in `WeldSeam.ReadAll`. Every seam is `ICamApiWeldSeamModelItem` (`AsWeldSeamItem()`) and `ICamApiCurve5DModelItem` at the same time: `StartPoint`, `StartNormal`, `StartTangent`, `EndPoint`, `EndNormal`, `EndTangent`, `Height` and the curve itself, `Curve`. The curve is `ICamApiCurve5D` and `ICamApiCurve` at once; `Curve5DHelper` reads both: `QntP`, `KnotPoint`, `TMin`, `TMax`, `Get_Point5D`. The example takes the knot points `KnotPoint[0..QntP]`.
5. For every seam the toolpath has a comment with the caption of the seam, a rapid move above the first knot point, an engage move to it, working moves through all the knot points and a retract above the last one. The tool axis is `StartNormal` of the seam all the way: the normal of `Get_Point5D` lies in the plane of the curve and does not fit as a tool axis. The distance above the seam is the **Approach distance** parameter of the operation.

A closed seam, a circle for example, has `StartPoint` equal to `EndPoint`, so a pass from the start to the end degenerates into a point; the pass along the knot points goes round the whole seam. It starts at the start of the curve, `t = 0`, which is not always `StartPoint` of the seam.

Some parameters of a seam come from its operation, as in Welding:

- `Height` of a seam is half the length of the tool of the operation.
- `StartTangent` depends on the tolerance of the operation (`RealTolerance`): the curve of the seam is approximated with it.
- The passes of the seam — `MultipassOverrideEnabled`, `PassesCount`, `GetPass` of `ICamApiWeldSeamModelItem` — are there too; the example does not use them.

Rules the example follows:

- The handler is synchronous: `GetAsyncMode` returns false. ENCY refuses an asynchronous handler of the job assignment.
- `InitModelFormers` and `MakeSupportedItems` return no result status: their errors go to the ENCY log, an exception never leaves them. The other methods ENCY calls return errors in `TResultStatus`.
- Every COM object is wrapped in `ComWrapper` and disposed before the method returns. The one exception is the operation: the solver keeps it from `InitSolver` to `FinalizeSolver` to unregister the handler.
- A COM object that ENCY passes as a parameter of a method — `cldFormer`, `techOperation`, the context, the job assignment, the supported items — goes into `ComWrapper.Adopt`, not `ComWrapper.Create`. `Adopt` releases the RCW the parameter came in, so the object lives exactly as long as the wrapper. With `Create` the garbage collector releases that RCW later, and a Debug ENCY stops with "the last reference to this kernel object was released by the .NET garbage collector". The properties of the context are read with `InvokeAndWrap`. `Create` stays only for the own callback object of the example.

# How to build

1. Compile this project with **"./commands/build.cmd"** or menu **"Terminal/Run build task"** in VSCode.
2. Install the extension on the CAM start page: open **Extensions**, switch to **Manage** at the top, click **Install from file** on the right and select the file **bin/Debug/ExtensionOperationWeldSeamNet.settings.json**.
3. Restart ENCY.
4. Create a project on a welding robot, import a part and add the new "**Weld seam .NET**" operation from the "Welding" section of the New operation window.
5. Select edges of the part, press **Weld seam** in the job assignment of the operation and calculate the operation. The toolpath passes every seam along its curve.
