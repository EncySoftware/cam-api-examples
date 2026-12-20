# ExtensionOpenProjectAsTemplate usage example

This example demonstrates a utility extension that opens a project file as a template: an example project, a company template or any `.stcp`. The project gets the content of the file, but **Save** asks for a new path and does not write over the file. It uses `ICamApiApplication.OpenProjectFile` and `ICamApiProject.DetachFromFile`.

The example uses SDK `EncySoftware.CAMAPI.Sdk.Net` 3.0.25-dev.12 and needs an ENCY develop build of that SDK or newer.

# How it works

`ExtensionOpenProjectAsTemplate.Run` wraps `context.CamApplication` in `ComWrapper` and goes in three steps:

1. **The file.** `UIDialogs.CreateHelper()` gives the dialogs helper; its `SelectFileDialog` asks for a project file and starts in the folder of the example projects, `applicationCom.Paths().ExamplesFolder()`. An empty answer means the user cancelled.
2. **Opening.** `applicationCom.OpenProjectFile(fileName, "", addToReOpen: false)` opens the file in place of the current project; the empty snapshot name opens the project itself, and `false` leaves the list of recent projects unchanged, so the template does not get there.
   - When the current project has unsaved changes, ENCY asks whether to save them, as when the user opens a project.
   - **Cancel** is no error: the current project stays open, and the call returns `TCamApiOpenProjectResult.oprCancelledByUser`. The utility then ends without a message, as when the user cancels the file selection.
   - Any other reason the project is not opened, such as a missing file, is an error: the helper throws, and the example shows the reason in a warning and stops.
   - In the console application, and in a `/JOB_MODE` run, ENCY closes the current project without saving and asks nothing.
3. **Detaching.** `projectCom.DetachFromFile()` breaks the link of the project with its file:
   - the project becomes a new project with the content of the file;
   - `FilePath()` becomes empty;
   - **Save** asks for a path in the projects folder and does not write over the file;
   - the file itself stays as it is.

   While the project is being saved, the call ends with an error, also from the handlers of the save events. From a handler of the project load it works, so an extension may detach every project of some kind right as it opens.

A message box shows the file and `FilePath` before and after `DetachFromFile`:

```
The project is opened as a template:
C:\...\Examples\Part.stcp

FilePath before DetachFromFile: C:\...\Examples\Part.stcp
FilePath after DetachFromFile: empty

Save asks for a path in the projects folder and does not write over the file.
```

Every wrapper is disposed with `using`. An exception goes to `resultStatus` as `rsError`: an exception must never leave a method that ENCY calls.

# How to build

1. Compile this project with **"./commands/build.cmd"** or menu **"Terminal/Run build task"** in VSCode.
2. Install the extension on the CAM start page: open **Extensions**, switch to **Manage** at the top, click **Install from file** on the right and select the file **bin/Debug/ExtensionOpenProjectAsTemplateNet.settings.json**.
3. Restart ENCY.
4. In the utilities list (the **Utilities** button on the top panel or **Ctrl+Shift+E**), select "**Open a project as a template (C#)**" and select an example project. The project opens, and the message box shows that its `FilePath` is empty. **Save** then asks for a new path.
5. Change the project and run the utility again: ENCY asks whether to save the changes. **Cancel** keeps the project open, and the utility ends without a message.
