# ExtensionWelcome usage example

This example demonstrates a global extension that greets the user with a notification once the ENCY main window is on the screen: on the first start of ENCY in the profile of the user, and when ENCY of another version than at the previous start runs in the profile. It reads `ICamApiApplication.IsFirstRun`, `PreviousVersion` and `Version`.

The example uses SDK `EncySoftware.CAMAPI.Sdk.Net` 3.0.25-dev.10 and needs an ENCY develop build of that SDK or newer.

# How it works

## The moment: the main window is on the screen

A global extension starts with ENCY, before the main window exists. `ExtensionWelcome.OnSCInitializing` takes the application with `SystemExtensionFactory.GetApplication()` and registers `MainFormShownHandler` through `ICamApiApplication.RegisterHandler` for `ICamApiHandlerApplicationMainFormIsVisibleChanged`. The application takes this event for the whole life of ENCY, even from a handler registered before the main window exists.

The event comes when `ICamApiApplicationMainForm.GetVisible` changes: the main window is shown or closed, or the tab of this ENCY in prime becomes current or goes to the background. The first `true` means the main window is on the screen; the handler shows the greeting then and ignores the later events. Its `GetAsyncMode` returns `false`, so the greeting comes while the main window appears.

`OnSCFinalizing` stops the handler and unregisters it with `UnregisterHandler`. The handler takes the application anew in its call and keeps no COM object; an exception from it goes to the log of ENCY, never out of the handler.

## The greeting

The handler reads three properties through the helpers of `ApplicationHelper`:

- `IsFirstRun()` - ENCY starts in the profile of the user for the first time. A new major version starts with a profile of its own, and resetting the settings empties the profile, so both start anew. Of several ENCY started together only the first one gets `true`. Under `/JOB_MODE` and in the console application the profile stays as it is, and the value is `false`.
- `PreviousVersion()` - version of the previous start of ENCY in the profile, in the form of `Version`; empty when the profile does not know it.
- `Version()` - full version of the installation ENCY runs from, such as `3.4.1-dev.47`. A build without the manifest of the installation gives only the major version.

`Greeting.For` chooses the notification:

| Start | Notification |
|---|---|
| `IsFirstRun` | **Welcome to ENCY** |
| `Version` newer than `PreviousVersion` | **ENCY is updated** |
| `Version` older than `PreviousVersion` | **An older ENCY** |
| `PreviousVersion` differs, the order is unknown | **Another ENCY** |
| `PreviousVersion` empty or equal to `Version` | none |

Another version is not always an update: several versions of ENCY may run in one profile in turn. So `EncyVersion.Compare` orders the two versions: first by `major.minor.patch`, then a release goes after its pre-releases, and the parts of a pre-release such as `dev.47` compare one by one, numbers as numbers. A version with only the major part gives no order.

`ICamApiNotificationManager.Add` (helper `notificationsCom.Add(eventType, header, body)`) shows the notification as a card in the corner of the 3D view and puts it into the list under the bell. The header takes the markup of the notifications, here `<b>`.

# How to build

1. Compile this project with **"./commands/build.cmd"** or menu **"Terminal/Run build task"** in VSCode.
2. Install the extension on the CAM start page: open **Extensions**, switch to **Manage** at the top, click **Install from file** on the right and select the file **bin/Debug/ExtensionWelcomeNet.settings.json**.
3. Restart ENCY. ENCY of the same version as before shows no greeting.
4. To see the greeting, start ENCY of another version in the same profile, or reset the settings of ENCY and start it again: the notification **Welcome to ENCY** or **ENCY is updated** appears once the main window is on the screen.
