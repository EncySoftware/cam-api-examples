# ExtensionHelpMenuItem usage example

This example demonstrates an extension of the `help_menu_item` group: an item of its own in the help menu of ENCY. The item has an icon and opens a non-modal quick start window with links to the documentation, the lessons and the examples of the CAM API.

The example uses SDK `EncySoftware.CAMAPI.Sdk.Net` 3.0.25-dev.10 and needs an ENCY develop build of that SDK or newer.

# How it works

## The item in the settings file

`ExtensionHelpMenuItemNet.settings.json` describes the item, the fields of `IExtensionTypeInfoHelpMenuItem`:

```json
"help_menu_item": {
    "id": "Extension.HelpMenuItem.Net",
    "name": "Quick start in the help menu by C#",
    "caption": "Quick start with the CAM API (C#)",
    "hint_text": "Links to the documentation, the lessons and the examples of the CAM API",
    "icon_path": "HelpMenuItemIcon.png"
}
```

- `id` is the identifier `ExtensionFactory.Create` gets. Without `caption` the item shows the `id`.
- `caption` is the text of the item, `hint_text` its hint.
- `icon_path` is the icon of the item, relative to the folder of the library; empty means no icon. The build copies `HelpMenuItemIcon.png` next to the library, and `pack.cmd` puts it into the `.dext`.

ENCY shows the item from the settings file without loading the extension. The item goes after the built-in items; the items of several extensions go in the order of the extension manager, a greater priority first.

In prime, the help menu is the button with a down arrow on the right of the title bar of the prime window, to the left of the **Minimize** button; its hint is **Context Help**. The menu lists the built-in items **User manual**, **Support request**, **Send Crash Report**, **Tutorial**, **Updates…** and the items of the extensions after them. The items of the extensions are there only while a CAM tab is open: on the start page of prime, before a project is opened or created, the menu has none; once the CAM tab with a project is open, the menu shows the items of the extensions of that CAM. ENCY without prime shows the item in its own help menu.

## The click

When the user clicks the item, ENCY loads the extension, calls `IExtensionHelpMenuItem.Run` on its main thread and frees the extension after the call. `IExtensionHelpMenuItem` and its context `IExtensionHelpMenuItemContext` are declared in the namespace `CAMAPI.Application`, not `CAMAPI.Extensions`.

`context.CamApplication` is the `ICamApiApplication` of ENCY. The context lives only during the call: an extension keeps the objects it takes from the context, not the context itself.

The quick start window stays open after `Run`, so the extension implements `IExtensionLazyUnloadable`, as a utility with a non-modal window does. `ExtensionWindowLazyUnloadable` of `CAMAPI.DotnetHelper` does the work:

1. `SetOwnerHandle(applicationCom)` makes the ENCY main window the owner of the window.
2. `ShowWindow(() => new QuickStartWindow())` shows the WPF window on an STA thread of its own and returns at once.
3. `CanUnload` is false while the window is open, so ENCY does not free the extension until the user closes it.

The window holds no COM objects, so its `Dispose` releases nothing. A link opens in the default browser.

An exception goes to `resultStatus` as `rsError`: an exception must never leave a method that ENCY calls. ENCY shows the error as the notification **Help menu item**.

## The item from code

`ICamApiMainFormUiInfo` lists the items of the extensions in the help menu (helper `uiInfoCom.GetHelpMenuItems()`), and `ICamApiApplicationMainForm.RunHelpMenuItem(id)` clicks an item the way the user does (helper `mainFormCom.RunHelpMenuItem(id)`): it returns when `Run` returns and throws when `Run` fails.

# How to build

1. Compile this project with **"./commands/build.cmd"** or menu **"Terminal/Run build task"** in VSCode.
2. Install the extension on the CAM start page: open **Extensions**, switch to **Manage** at the top, click **Install from file** on the right and select the file **bin/Debug/ExtensionHelpMenuItemNet.settings.json**.
3. Restart ENCY. It starts on the start page.
4. On the start page, open a project or create a new one: the CAM tab with the project opens. Do not look for the item yet on the start page: while no CAM tab is open, the help menu has no items of extensions.
5. With the CAM tab open, click the button with a down arrow on the right of the title bar of the prime window, to the left of the **Minimize** button; its hint is **Context Help**. In the menu, after **User manual**, **Support request**, **Send Crash Report**, **Tutorial** and **Updates…**, click "**Quick start with the CAM API (C#)**" with the green icon. The quick start window opens; ENCY stays available while it is open.
