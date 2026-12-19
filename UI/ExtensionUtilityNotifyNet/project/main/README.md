# ExtensionUtilityNotify usage example

This example demonstrates how to create an extension that will show notify message in the CAM system. Its input window also turns the popups of new notifications on or off with the checkbox **New notifications pop up**.

The example uses SDK `EncySoftware.CAMAPI.Sdk.Net` 3.0.25-dev.10 and needs an ENCY develop build of that SDK or newer.

# How it works

`ExtensionUtilityNotify.Run` shows the window `TextInputWindow` on an STA thread of its own and waits until the user closes it. After **OK**, the text goes to `UIDialogs.Notify` as the body of the notification **User input**. **Cancel** changes nothing.

## The checkbox "New notifications pop up"

Before the window opens, `Run` wraps `context.CamApplication` in `ComWrapper`, takes the manager of the notifications with `applicationCom.GetNotificationManager()` and reads `PopupsEnabled()`, a helper of `NotificationManagerHelper`. The checkbox starts with that value. After **OK**, `SetPopupsEnabled(...)` gets the state of the checkbox, and then the notification comes.

`ICamApiNotificationManager.PopupsEnabled` tells whether new notifications pop up:

- `true`: a new notification pops up as a card in the corner of the 3D view, or in the middle of it.
- `false`: every new notification goes only to the list under the bell, ENCY's own notifications too. The notifications that wait to pop up do not pop up later either. A card already shown stays.

Mind how the flag lives:

- It is one flag for the whole ENCY, with no counter: whoever set it last wins.
- ENCY does not keep it between starts: every start begins with `true`.
- Check the box again after you have cleared it: until then, or until ENCY restarts, no new notification pops up.
- An extension that turns the popups off for the time of a tour turns them on when the tour ends, and a change another extension made meanwhile is overwritten.

# How to build

1. Compile this project with **"./commands/build.cmd"** or menu **"Terminal/Run build task"** in VSCode.
2. Install the extension on the CAM start page: open **Extensions**, switch to **Manage** at the top, click **Install from file** on the right and select the file **bin/Debug/ExtensionUtilityNotifyNet.settings.json**.
3. Restart ENCY. It starts on the start page.
4. On the start page, open a project or create a new one: the CAM tab with the project opens.
5. In the utilities list (the **Utilities** button on the top panel or **Ctrl+Shift+E**), select the "**Utility to put notify message by C#**" item. The window **Enter Text** opens, and the checkbox **New notifications pop up** is checked.
6. Type a text and click **OK**. The notification **User input** with your text pops up.
7. Run the utility again, clear the checkbox **New notifications pop up**, type a text and click **OK**. The notification does not pop up: it is only in the list under the bell.
8. Run the utility once more: the checkbox is cleared now. Check it, type a text and click **OK**. The notification pops up, and so do the next ones.
