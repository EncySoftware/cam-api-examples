# Extension System (CAMAPI)

> For a practical guide on choosing the right entry point and implementing each one, see [Extension Entry Points](../general/extension-entry-points.md).

All extension management in ENCY is performed through the interfaces defined in `CAMAPI.Extensions`. The central interface is `IExtensionManager`, which ENCY exposes via `CAMAPI.ExtensionManager.dll`.

The role interfaces an extension implements (its *entry points*) and the contexts ENCY passes to them live in several IDL libraries; the .NET namespace is the library name (`using CAMAPI.TechnologyForm;` and so on):

| IDL library | Entry-point interfaces |
|---|---|
| `CAMAPI.Extensions` | `IExtension`, `IExtensionFactory`, `IExtensionGlobal`, `IExtensionLazyUnloadable`, `IExtensionToProjectSerializer`, `IExtensionLibraryBuilder`, every `IExtensionTypeInfo…` description |
| `CAMAPI.Application` | `IExtensionUtility`, `IExtensionUtilityRunner`, `IExtensionMainTab`, `IExtensionHelpMenuItem`, `IExtensionModelFormerItems`, `IExtensionMacroBuilder` |
| `CAMAPI.TechnologyForm` | `IExtensionOperationPopup` |
| `CAMAPI.GeometryModelForm` | `IExtensionGeomModelNodePopup` |
| `CAMAPI.TechOperation` | `ICamApiTechOperationSolver`, `IExtensionGeomCLDataConverter` |
| `CAMAPI.ApplicationMainForm` | `IExtensionProjectReportPopup`, `IExtensionPostprocessorPopup`, `IExtensionToolsListPopup` |
| `CAMAPI.NCMaker` | `IExtensionNCFilesExporter` |
| `CAMAPI.Extension.PLM` | `IExtensionPLM` — see [plm.md](plm.md) |

**Contents:** [IExtensionManager](#iextensionmanager) ·
[IExtensionStorage / TStorageType](#iextensionstorage--tstoragetype) ·
[Extension objects and the factory](#extension-objects-and-the-factory) ·
[Entry points](#entry-points) ·
[IExtensionMacroBuilder](#iextensionmacrobuilder--adding-a-macro-language) ·
[IExtensionLogger](#iextensionlogger) ·
[License check inside an assembly](#license-check-inside-an-assembly) ·
[Enumerations](#enumerations) ·
[Tech solvers](#tech-solvers-camapitechsolvers)

**Obtaining the manager (.NET helper):**

```csharp
using CAMAPI.DotnetHelper;

using var managerCom = ExtensionManagerHelper.GetInstance();
// or from an application context:
// using var managerCom = appCom.GetExtensionManager();
```

**Obtaining the manager (direct IDL):**

```
ICamApiApplication.GetExtensionManager(out TResultStatus, return IExtensionManager*)
```

---

## IExtensionManager

### Registration

#### `RegisterLibrary`

Registers a JSON description file into the specified storage. Returns library metadata on success.

```csharp
// .NET helper
ComWrapper<IExtensionLibraryInfo> info = managerCom.RegisterLibrary(
    TStorageType.stCurrentUser,
    @"C:\MyPlugins\MyExtension.json");
```

```
// IDL
IExtensionManager.RegisterLibrary(
    in StorageType: TStorageType,
    in JsonFilePath: string,
    out TResultStatus,
    return IExtensionLibraryInfo*)
```

#### `RegisterLibraryFromFolder`

Reads a plugin folder, finds its `settings.json`, copies the folder into its install location,
then registers it. Convenient for installing a self-contained plugin folder in one call. The
`needReload` out-flag is `true` when the files of a new version are busy: the update then waits
until the next start of the manager.

```csharp
// .NET helper
using var infoCom = managerCom.RegisterLibraryFromFolder(
    TStorageType.stCurrentUser, @"C:\Downloads\MyExtension", out var needReload);
```

```
// IDL
IExtensionManager.RegisterLibraryFromFolder(
    in StorageType: TStorageType,
    in FolderPath: string,
    out TResultStatus,
    out needReload: boolean,
    return IExtensionLibraryInfo*)
```

**Install folder.** Without the optional string field `install_folder` in the settings file the
library goes into its own folder in the extensions folder of the user. With it — for example
`"install_folder": "%LOCALAPPDATA%\\Vendor\\App"` — the manager installs into that folder when
`InstallFolderSupported` is `true`:

- only `%NAME%` environment variables of the current user are expanded; the result must be
  absolute and have no `..` segment;
- the library is refused, and nothing on disk changes, when the folder lies in a startup folder,
  is or lies in a folder of `PATH` (user or machine), lies in `%APPDATA%\Microsoft`,
  `%LOCALAPPDATA%\Microsoft`, `%TEMP%`, `%TMP%`, `%WINDIR%`, `%ProgramFiles%` or
  `%ProgramFiles(x86)%`, is a drive root or the profile folder of the user, is or lies under a
  junction or symbolic link, or already holds the settings file of another library;
- the manager writes only the files of the library there and keeps their list: an update deletes
  only the files of the previous version the new one lacks, removal deletes only those files and
  the folder when nothing else is left;
- the `uninstall` folder and `product.json` of the source folder belong to an installer and are
  never copied;
- a library registered from another folder moves into the declared one: its old registration is
  removed and its old folder deleted as on removal.

#### Data folder of an extension

The folder `data` next to the settings file of a library holds the files the extension writes
itself: logs, cache, settings. The license of the library does not check it, so its files never
keep the extension from loading, and a module of a licensed extension never loads from it.
`RegisterLibraryFromFolder` never installs the `data` entry of the source folder, a folder or a
file; an update keeps the data folder of the installed library; removing a library from its own
folder in the extensions folder deletes the data folder with it, and in the folder declared in
`install_folder` the data folder stays. The store refuses a package that carries files in `data`
or a file in its place.

`ExtensionDataFolder` (DotnetHelper) gives the path: `ExtensionDataFolder.Of(assembly)` or
`ExtensionDataFolder.Of(type)` (the assembly of the type) returns the folder
`ExtensionDataFolder.Name` (`"data"`) next to the assembly and creates it when it is absent. The
assembly must lie next to the settings file of the extension, as its module and the dependencies
of the module do. `Of` throws `InvalidOperationException` when the assembly is not loaded from a
file, and `IOException` when a file takes the place of the folder.

```csharp
using CAMAPI.DotnetHelper;

// MyExtension: a class of the extension's own assembly
var dataFolder = ExtensionDataFolder.Of(typeof(MyExtension));
File.AppendAllText(Path.Combine(dataFolder, "my-extension.log"), "started" + Environment.NewLine);
```

#### `UnRegisterLibrary`

Removes a library from all storages by its DLL path or JSON path.

```csharp
managerCom.UnRegisterLibrary(@"C:\MyPlugins\MyExtension.dll");
```

```
// IDL
IExtensionManager.UnRegisterLibrary(in LibraryPath: string, out TResultStatus)
```

#### `ReloadStorage`

Forces a re-read of a specific storage tier (e.g. after an external change to the JSON files).

```csharp
managerCom.ReloadStorage(TStorageType.stCurrentUser);
```

```
// IDL
IExtensionManager.ReloadStorage(in StorageType: TStorageType, out TResultStatus)
```

---

### State

#### `GetLibraryDisabled` / `SetLibraryDisabled`

Query or set the disabled flag for a library in a specific storage tier.

```csharp
bool disabled = managerCom.GetLibraryDisabled(TStorageType.stCurrentUser, libraryPath);
managerCom.SetLibraryDisabled(TStorageType.stCurrentUser, libraryPath, disabled: true);
```

#### `GetLibraryDisabledFinal`

Returns the effective disabled state after all storage tiers have been merged (highest-priority tier wins).

```csharp
bool effectivelyDisabled = managerCom.GetLibraryDisabledFinal(libraryPath);
```

#### `GetExtensionDisabled` / `SetExtensionDisabled`

Same as the library variants but per individual extension type ID.

```csharp
bool disabled = managerCom.GetExtensionDisabled(TStorageType.stCurrentUser, extensionTypeId);
managerCom.SetExtensionDisabled(TStorageType.stCurrentUser, extensionTypeId, disabled: true);
```

#### `GetExtensionDisabledFinal`

Effective disabled state for an individual extension after merging all storage tiers.

```csharp
bool effectivelyDisabled = managerCom.GetExtensionDisabledFinal(extensionTypeId);
```

#### `GetLibraryLoaded`

Returns whether a library DLL is currently loaded in memory.

```csharp
bool loaded = managerCom.GetLibraryLoaded(libraryPath);
```

#### `GetFieldInherited` / `SetFieldInherited`

Checks or marks whether a property (`TStorageField`: `sfAll`, `sfLibraryDisabled`, `sfExtensionDisabled`, `sfExtensionPriority`) of a library or extension is inherited from a lower-priority storage tier rather than explicitly set in the current one. `SetFieldInherited` with `sfAll` makes every field inherited.

```csharp
bool inherited = managerCom.GetFieldInherited(
    TStorageType.stCurrentUser, entityIdent, TStorageField.sfLibraryDisabled);

managerCom.SetFieldInherited(
    TStorageType.stCurrentUser, entityIdent, TStorageField.sfAll);
```

#### `GetLibraryStorages`

Returns an `IListInteger*` of the `TStorageType` ordinals of the storage tiers in which the library has non-inherited (explicitly set) values.

```csharp
using var storagesCom = managerCom.GetLibraryStorages(libraryPath);
```

#### `AddExtension` / `RemoveExtension`

Explicitly tracks an extension within a storage tier so its disabled flag can be managed independently of the library-level flag.

```csharp
managerCom.AddExtension(TStorageType.stCurrentUser, libraryPath, extensionTypeId);
managerCom.RemoveExtension(TStorageType.stCurrentUser, libraryPath, extensionTypeId);
```

#### `GetExtensionPriority` / `GetExtensionPriorityFinal` / `SetExtensionPriority`

Order of the extensions inside a group. Every description carries a default
`IExtensionTypeInfo.Priority` — the `priority` field of the settings file, 0 without it — and a
storage tier may override it. `GetExtensionTypeInfos` returns the extensions of a group by the
final priority: a greater priority first, equal priorities in their order of registration. ENCY
reorders the buttons of a group on the next rebuild of their row.

```csharp
// the tier's value; the description's priority when the tier does not set it
int own = managerCom.GetExtensionPriority(TStorageType.stCurrentUser, extensionTypeId);
// the highest tier that sets it, else the description's priority
int effective = managerCom.GetExtensionPriorityFinal(extensionTypeId);

managerCom.SetExtensionPriority(TStorageType.stCurrentUser, extensionTypeId, 10);
// return the value to the lower tiers and the description
managerCom.SetFieldInherited(TStorageType.stCurrentUser, extensionTypeId, TStorageField.sfExtensionPriority);
```

---

### Extension settings

Named key/value settings that belong to an extension type, stored by the extension manager
instead of by the extension itself. Use them for the configuration a *deployment* provides —
a server URL, a license key, a shared folder — where the value has to survive reinstallation
and may be pinned centrally for all users.

Settings are kept in an `extension_settings.json` per storage tier, next to that tier's
extension list, and they are resolved as a cascade that is **independent of the
disabled/inherited machinery** above:

```
stCurrentUser → stAllUsers → stDealer → stSystem → manifest default
```

The highest tier that defines the key wins; if no tier does, the default declared by whoever
shipped the extension is used. A key does not have to be defined anywhere, so every read
reports a `found` flag.

| Method | Description |
|---|---|
| `GetExtensionSetting(extensionTypeId, key, out found, out ret) → string` | Effective value after the whole cascade. `found` is `false` when neither a tier nor a default defines the key |
| `GetExtensionSettingSourceLevel(extensionTypeId, key, out found, out fromDefault, out ret) → TStorageType` | Where the effective value came from. When `fromDefault` is `true` the value is the manifest default and **the returned tier is meaningless** |
| `GetExtensionSettingKeys(extensionTypeId, out ret) → IListString*` | Union of all keys defined for the extension across every tier and the defaults — use it to enumerate settings without knowing their names |
| `SetExtensionSetting(storageType, extensionTypeId, key, value, out ret)` | Write a value into one tier and persist that tier |
| `RemoveExtensionSetting(storageType, extensionTypeId, key, out ret)` | Drop the key from one tier, so the next tier down (or the default) becomes effective again |

There is no `ExtensionManagerHelper` wrapper for these — call them through `Invoke`:

```csharp
using var managerCom = ExtensionManagerHelper.GetInstance();
const string extensionTypeId = "My.Company.MyExtension";

// read the effective value
var found = false;
string url = managerCom.Invoke(m =>
{
    var value = m.GetExtensionSetting(extensionTypeId, "serverUrl", out var wasFound, out var ret);
    if (ret.Code == TResultStatusCode.rsError)
        throw new Exception(ret.Description);
    found = wasFound;
    return value;
});

if (!found)
    throw new Exception("The 'serverUrl' setting is not configured for this installation");

// remember the user's own choice
managerCom.Invoke(m =>
{
    m.SetExtensionSetting(TStorageType.stCurrentUser, extensionTypeId, "serverUrl", url, out var ret);
    if (ret.Code == TResultStatusCode.rsError)
        throw new Exception(ret.Description);
});
```

**Which tier to write to.** Write `stCurrentUser` for a choice the user made, `stAllUsers` when
provisioning a whole machine. Writing to a tier that has no storage in this installation —
`stDebugMode` outside a debug session — fails with `rsError` rather than silently doing nothing,
so check the status instead of assuming the write landed.

**Secret values.** A key may be marked secret, and then its value is **kept in memory for the
session only and never written to any tier's file**. Reading and writing look exactly the same,
so an extension cannot tell a secret key from a normal one — but a secret value does not survive
a restart of ENCY, and the user (or the caller) has to supply it again.

> Over IPC the same five calls are available with .NET helper wrappers — see
> [../ipc/application.md](../ipc/application.md#extension-settings).

---

### Querying Metadata

#### `GetExtensionTypeInfo`

Returns the `IExtensionTypeInfo` for a single extension by its unique type ID.

```csharp
using var typeInfoCom = managerCom.GetExtensionTypeInfo("My.Extension.Ident");
```

#### `GetExtensionTypeInfos`

Returns all `IExtensionTypeInfo` objects belonging to a group (the value of `IExtensionTypeInfo.Group`), a greater priority first (see [priority](#getextensionpriority--getextensionpriorityfinal--setextensionpriority)).

```csharp
using var listCom = managerCom.GetExtensionTypeInfos("library_builder");
foreach (var typeInfoCom in listCom.EnumerateExtensionTypeInfos())
    Console.WriteLine($"{typeInfoCom.Id()}: {typeInfoCom.Name()}");
```

`EnumerateExtensionTypeInfos` (`ListExtensionTypeInfoHelper`) disposes each item when the
iterator advances — do not keep a yielded wrapper outside the loop body. `Count()` and `Get(i)`
are the indexed alternative.

#### `GetExtensionTypeInfosFromLibrary`

Returns all extension type infos from a specific library DLL path.

```csharp
using var listCom = managerCom.GetExtensionTypeInfosFromLibrary(libraryPath);
```

#### `GetExtensionTypeGroups`

Returns all known group strings across all registered libraries.

```csharp
using var groupsCom = managerCom.GetExtensionTypeGroups();
```

#### `GetExtensionTypeGroup`

Returns the structured `IExtensionTypeGroup` for one group id (richer than the plain string
from `GetExtensionTypeGroups`).

```csharp
using var groupCom = managerCom.GetExtensionTypeGroup("library_builder");
string caption = groupCom.Caption();
Guid typeInfoIid = groupCom.TypeInfoIID();
```

| `IExtensionTypeGroup` member | Helper (`ExtensionTypeGroupHelper`) | Description |
|---|---|---|
| `Id` | `Id()` | Unique identifier of the group |
| `Caption` | `Caption()` | Display name of the group |
| `IsSystem` | `IsSystem()` | The group is a system group |
| `Description` | `Description()` | What extensions of the group do, in one sentence |
| `TypeInfoIID` | `TypeInfoIID()` | IID of the interface the description of the group implements: cast an `IExtensionTypeInfo` of the group to it to read and set the group's fields. Empty when the description has no interface of its own |
| `ExtensionIID` | `ExtensionIID()` | IID of the interface the extension class of the group implements. Empty when ENCY calls nothing on extensions of the group |

`IListExtensionTypeGroup` is the list form (`Get(index)`, `Count()`, `Add`, `Remove`, `RemoveAt`).

#### `GetLibraryInfo`

Returns `IExtensionLibraryInfo` for the library that contains the specified extension type ID.

```csharp
using var libInfoCom = managerCom.GetLibraryInfo("My.Extension.Ident");
```

#### `GetLibrariesInfo`

Returns metadata for all currently registered libraries.

```csharp
using var allLibsCom = managerCom.GetLibrariesInfo();
```

`IExtensionLibraryInfo` — all members read-only; `ExtensionLibraryInfoHelper` has a method of the
same name for each (`Name()`, `ModulePath()`, `LicenseStatus()`, …):

| Member | Description |
|---|---|
| `Name`, `Description` | Name and description of the library |
| `ModulePath` | Path to the module of the library: a DLL, or the executable of an [executable library](#iextensionutility--iextensionutilityrunner) |
| `LoaderType` | `TExtensionLoaderType` — managed DLL, native DLL, core or executable |
| `LoadEvents` | `IListString*` — events when the extension should be loaded |
| `UnloadMode` | `TExtensionUnloadMode` — when ENCY unloads the library |
| `Version`, `Id`, `Author`, `IconPath`, `Tags` | Descriptive fields from the library's settings file |
| `SettingsPath` | Path to the `*.settings.json` the library was registered from |
| `LicenseStatus` | `TExtensionLicenseStatus` — result of checking the `*.license` sidecar (see [Enumerations](#enumerations)) |
| `PackageId`, `ExtensionName` | Package id and extension name in the extension store, from the `*.license` sidecar; empty without a sidecar or before the check |
| `AvailableVersions` | `ICamApiExtensionVersionList*` — see [Versions in the extension store](#versions-in-the-extension-store) |
| `EntitlementStatus` | `TExtensionEntitlementStatus` — verdict of the protection subsystem on the license container of the library at its last check; `esGranted` when the library requires no license, or its right was not asked or not checked yet (see [TExtensionEntitlementStatus](#textensionentitlementstatus)) |
| `EntitlementCode` | Code the protection subsystem rejected the license file of the container with, when `EntitlementStatus` is `esRejected`; 0 otherwise |
| `EntitlementExpiresAt` | Date the license of the container ends or ended on, as an OLE date, from the last check: the end of the right for `esGranted`, the date it ran out for `esExpired`; 0 otherwise or when the license has no end. The helper `EntitlementExpiresAt()` returns a `DateTime?`, `null` for 0 |

#### `GetPendingDeletionLibraries`

Returns the libraries whose unregistration could not finish because their DLL was locked at
the time (`UnRegisterLibrary` left a `_del_` cleanup artifact on disk instead of deleting).

```csharp
using var pendingCom = managerCom.GetPendingDeletionLibraries();
```

Entries whose artifact is already gone are dropped automatically, so a non-empty result means
a real leftover — typically a library that will only disappear after ENCY restarts.

---

### Settings files of a library

`CreateLibrarySettings()` returns an empty `ICamApiExtensionLibrarySettings` — the content of a
`*.settings.json` — and `CreateExtensionTypeInfo(groupId)` an empty description of an extension
of a group. Together they write a settings file under exactly the keys ENCY reads, instead of
hand-written JSON.

| `ICamApiExtensionLibrarySettings` member | Description |
|---|---|
| `Name`, `Description`, `ModulePath` (read/write) | Mandatory library fields; `${extensionJsonFolder}` in `ModulePath` stands for the folder of the settings file |
| `UnloadMode` / `SetUnloadMode(Value, out ret)` | When ENCY unloads the library; fails when the value is not one of `TExtensionUnloadMode` |
| `Extensions` | `IListExtensionTypeInfo*` — a copy of the list whose items are the library's own descriptions: change an item to change the extension, change the list with `AddExtension` / `RemoveExtension` |
| `AddExtension(ExtensionTypeInfo, out ret)` | Add a copy of a description (created by `CreateExtensionTypeInfo`, read from a file or taken from the extensions of ENCY); later changes of the source do not reach the library. Fails on a duplicate `Id`, or when `Group` of the description is not the group it was created for |
| `RemoveExtension(ExtensionTypeId, out ret)` | Fails when the library has no such extension |
| `LoadFromFile(FilePath, out ret)` | Replace the content with the file; fails when it cannot be read, has an extension of an unknown group or two extensions with the same `Id` |
| `SaveToFile(FilePath, out ret)` | Write the content; keys read by `LoadFromFile` that ENCY does not know are written back as they were. Fails when a mandatory field is empty, or an extension has an empty `Id` or the `Id` of another one |

`ExtensionLibrarySettingsHelper` wraps them (`GetName`/`SetName`, `GetDescription`/`SetDescription`,
`GetModulePath`/`SetModulePath`, `GetUnloadMode`/`SetUnloadMode`, `GetExtensions`, `AddExtension`,
`RemoveExtension`, `LoadFromFile`, `SaveToFile`) and throws on `rsError`. Set the group's own fields
through the `As…()` casts of `ExtensionTypeInfoHelper` (see [type-info fields](#type-info-fields)):

```csharp
using var managerCom = ExtensionManagerHelper.GetInstance();
using var settingsCom = managerCom.CreateLibrarySettings();
settingsCom.SetName("My tab");
settingsCom.SetDescription("A tab of my own in the main window");
settingsCom.SetModulePath("${extensionJsonFolder}/MyTab.dll");

using var typeInfoCom = managerCom.CreateExtensionTypeInfo("main_tab");
typeInfoCom.SetId("My.Company.MainTab");
typeInfoCom.SetName("My tab");
using (var tabCom = typeInfoCom.AsMainTab())
{
    tabCom.SetCaption("My tab");
    tabCom.SetOrder(MainTabOrders.Default);
}
settingsCom.AddExtension(typeInfoCom);
settingsCom.SaveToFile(@"C:\MyPlugins\MyTab\MyTab.settings.json");
```

---

### Versions in the extension store

The extension store writes, per library, the versions it offers; the manager keeps them across
restarts of ENCY and every `IExtensionLibraryInfo` returns a copy in `AvailableVersions`.

| Member | Description |
|---|---|
| `CreateExtensionVersionList()` / `CreateExtensionVersion()` | Empty `ICamApiExtensionVersionList` / `ICamApiExtensionVersion` to fill |
| `SetAvailableVersions(LibraryId, Versions, out ret)` | Keep a copy of the versions and save it for the current user; `null` removes what was kept. Put the versions newest first: those the user can install, prereleases only when the user receives them in the store, and the installed version. Unregistering the library removes them too. Fails — the kept copy stays as it was — when no library has the id or the file cannot be written |
| `IExtensionLibraryInfo.AvailableVersions` | Copy of the kept versions, newest first; `null` when the store has not written versions of the library, an empty list when it has none. Read the property again to see versions written while ENCY runs. The installed version is the one whose `Version` equals `IExtensionLibraryInfo.Version` ignoring case. Changes of the copy do not reach the manager |

`ICamApiExtensionVersion` (all read/write): `Version`, `Prerelease`, `PublishedAt` (OLE date, UTC),
`RequiresRestart`, `MinCamVersion` (earliest ENCY version it runs in; empty when the store does not
know it), `Compatible` (the store answered that the version runs in this ENCY), `Withdrawn`,
`ReleaseNotes` (as the author wrote them, untranslated). `ExtensionVersionHelper` has a
`Get…`/`Set…` pair for each; `GetPublishedAt`/`SetPublishedAt` use `DateTime`.

`ICamApiExtensionVersionList`: `Count()`, `Get(Index)`, `Add(Version, out ret)` — adds a copy of a
version made by `CreateExtensionVersion`; fails when its `Version` is empty or already in the list
(compared ignoring case) — and `StoreLink` (read/write): the link that opens the card of the
extension in the store of the start page; open it through the shell. Versions are installed by the
store, not by the extension. `ExtensionVersionListHelper`: `Count`, `GetItem`, `Add`,
`GetStoreLink`/`SetStoreLink`.

```csharp
using var versionsCom = managerCom.CreateExtensionVersionList();
using (var versionCom = managerCom.CreateExtensionVersion())
{
    versionCom.SetVersion("1.2.0");
    versionCom.SetPublishedAt(DateTime.UtcNow);
    versionCom.SetCompatible(true);
    versionsCom.Add(versionCom);
}
managerCom.SetAvailableVersions(libraryId, versionsCom);
```

---

### Creation

#### `CreateExtension`

Creates and returns a new instance of an extension by its unique type ID. The extension's DLL is loaded if not already in memory.

```csharp
using var extCom    = managerCom.CreateExtension("My.Extension.Ident");
using var solverCom = extCom.InvokeAndWrap(e => e as ICamApiTechOperationSolver);
if (solverCom.IsNull)
    throw new Exception("Extension does not implement ICamApiTechOperationSolver");
```

```
// IDL
IExtensionManager.CreateExtension(in ExtensionTypeId: string, out TResultStatus, return IExtension*)
```

#### `CreateExtensionsByGroups`

Creates instances of all non-disabled extensions whose `Group` matches any of the semicolon-separated group strings.

```csharp
// groupIds: group ids separated by semicolons, e.g. "groupA;groupB"
using var listCom = managerCom.CreateExtensionsByGroups(groupIds);
```

```
// IDL
IExtensionManager.CreateExtensionsByGroups(in ExtensionGroups: string, out TResultStatus, return IListExtension*)
```

#### `GetSingletonExtension`

Returns the single shared instance of a singleton extension (creates it on first call). Use for extensions that must exist exactly once across all callers.

```csharp
using var extCom = managerCom.GetSingletonExtension("My.Singleton.Ident");
// Static shortcut (no manager reference needed):
using var extCom2 = ExtensionManagerHelper.GetSingletonExtension("My.Singleton.Ident");
```

`SystemExtensionFactory` (DotnetHelper) creates or gets an extension already cast to the
interface you need, and releases everything else it touched; it throws when the extension is not
found, not created, or does not implement the interface:

```csharp
using var builderCom = SystemExtensionFactory.GetSingletonExtension<IExtensionLibraryBuilder>(
    "Extension.LibraryBuilder.CSharp");
using var voyagerCom = SystemExtensionFactory.CreateExtension<ICamApiRouteVoyager>(
    "Extension.Helper.RouteVoyager");
using var appCom = SystemExtensionFactory.GetApplication();   // ICamApiApplication via ICamApiApplicationSingleton
```

#### `GetExtension`

Returns an already-created extension instance by its numeric instance ID (`IExtensionInstanceInfo.Id`).

```csharp
using var extCom = managerCom.GetExtension(instanceId);
// Static shortcut:
using var extCom2 = ExtensionManagerHelper.GetExtension(instanceId);
```

#### `GetExtensionsByTypeId`

Returns all currently live instances of a specific extension type.

```csharp
using var listCom = managerCom.GetExtensionsByTypeId("My.Extension.Ident");
```

---

### Lifecycle

#### `FreeExtension`

Unloads a single extension instance by its numeric instance ID.

```csharp
managerCom.FreeExtension(instanceId);
```

```
// IDL
IExtensionManager.FreeExtension(in ExtensionInstanceId: hyper, out TResultStatus)
```

#### `FreeExtensionsByTypeId`

Unloads all live instances of a specific extension type.

```csharp
managerCom.FreeExtensionsByTypeId("My.Extension.Ident");
```

#### `FreeLibrary`

Unloads all extension instances from the specified library and then unloads the DLL.

```csharp
managerCom.FreeLibrary(libraryPath);
```

#### `FinalizeExtensions`

Unloads all extensions across all libraries. Called by ENCY during application shutdown; plugins do not normally call this directly.

```csharp
managerCom.FinalizeExtensions();
```

---

### Diagnostics

#### `Logger`

Returns the `IExtensionLogger` used by the extension system. Prefer accessing it through the static helper:

```csharp
using var loggerCom = ExtensionManagerHelper.Logger();
if (!loggerCom.IsNull)
    loggerCom.Info("My message");
```

#### `ApiVersion`

Returns the version of the CAMAPI SDK, which includes all the interfaces.

```csharp
string version = managerCom.ApiVersion();
// or static:
// string version = ExtensionManagerHelper.ApiVersion();
```

#### `UpdateStamp`, `ApiDependencies`, `InstallFolderSupported`

| Property | Helper | Description |
|---|---|---|
| `UpdateStamp` → `UInt64` | `managerCom.UpdateStamp()` / `ExtensionManagerHelper.UpdateStamp()` | Monotonically increasing stamp of the set of extension types that can be created. Changes when a library or extension is registered, removed, reloaded, enabled or disabled — compare it with the value you saw last to know the set has changed |
| `ApiDependencies` → `IListString*` | `managerCom.ApiDependencies()` / `ExtensionManagerHelper.ApiDependencies()` | DLLs that belong to the CAMAPI SDK and can be used to build extensions |
| `InstallFolderSupported` → `boolean` | `managerCom.InstallFolderSupported()` | `true`: `RegisterLibraryFromFolder` installs a library into the folder its settings file declares in `install_folder` |

---

## IExtensionStorage / TStorageType

`IExtensionStorage` represents a single tier of a layered configuration store. Tiers are evaluated in priority order; a value set in a higher-priority tier overrides the same value from lower tiers.

| Value | Ordinal (priority) | Scope | Mutable |
|---|---|---|---|
| `stSystem` | 0 (lowest) | All users, machine-wide | No |
| `stDealer` | 1 | Current user only | No |
| `stAllUsers` | 2 | All users, machine-wide | Yes |
| `stCurrentUser` | 3 | Current user only | Yes |
| `stDebugMode` | 4 | Current user, debug sessions | Yes |
| `stTestMode` | 5 (highest) | Automated test runs | Yes |

**Typical development workflow:** register your DLL with `stDebugMode` so it does not affect other users and is easy to disable.

**Key storage methods (on `IExtensionStorage` directly).** No `IExtensionManager` member returns an
`IExtensionStorage`; from an extension, manage the tiers through the manager methods above.

| Member | Description |
|---|---|
| `StorageType` (read/write) | The tier the storage serves (`TStorageType`). |
| `Path` (read/write) | Path to the storage: a file, a database connection string or other. |
| `Read(out ret)` | Read the list of libraries from the storage. |
| `Save(out ret)` | Save the current state of the list of libraries. |
| `RegisterLibrary(LibraryIdent, out ret)` | Add a library so it exists in the tier even without non-inherited fields. A library the tier already registers keeps its place and fields; a library the tier keeps only for such fields becomes registered with them. |
| `UnRegisterLibrary(LibraryIdent, out ret)` | Remove a library from the tier. The fields the tier sets for extensions stay: they are kept by extension id, whichever library declares the extension. |
| `GetLibraries(out ret)` → `IListString*` | Paths to the JSON files of the libraries in the tier. |
| `GetExtensions(LibraryIdent, out ret)` → `IListString*` | Ids of the extensions whose properties the tier overrides, whichever library declares them; `LibraryIdent` is not used. |
| `GetLibraryDisabled(LibraryIdent, out ret)` / `SetLibraryDisabled(LibraryIdent, Disabled, out ret)` | Disabled flag of a library; setting it adds the library when missing. |
| `GetExtensionDisabled(ExtensionIdent, out ret)` / `SetExtensionDisabled(LibraryIdent, ExtensionIdent, Disabled, out ret)` | Disabled flag of an extension by its id; setting it adds the extension when missing; `LibraryIdent` is not used. |
| `GetExtensionPriority(ExtensionIdent, out ret)` / `SetExtensionPriority(LibraryIdent, ExtensionIdent, Priority, out ret)` | Priority set in the tier, 0 when the tier does not set it; setting it adds the extension when missing; `LibraryIdent` is not used. |
| `GetLibraryFieldInherited` / `SetLibraryFieldInherited(LibraryIdent, field, out ret)` | Query or mark a library property as inherited from a lower tier. A library the tier does not register is deleted when all its fields are inherited. |
| `GetExtensionFieldInherited` / `SetExtensionFieldInherited(ExtensionIdent, field, out ret)` | Query or mark an extension property as inherited; the extension entry is deleted when all its fields are inherited. |

`TStorageField` selects which property the inheritance methods act on:

| Value | Meaning |
|---|---|
| `sfAll` (0) | All fields |
| `sfLibraryDisabled` (1) | The library-level disabled flag |
| `sfExtensionDisabled` (2) | The extension-level disabled flag |
| `sfExtensionPriority` (3) | The priority of the extension |

---

## Extension objects and the factory

| Interface | Members | Notes |
|---|---|---|
| `IExtension` | `Info` (read/write, `IExtensionInfo*`) | Every extension class implements it next to its role interface; ENCY fills `Info` from the settings file. Helpers `ExtensionHelper.Info()` / `SetInfo()` |
| `IExtensionInfo` | `TypeInfo` (`IExtensionTypeInfo*`), `InstanceInfo` (`IExtensionInstanceInfo*`), both read/write | Helpers `ExtensionInfoHelper.TypeInfo()` / `InstanceInfo()` and their `Set…` pairs |
| `IExtensionInstanceInfo` | `Id` (read/write, `int64`) | Unique among all instances of all extensions; pass it to `GetExtension` / `FreeExtension`. Helper `Id()` |
| `IExtensionTypeInfo` | `Id`, `Name`, `Version`, `Group`, `Priority` (read/write); `MinApiVersion`, `MaxApiVersion` (read; set with `SetMinApiVersion(Value)` / `SetMaxApiVersion(Value)`); `Update(source)`, `EmptyValues()`, `Copy(source)` | The description of the extension type. `Id` is unique among all extensions; `Group` shows where the extension can be used; `Priority` orders it inside its group. `Update(source)` updates the description with data from the string `source`, `EmptyValues()` sets its private properties to their defaults, `Copy(source)` copies all properties of another description. `ExtensionTypeInfoHelper`: `Id()`, `Name()`, `Version()`, `Group()`, `Priority()`, `MinApiVersion()`, `MaxApiVersion()`, the `Set…` methods, `Update(source)`, `EmptyValues()`, `Copy(source)` (a `ComWrapper<IExtensionTypeInfo>`), and the casts `AsUtility()`, `AsUtilityRunner()`, `AsGeomCLDataConverter()`, `AsModelFormerItems()`, `AsMainTab()` |
| `IExtensionFactory` | `OnLibraryRegistered(Context, out ret)`, `OnLibraryUnRegistered(Context, out ret)`, `Create(ExtensionIdent, out ret)` → `IExtension*` | One per library, implemented by the library. In .NET the class must be `CAMAPI.ExtensionFactory` — see [ExtensionFactory boilerplate](../general/extension-entry-points.md#extensionfactory-boilerplate) |
| `IExtensionFactoryContext` | `Constants` (`ICamApiConstants*`), `Paths` (`ICamApiPaths*`) | Passed to the two registration events |
| `IExtensionLazyUnloadable` | `CanUnload` (read/write) | Implement next to the role interface to tell ENCY when the extension can be unloaded — for example, not while its window is open. `ExtensionWindowLazyUnloadable` (DotnetHelper) implements it for a non-modal WPF window: `SetOwnerHandle(appCom)`, `ShowWindow(createWindow, onClosed, onException)`; its `CanUnload` turns `true` when the window closes |
| `IListExtension`, `IListExtensionTypeInfo`, `IListExtensionLibraryInfo` | `Get(index)`, `Count()`, `Add`, `Remove`, `RemoveAt` | `ListExtensionTypeInfoHelper`: `Count()`, `Get(i)`, `EnumerateExtensionTypeInfos()` |

`IExtensionOperationSolver` is an empty interface kept for compatibility with old versions of the
API; a toolpath solver implements `ICamApiTechOperationSolver`.

`IExtensionLibrary` — a library with its extensions: `Info` (`IExtensionLibraryInfo*`) and `Extensions`
(`IListExtension*`), helper `ExtensionLibraryHelper.Info()` / `Extensions()`. `IExtensionLibraryLoader` describes
how extension libraries are loaded: `IsLibraryLoaded(LibraryPath)`, `Load(LibraryPath, out ret)` →
`IExtensionFactory*`, `ClearReferences(LibraryPath)`, `Unload(LibraryPath, out ret)`. No `IExtensionManager`
member returns either of them.

---

## Entry points

An extension class implements `IExtension` and one role interface; its description in the
settings file names the kind, and the kind's `IExtensionTypeInfo…` interface carries the kind's
own fields. Walkthroughs with full boilerplate are in
[Extension Entry Points](../general/extension-entry-points.md); this section is the member
reference.

| Description (type info) | Key in the examples' `*.settings.json` | Role interface | ENCY passes |
|---|---|---|---|
| `IExtensionTypeInfoGlobal` | `Global` | `IExtensionGlobal` | nothing |
| `IExtensionTypeInfoUtility` | `utility` | `IExtensionUtility` | `IExtensionUtilityContext` |
| `IExtensionTypeInfoUtilityRunner` | — | `IExtensionUtilityRunner` | `IExtensionUtilityRunnerContext` |
| `IExtensionTypeInfoOperationPopup` | `operation_popup` | `IExtensionOperationPopup` | `IExtensionOperationPopupBuildContext` |
| `IExtensionTypeInfoGeomModelNodePopup` | `geom_model_node_popup` | `IExtensionGeomModelNodePopup` | `IExtensionGeomModelNodePopupBuildContext` |
| `IExtensionTypeInfoProjectReportPopup` | `project_report_popup` | `IExtensionProjectReportPopup` | item index, `ICamApiProject*` |
| `IExtensionTypeInfoPostprocessorPopup` | `postprocessor_popup` | `IExtensionPostprocessorPopup` | item index, `ICamApiProject*` |
| `IExtensionTypeInfoToolsListPopup` | `tools_list_popup` | `IExtensionToolsListPopup` | item index, `ICamApiProject*` |
| `IExtensionTypeInfoOperationSolver` | `OperationSolver` | `ICamApiTechOperationSolver` | `ICamApiTechOperationSolverInitializeContext`; `ICamApiCLDReceiver*` + `ICamApiTechOperation*` |
| `IExtensionTypeInfoGeomCLDataConverter` | `geom_cldata_converter` | `IExtensionGeomCLDataConverter` | `ICamApiTechOperation*` + downstream `ICamApiCLDReceiver*` |
| `IExtensionTypeInfoNCFilesExporter` | `nc_files_exporter` | `IExtensionNCFilesExporter` | target index, `ICamApiNCGenerationResults*` |
| `IExtensionTypeInfoMainTab` | `main_tab` | `IExtensionMainTab` | `IExtensionMainTabContext` |
| `IExtensionTypeInfoHelpMenuItem` | `help_menu_item` | `IExtensionHelpMenuItem` | `IExtensionHelpMenuItemContext` |
| `IExtensionTypeInfoModelFormerItems` | — (group `model_former_items`) | `IExtensionModelFormerItems` | `IExtensionModelFormerItemsContext` |
| `IExtensionTypeInfoToProjectSerializer` | `project_save_load` | `IExtensionToProjectSerializer` | save / load / initialization / finalization contexts |
| `IExtensionTypeInfoLibraryBuilder` | — (group `library_builder`) | `IExtensionLibraryBuilder` | nothing |
| `IExtensionTypeInfoMacroBuilder` | — | `IExtensionMacroBuilder` | `IExtensionMacroBuilderContext` |
| `IExtensionTypeInfoPLM` | `PLM` | `IExtensionPLM` ([plm.md](plm.md)) | `IPLMParameterValues`, `IPLMItems`, `IPLMCAMProject` and others, per method |

A dash means no example in this repository ships one; `model_former_items` and `library_builder`
are the group ids the API names. To write a settings file without guessing keys, build it with
[`CreateLibrarySettings` / `CreateExtensionTypeInfo`](#settings-files-of-a-library).

**Parameters ENCY passes.** Wrap a COM object that arrives as a parameter of an entry-point method —
a context, a project, a receiver — with `ComWrapper.Adopt(parameter)`: it releases the RCW the
parameter came in, so the object lives exactly as long as the wrapper; do not use the parameter
afterwards. Read the objects a context holds through the wrapper
(`contextCom.InvokeAndWrap(c => c.TechOperation)`) and dispose them before the method returns,
unless the extension keeps them on purpose.

### Type-info fields

Only five descriptions carry fields of their own; the other `IExtensionTypeInfo…` interfaces are
empty markers.

| Description | Fields | Helper |
|---|---|---|
| `IExtensionTypeInfoUtility` | `Caption` (text on the button), `HintText`, `IconPath` (icon of the drop-down menu, relative to the DLL), `LoaderExtensionIdent` (id of another extension that executes this one, when it is not the standard loader), `AutoRun` (the utility runs when ENCY starts, unless the library or the utility is disabled), `Arguments` (`arguments` in the settings file: the command line the utility of an [executable library](#iextensionutility--iextensionutilityrunner) starts the executable with; `${camLauncherPath}` is replaced by the launcher of the ENCY that starts it, `${camPid}` by the process id of that ENCY, `${extensionJsonFolder}` by the folder of the settings file of the library) — all read/write | `ExtensionTypeInfoUtilityHelper`: `GetCaption`/`SetCaption`, `GetHintText`/`SetHintText`, `GetIconPath`/`SetIconPath`, `GetLoaderExtensionIdent`/`SetLoaderExtensionIdent`, `GetAutoRun`/`SetAutoRun`, `GetArguments`/`SetArguments` |
| `IExtensionTypeInfoUtilityRunner` | `FilterTypes` (filter string for the file selection window), `VisibleInEditor` (the runner can be chosen in the utility editor) — read/write | `ExtensionTypeInfoUtilityRunnerHelper`: `GetFilterTypes`/`SetFilterTypes`, `GetVisibleInEditor`/`SetVisibleInEditor` |
| `IExtensionTypeInfoGeomCLDataConverter` | `FilterType` (`"all"` or `"exact"`), `OperationTypes` (`IListString*`) — read-only, set with `SetFilterType(Value)`, `SetOperationTypes(Value)` | `ExtensionTypeInfoGeomCLDataConverterHelper`: `GetFilterType`/`SetFilterType`, `GetOperationTypes`/`SetOperationTypes(IEnumerable<string>)` |
| `IExtensionTypeInfoModelFormerItems` | `FilterType` (`"all"` — every operation, `"exact"` — only `OperationTypes`), `OperationTypes` (XML class names of the operations, as in the converter), `ModelFormerTypes` (tabs of the model panel: `"job_assignment"`, `"part"`, `"restrictions"`, `"workpiece"`; no buttons while the list is empty; turning operations take the buttons only on their workpiece tab) — read-only, set with `SetFilterType`, `SetOperationTypes`, `SetModelFormerTypes` | `ExtensionTypeInfoModelFormerItemsHelper`: `Get…`/`Set…` for the three; the list setters take `IEnumerable<string>` |
| `IExtensionTypeInfoMainTab` | `Caption`, `HintText`, `IconPath` (relative to the folder of the library; empty — no icon), `Order` (tabs go by ascending order: built-in 100 model, 200 machining, 300 simulation; equal orders go by `Id`; 1000 by default) — read/write | `ExtensionTypeInfoMainTabHelper`: `GetCaption`/`SetCaption`, `GetHintText`/`SetHintText`, `GetIconPath`/`SetIconPath`, `GetOrder`/`SetOrder`; constants `MainTabOrders.Model`, `.Machining`, `.Simulation`, `.Default` |

Reach a kind's fields from an `IExtensionTypeInfo` with the `As…()` casts of
`ExtensionTypeInfoHelper`; the cast returns a null wrapper for another kind:

```csharp
using var managerCom = ExtensionManagerHelper.GetInstance();
using var typeInfoCom = managerCom.GetExtensionTypeInfo("My.Extension.Ident");
using var utilityCom = typeInfoCom.AsUtility();
if (!utilityCom.IsNull)
    Console.WriteLine($"{utilityCom.GetCaption()} runs at start: {utilityCom.GetAutoRun()}");
```

### IExtensionGlobal

`OnSCInitializing()` → `TResultStatus` is called when ENCY is initializing, `OnSCFinalizing()` →
`TResultStatus` when it is finalizing. No context is passed: `SystemExtensionFactory.GetApplication()`
returns the running `ICamApiApplication` through
[`ICamApiApplicationSingleton`](application.md#icamapiapplicationsingleton).

### IExtensionUtility / IExtensionUtilityRunner

| Interface | Member | Description |
|---|---|---|
| `IExtensionUtility` | `Run(Context, out ResultStatus)` | Execute the utility |
| `IExtensionUtilityContext` | `CamApplication` (`ICamApiApplication*`) | Main application instance |
| `IExtensionUtilityRunner` | `Execute(Context, out ResultStatus)` | Gives control to a target to execute a special job without the need of a result |
| `IExtensionUtilityRunnerContext` | `UtilButtonContext` (`IUtilButtonContext*`) | Properties of the selected utility (`Uid`, `Name`, `ModulePath`, `Description`, `LoadInfo`, `Hint`, …) |
| | `UtilityContext` (`IExtensionUtilityContext*`) | Context of the utility — the main application |

**Executable library.** A library whose module is an executable (`IExtensionLibraryInfo.LoaderType`
is `eltExecutable`) implements none of these interfaces: its utility starts the executable as a
process of its own with the command line of `IExtensionTypeInfoUtility.Arguments`, and nothing is
loaded into ENCY.

### Popup menus built through a builder — operation and geometry node

Both kinds work the same way: `Build` receives a builder, `AddItem` adds an item together with a
click handler the extension implements, and ENCY calls the handler's `OnItemClicked` when the user
picks the item.

| | Operation in the technology tree (`CAMAPI.TechnologyForm`) | Node of the geometry tree (`CAMAPI.GeometryModelForm`) |
|---|---|---|
| Role interface | `IExtensionOperationPopup.Build(Context, out ResultStatus)` | `IExtensionGeomModelNodePopup.Build(Context, out ResultStatus)` |
| Build context | `IExtensionOperationPopupBuildContext`: `SelectedOperation` (`ICamApiTechOperation*`), `ActiveProject` (`ICamApiProject*`), `OperationPopup` | `IExtensionGeomModelNodePopupBuildContext`: `SelectedNode` (`ICAMAPIGeometryTreeNode*`), `ActiveProject`, `NodePopup` |
| Builder | `ICamApiTechnologyFormOperationPopup` | `ICamApiGeomModelNodePopup` |
| Item | `ICamApiTechnologyFormOperationPopupItem` | `ICamApiGeomModelNodePopupItem` |
| Click handler (you implement) | `ICamApiTechnologyFormOperationPopupItemOnClicked.OnItemClicked(Context, out ResultStatus)` | `ICamApiGeomModelNodePopupItemOnClicked.OnItemClicked(Context, out ResultStatus)` |
| Click context | `IExtensionOperationPopupItemOnClickedContext`: `SelectedOperation`, `ActiveProject`, `PopupItem` | `IExtensionGeomModelNodePopupItemOnClickedContext`: `SelectedNode`, `ActiveProject`, `PopupItem` |

| Builder member (both builders) | Description |
|---|---|
| `GetItems(out ResultStatus)` → `IListString*` | Names of the items, in their original order |
| `GetItem(Name, out ResultStatus)` → item | Item by its unique name; `null` when not found |
| `AddItem(Name, Caption, Enabled, OnClicked, out ResultStatus)` | Add a visible item; an empty `Caption` adds a separator |
| `Clear(out ResultStatus)` | Remove all items |

An item has `Name` (unique), `Caption` (empty — separator) and `Enabled` (a disabled item can
still be visible), all read-only, and `OnClicked` (read/write) — its handler. All members of the
build and click contexts are read/write. `CAMAPI.TechnologyForm` also declares
`ICamApiTechnologyForm`, which has no members.

```csharp
public void Build(IExtensionOperationPopupBuildContext context, out TResultStatus resultStatus)
{
    resultStatus = default;
    try
    {
        using var contextCom = ComWrapper.Adopt(context);
        using var popupCom = contextCom.InvokeAndWrap(c => c.OperationPopup);
        popupCom.Invoke(popup =>
        {
            // MyClickHandler implements ICamApiTechnologyFormOperationPopupItemOnClicked
            popup.AddItem("my_action", "My action", true, new MyClickHandler(), out var status);
            return status;   // Invoke throws on rsError
        });
    }
    catch (Exception e)
    {
        resultStatus.Code = TResultStatusCode.rsError;
        resultStatus.Description = e.Message;
    }
}
```

Examples: [`ExtensionOperationPopup.cs`](../../ExtensionOperationPopup/ExtensionOperationPopupNet/project/main/ExtensionOperationPopup.cs),
[`ExtensionGeomModelNodePopup.cs`](../../GeometryModelNodePopup/NodeFullNameAlert/project/main/ExtensionGeomModelNodePopup.cs).

### Popup menus built from an item list — project report, postprocessor, tools list

`IExtensionProjectReportPopup`, `IExtensionPostprocessorPopup` and `IExtensionToolsListPopup`
(`CAMAPI.ApplicationMainForm`) share one shape: `ItemsCount` (read-only) — number of items the
extension provides, `GetItemCaption(ItemIndex)` → `string`, and
`ExecuteItem(ItemIndex, ActiveProject, out ret)` — run the action of an item.

```csharp
using CAMAPI.ApplicationMainForm;
using CAMAPI.DotnetHelper;
using CAMAPI.Extensions;
using CAMAPI.Project;
using CAMAPI.ResultStatus;

public class MyToolsListPopup : IExtension, IExtensionToolsListPopup
{
    private static readonly string[] Captions = ["Export tools", "Check tools"];

    public IExtensionInfo? Info { get; set; }

    public int ItemsCount => Captions.Length;

    public string GetItemCaption(int itemIndex) => Captions[itemIndex];

    public void ExecuteItem(int itemIndex, ICamApiProject activeProject, out TResultStatus resultStatus)
    {
        resultStatus = default;
        try
        {
            using var projectCom = ComWrapper.Adopt(activeProject);
            // ... item itemIndex
        }
        catch (Exception e)
        {
            resultStatus.Code = TResultStatusCode.rsError;
            resultStatus.Description = e.Message;
        }
    }
}
```

Examples: [`ExtensionProjectReportPopup.cs`](../../Technologist/Operation/ExtensionProjectReportNet/project/main/ExtensionProjectReportPopup.cs),
[`ExtensionPostprocessorPopup.cs`](../../GCodeGeneration/ExtensionPostprocessorPopupNet/project/main/ExtensionPostprocessorPopup.cs),
[`ExtensionToolsListPopup.cs`](../../ProjectToolsList/ExtensionToolsListPopupNet/project/main/ExtensionToolsListPopup.cs).

`IExtensionNCFilesExporter` (`CAMAPI.NCMaker`) has the same shape for export targets:
`TargetsCount`, `GetTargetCaption(TargetIndex)`, `ExportToTarget(TargetIndex, NCGenerationResults, out ret)`
— see [nc-simulation.md](nc-simulation.md#generatenc-and-result-objects) and the example
[`ExtensionNCFilesExporter.cs`](../../GCodeGeneration/ExtensionNCFilesExporter/project/main/ExtensionNCFilesExporter.cs).

### ICamApiTechOperationSolver

| Member | Description |
|---|---|
| `InitSolver(Context, out ResultStatus)` | Initialize the solver with the operation. `ICamApiTechOperationSolverInitializeContext`: `TechOperation` (`ICamApiTechOperation*`), `UpdateHandler` (`ICamApiTechOperationProgressUpdateHandler*`) |
| `FinalizeSolver()` | Clear all references to the objects |
| `GetPropIterator(PageID, out iterator, out ResultStatus)` → `bool` | Iterator (`IST_CustomPropIterator*`) over the properties of the operation the solver can set; `true` when the iterator is not empty |
| `OnPropFilterChanged(ParameterName, Value)` | Filter the properties of the operation the solver can set |
| `MakeWorkPath(cldFormer, TechOperation, out ResultStatus)` | Fill the toolpath: emit CLData commands into `cldFormer` (`ICamApiCLDReceiver*`) |

`ICamApiTechOperationProgressUpdateHandler`: `IsCancelled` (read-only) and
`SetProgressStatus(ProgressStatus, ProgressPercent)` — the progress text and percent.

The commands `MakeWorkPath` emits are those of
[`ICamApiCLDReceiver`](nc-simulation.md#icamapicldreceiver--toolpath-command-stream); the toolpath ends
with the return from `MakeWorkPath`.

The operation of the context (`ICamApiTechOperation`) takes handlers of the
[operation events](project.md#operation-events) through
`RegisterHandler(HandlerIdent, Handler, Events, out ResultStatus)` and
`UnregisterHandler(HandlerIdent, out ResultStatus)`; the weld-seam example below registers its handler in
`InitSolver` and removes it in `FinalizeSolver`. With `ICamApiHandlerTechOperationInitModelFormers` the
solver gets `InitModelFormers(ModelFormer)` when ENCY initializes the models of the job assignment of the
operation, and can declare there which model items the job assignment supports
(`ICamApiModelFormer.MakeSupportedItems`).

Examples:

- [`ExtensionOperationSimpleNet.cs`](../../Operation/ExtensionOperationSimpleNet/project/main/ExtensionOperationSimpleNet.cs) — the
  minimal solver: a rectangle or a circle by layers, from the parameters of the operation.
- [`ExtensionOperationWeldSeamNet.cs`](../../Operation/ExtensionOperationWeldSeamNet/project/main/ExtensionOperationWeldSeamNet.cs)
  ([README](../../Operation/ExtensionOperationWeldSeamNet/project/main/README.md)) — weld seams in the job
  assignment of an extension operation: `InitSolver` registers an
  `ICamApiHandlerTechOperationInitModelFormers` handler that gives the job assignment the **Weld seam** button
  of the Welding 5D/6D operations, `FinalizeSolver` unregisters it, and `MakeWorkPath` reads the seams
  (`ICamApiWeldSeamModelItem`, `ICamApiCurve5DModelItem`) and passes each along its curve. It also wraps every
  parameter with `ComWrapper.Adopt` and keeps only the operation from `InitSolver` to `FinalizeSolver`; its
  `ExtensionFactory` adds the description of the operation to `UserOperationsList.xml` in
  `OnLibraryRegistered` and removes it in `OnLibraryUnRegistered`.

### IExtensionGeomCLDataConverter

| Member | Description |
|---|---|
| `GetCLDReceiverWrapper(TechOperation, Receiver, out ret)` → `ICamApiCLDReceiver*` | Return a wrapper over the existing receiver; the wrapper manages the commands given to the wrapped receiver |
| `FinalizeConverter()` | Clean all resources the converter used, especially COM objects |

`CLDRecevierWrapperDefault` (DotnetHelper — the class name is spelled this way) forwards every
command to the receiver passed to its constructor through `virtual` methods and is `IDisposable`:
derive from it and override only the commands to change. Example:
[`ExtensionGeomCLDataConverter.cs`](../../CLData/ExtensionGeomCLDataConverterNet/project/main/ExtensionGeomCLDataConverter.cs).

### IExtensionMainTab

A page of its own among the main tabs of the main window (desktop application on Windows only;
one page per application). The page takes the left panel; the 3D view stays as the last built-in
tab showed it. ENCY shows the button from `IExtensionTypeInfoMainTab` without loading the
extension, loads it when the tab is opened for the first time and keeps it until the application
closes, the extension is disabled or removed, or a library of extensions is installed or removed;
the next opening creates the page anew.

| Member | Description |
|---|---|
| `CreatePage(Context, out ResultStatus)` | Create the page: one child window in `Context.HostWindowHandle`. Called once, before the first `OnShow` |
| `OnShow(Context, out ResultStatus)` | The tab has become active, its page is shown |
| `OnHide(Context, out ResultStatus)` | Another tab has become active, the page is hidden; ENCY takes the focus back from the page itself |
| `DestroyPage(Context, out ResultStatus)` | Destroy the window of the page on its thread. May return before the window is destroyed: ENCY waits for the window up to 5 seconds, serving the calls the page makes meanwhile, then frees the extension. While the window stays ENCY does not free the extension, though removing its library unloads it anyway |

`IExtensionMainTabContext`: `CamApplication` (`ICamApiApplication*`) and `HostWindowHandle`
(`int64`; the same from `CreatePage` to `DestroyPage`; ENCY keeps the size of the child window
equal to the client area of this window). The context lives only during the call.

The page lives on a thread of the extension, and ENCY waits for that thread while it moves the
focus or closes the page: the thread processes its messages at once and runs long work in the
background. It must not call ENCY directly — `ICamApiApplicationMainForm.SetActiveMainTab`
included. `MainTabPageHost` (DotnetHelper) does all of this: `MainTabPageHost.Create(context, app => content)`,
`CamApplication`, `Dispatcher`, `Handle`, `Dispose()`; `MainTabPageHost.Create(hostWindowHandle, () => content)`
takes only the handle, and its `CamApplication` then throws. Walkthrough:
[IExtensionMainTab in the guide](../general/extension-entry-points.md#iextensiontypeinfomaintab--iextensionmaintab).
Example: [`ExtensionMainTab.cs`](../../UI/ExtensionMainTabNet/project/main/ExtensionMainTab.cs).

### IExtensionHelpMenuItem

An item of its own in the help menu of the main window (in prime — the button with the arrow at the
right of the title bar, hint **Context Help**), after the built-in items; the items
of several extensions go as `IExtensionManager.GetExtensionTypeInfos` gives them, a greater priority
first. `IExtensionHelpMenuItem` and `IExtensionHelpMenuItemContext` are declared in `CAMAPI.Application`,
the description `IExtensionTypeInfoHelpMenuItem` in `CAMAPI.Extensions`.

ENCY shows the item from `IExtensionTypeInfoHelpMenuItem` without loading the extension, loads the
extension when the user clicks the item, calls `Run` on the main thread and frees the extension after
the call. An extension whose window stays open after `Run` implements `IExtensionLazyUnloadable`, as a
utility does. While ENCY runs as a tab of prime, the help menu of prime shows the items of the extensions
of the ENCY of the current tab: on the start page, before a project is opened or created, the help menu
has no items of extensions. ENCY without prime shows them in its own help menu.

| Member | Description |
|---|---|
| `Run(Context, out ResultStatus)` | The user has clicked the item. `rsError` comes to the user as the notification **Help menu item** |

`IExtensionHelpMenuItemContext`: `CamApplication` (`ICamApiApplication*`). The context lives only during
the call: keep the objects taken from it, not the context itself.

`IExtensionTypeInfoHelpMenuItem` — the `help_menu_item` object of the settings file: `Caption` (`caption`,
the text of the item; the id when empty), `HintText` (`hint_text`), `IconPath` (`icon_path`, relative to the
folder of the library; empty — no icon). Helpers: `ExtensionTypeInfoHelpMenuItemHelper`
(`GetCaption` / `SetCaption`, `GetHintText` / `SetHintText`, `GetIconPath` / `SetIconPath`) on the wrapper
`AsHelpMenuItem()` gives from an `IExtensionTypeInfo`.

```json
"extensions": [
    {
        "help_menu_item": {
            "id": "Extension.HelpMenuItem.Net",
            "name": "Quick start in the help menu by C#",
            "caption": "Quick start with the CAM API (C#)",
            "hint_text": "Links to the documentation, the lessons and the examples of the CAM API",
            "icon_path": "HelpMenuItemIcon.png"
        }
    }
]
```

The main window lists the items (`ICamApiMainFormUiInfo.GetUiHelpMenuItems`) and clicks one from code
(`ICamApiApplicationMainForm.RunHelpMenuItem`) — see
[ui.md → ICamApiMainFormUiInfo](ui.md#icamapimainformuiinfo--ui-state-snapshot). Example:
[`UI/ExtensionHelpMenuItemNet`](../../UI/ExtensionHelpMenuItemNet/project/main/README.md).

### IExtensionModelFormerItems

Adds buttons to the toolbars of the tabs of the model panel of an operation (job assignment,
part, restrictions, workpiece) and edits model items. ENCY loads the extension when the panel
shows an operation that matches its `IExtensionTypeInfoModelFormerItems` and frees it when the
project is closed or another one is opened. Windows of the extension that edit the operations
close on `ICamApiHandlerApplicationActiveProjectChanged`: ENCY sends it before it frees the
operations of the project.

| Member | Description |
|---|---|
| `GetButtons(Context, Buttons, out ResultStatus)` | Add the buttons of the tab into `Buttons`. Called when the tab is shown and when the selection of the geometry model changes; ENCY replaces the extension's buttons on the tab with the added ones |
| `OnClick(ButtonId, Context, out ResultStatus)` | The user pressed the button. ENCY neither locks its interface nor closes the edit session of the model former (`ICamApiModelFormer.BeginEdit`) for the extension |
| `OnEdit(ModelItem, Context, out ResultStatus)` → `bool` | The user pressed Properties for `ModelItem` (`ICamApiModelItem*`); return `true` when the extension edits the item |

`OnEdit` order: ENCY asks first the extension whose id the item keeps in
`ICamApiModelItem.ExtensionId` — the extension writes its own `IExtensionTypeInfo.Id` there when it
adds the item; the id is saved with the project and kept by a copy of the item. With an empty id,
or when that extension is not installed, returns `false` or fails, ENCY asks the other extensions
of the tab one by one, and edits the item in its own window when none does.

| Interface | Members |
|---|---|
| `IExtensionModelFormerItemsContext` | `CamApplication` (`ICamApiApplication*`; `null` in another application built on the ENCY kernel), `Operation` (`ICamApiTechOperation*`), `ModelFormerType` (`TModelFormerType`: `amfJobAssignment`, `amfPart`, `amfRestrictions`, `amfWorkpiece`), `ModelFormer` (`ICamApiModelFormer*`), `IsModal` (the tab shows its windows modally, and the extension's windows are expected to be modal as well), `Application` (`IUnknown*` — `ICamApiApplication` in ENCY, the host's application interface elsewhere). Lives only during the call: keep the objects taken from it, not the context |
| `IExtensionModelFormerItemsButtons` | `Add(Id, out ResultStatus)` → `IExtensionModelFormerItemsButton*`; fails when the extension has already added a button with this `Id` in this call |
| `IExtensionModelFormerItemsButton` | `Id` (read-only), `Caption`, `HintText`, `IconPath` (relative to the folder of the library; empty — no icon), `Enabled` (`true` by default) |

No DotnetHelper wrapper exists for these interfaces; implement them directly:

```csharp
using CAMAPI.Application;
using CAMAPI.Extensions;
using CAMAPI.ModelFormerTypes;
using CAMAPI.ResultStatus;

public class MyModelItems : IExtension, IExtensionModelFormerItems
{
    public IExtensionInfo? Info { get; set; }

    public void GetButtons(IExtensionModelFormerItemsContext context, IExtensionModelFormerItemsButtons buttons,
        out TResultStatus resultStatus)
    {
        resultStatus = default;
        try
        {
            var button = buttons.Add("add_my_item", out resultStatus);
            if (resultStatus.Code == TResultStatusCode.rsError)
                return;
            button.Caption = "Add my item";
            button.HintText = "Adds an item built by the extension";
        }
        catch (Exception e)
        {
            resultStatus.Code = TResultStatusCode.rsError;
            resultStatus.Description = e.Message;
        }
    }

    public void OnClick(string buttonId, IExtensionModelFormerItemsContext context, out TResultStatus resultStatus)
    {
        resultStatus = default;
        // build the item through context.ModelFormer and write Info's type id into its ExtensionId
    }

    public bool OnEdit(ICamApiModelItem modelItem, IExtensionModelFormerItemsContext context,
        out TResultStatus resultStatus)
    {
        resultStatus = default;
        return false; // let another extension or ENCY edit the item
    }
}
```

### IExtensionToProjectSerializer

Keeps extension-owned files inside the project. ENCY calls it after the core project data. When
the extension type is disabled or unavailable, ENCY does not call it and keeps the previous files
unchanged.

| Member | Description |
|---|---|
| `NewProjectInitialized(Context, out ResultStatus)` | Initialize state for a newly created empty project before its first save. A loaded snapshot initializes state in `DeserializeFromProject` instead |
| `SerializeToProject(SaveContext, out ResultStatus)` | Write the state needed to restore this project. Reuse an unchanged file returned by `GetFileNameInSnapshot`, or create one with `GetFileWriteStream`, finish writing it and pass its actual name to `IncludeFileToSnapshot`. Every file of the saved state must be included |
| `DeserializeFromProject(LoadContext, out ResultStatus)` | First create or reset all runtime state for `ProjectDocumentId`, then look up the files. An empty name means nothing was saved for that purpose, so the defaults stay |
| `ProjectFinalized(Context, out ResultStatus)` | Release extension state right before the fully constructed project is freed |

| Context | Members |
|---|---|
| all four | `ProjectDocumentId` (matches `ICamApiProject.Id`), `ProjectInstanceId` (`UInt64`, stable identity of the live project object; unchanged when `ProjectDocumentId` changes during Save As), `ProjectInstance` (`ICamApiProject*`, valid only during the callback — do not keep it; on load it may not be the active project yet) |
| `ICamApiExtensionProjectSaveContext` | `SaveMode` (open set: `Project`, `Autosave`, `ForeignProject`, `TunerProject`), `IsNewPlacement` (saving to a different container, including the first save), `GetFileNameInSnapshot(Purpose, out ResultStatus)` → `string` (relative path of the first previous file with that purpose; empty with success when none), `GetFileWriteStream(DesiredInnerFileName, Purpose, Compression, out ActualFileName, out ResultStatus)` → `IStream*` (new file, path relative to this extension's folder; not included until `IncludeFileToSnapshot`), `IncludeFileToSnapshot(FileName, out ResultStatus)` (include a previous file or a finished new one; closes its write stream) |
| `ICamApiExtensionProjectLoadContext` | `GetFileNameInSnapshot(Purpose, out ResultStatus)` → `string`, `GetFileReadStream(FileName, out ResultStatus)` → `IStream*` (stream lives only during the callback) |
| `ICamApiExtensionProjectInitializationContext`, `ICamApiExtensionProjectFinalizationContext` | only the three common members |

`Purpose` is optional metadata — it may be empty or shared by several files, and lookup returns the
first match in snapshot order. Record the names of further files in a manifest of your own and
look the manifest up by a unique purpose. File names inside one extension's snapshot must be
unique. With a `Compression` other than `efcNone` the write stream is sequential only: do not seek
or change its size, and finish writing before `IncludeFileToSnapshot`.

`ExtensionProjectContextHelper` wraps the contexts on `ComWrapper`: `ProjectDocumentId()`,
`ProjectInstanceId()`, `ProjectInstance()` (dispose it before the callback returns), `SaveMode()`,
`IsNewPlacement()`, `IsAutosave()`, `IsUsualProjectSave()`, `GetFileNameInSnapshot(purpose)`,
`GetFileWriteStream(name, purpose[, compression])` → `(Stream Stream, string ActualFileName)`,
`IncludeFileToSnapshot(fileName)`, `GetFileReadStream(fileName)` → `Stream` — these throw on
`rsError`; the `Try…` variants return the status instead. `ExtensionProjectSaveModes` holds the
save-mode strings (`Project`, `Autosave`, `ForeignProject`, `TunerProject`, `MachineSetup`).

```csharp
// members of a class implementing IExtension, IExtensionToProjectSerializer;
// MyState is your own serializable class, the field is: private MyState _state = new();
public void SerializeToProject(ICamApiExtensionProjectSaveContext saveContext, out TResultStatus resultStatus)
{
    resultStatus = default;
    try
    {
        using var context = ComWrapper.Adopt(saveContext);
        var (stream, fileName) = context.GetFileWriteStream("state.json", "manifest", TExtensionFileCompression.efcNormal);
        using (stream)
            JsonSerializer.Serialize(stream, _state);
        context.IncludeFileToSnapshot(fileName);
    }
    catch (Exception e)
    {
        resultStatus.Code = TResultStatusCode.rsError;
        resultStatus.Description = e.Message;
    }
}

public void DeserializeFromProject(ICamApiExtensionProjectLoadContext loadContext, out TResultStatus resultStatus)
{
    resultStatus = default;
    _state = new MyState(); // reset first
    try
    {
        using var context = ComWrapper.Adopt(loadContext);
        var fileName = context.GetFileNameInSnapshot("manifest");
        if (fileName.Length == 0)
            return; // nothing saved: the defaults stay
        using var stream = context.GetFileReadStream(fileName);
        _state = JsonSerializer.Deserialize<MyState>(stream) ?? new MyState();
    }
    catch (Exception e)
    {
        resultStatus.Code = TResultStatusCode.rsError;
        resultStatus.Description = e.Message;
    }
}
```

Example (manifest, reuse of unchanged files, Save As): [`ProjectSerializer.cs`](../../Project/ExtensionProjectSaveLoadNet/project/main/ProjectSerializer.cs).

### IExtensionLibraryBuilder — building an extension library

An extension of the `library_builder` group creates builders of extension libraries for one
source language. List them with `GetExtensionTypeInfos("library_builder")`, get one with
`GetSingletonExtension(id)` and query `IExtensionLibraryBuilder` from it. Known id:
`Extension.LibraryBuilder.CSharp` — a C# project with one `*.csproj` and `*.cs` files, compiled
without the .NET SDK installed; of the `*.csproj` only assembly references and compiler options are
used, the CAMAPI SDK package is replaced with the API assemblies of this ENCY, and any other
`PackageReference` or `ProjectReference` is reported as `ELB0006`. A project that references the SDK
package gets the [license check](#license-check-inside-an-assembly) and its mark, as with the SDK
package itself.

| Interface | Members |
|---|---|
| `IExtensionLibraryBuilder` | `CreateBuilder(out ResultStatus)` → `ICamApiExtensionLibraryBuilder*`; fails with the reason when the build environment of the language is not usable |
| `ICamApiExtensionLibraryBuilder` | `ProjectPath` (full path to the project folder or its project file), `OutputFolder` (empty — the `bin` subfolder of the project; a relative path is taken from the project folder; two builds must not write into one folder at once), `Run(out ResultStatus)` → `ICamApiExtensionLibraryBuild*` (returns at once; fails while the previous build of this builder runs) |
| `ICamApiExtensionLibraryBuild` | `State` (`TExtensionLibraryBuildState`), `WaitFor(Timeout)` → `bool` (milliseconds, negative — no limit; `true` when the build has ended), `Cancel(out ResultStatus)` (does nothing once the build has ended or started writing its files), `Diagnostics`, `LibraryPath`, `SettingsPath` (empty unless the build succeeded, or when the project has no `*.settings.json`) |
| `ICamApiExtensionLibraryBuildDiagnosticList` | `Count()`, `Get(Index)`, `Text()` — all messages, one per line (`"full path(line,col): error CS0246: text"` or `"error ELB0001: text"`); informational compiler messages are not included |
| `ICamApiExtensionLibraryBuildDiagnostic` | `Severity` (`elbdsError` — prevents the build, `elbdsWarning`), `Code`, `FilePath`, `Line`, `Column` (one-based; 0 when not bound to a line), `Description` |

`TExtensionLibraryBuildState`: `elbsRunning`, `elbsSucceeded` (the library and its
`*.settings.json` are in the output folder), `elbsFailed`, `elbsCancelled` (for both, the files in
the output folder are as they were before the build).

Builder codes: `ELB0001` — `ProjectPath` is not a full path, does not exist or has no `*.csproj`;
`ELB0002` — several `*.csproj`; `ELB0003` — the project file cannot be read; `ELB0004` — no `*.cs`
files; `ELB0005` — a referenced assembly is not found or is not a .NET assembly; `ELB0006` — an
unsupported project item is ignored; `ELB0007` — the project's `*.settings.json` is ambiguous or
its `module_path`, read next to the built library, does not point to it; `ELB0008` — the library
file in the output folder is busy, loaded by ENCY; `ELB0009` — the files cannot be written to the
output folder; `ELB0010` — internal error of the builder.

A library loaded from the output folder keeps its file busy: release it with
`IExtensionManager.FreeLibrary(LibraryPath)`, or build into another folder before the next `Run`
and remove the registration of the previous folder with `UnRegisterLibrary`.

```csharp
using var builderExtensionCom = LibraryBuilderExtensionHelper.GetCSharpLibraryBuilder();
using var builderCom = builderExtensionCom.CreateBuilder();   // throws when the C# environment is not usable
builderCom.SetProjectPath(@"C:\Sources\MyExtension");
builderCom.SetOutputFolder("");                                // the bin subfolder of the project

using var buildCom = builderCom.Run();
buildCom.WaitFor(-1);
if (buildCom.GetState() != TExtensionLibraryBuildState.elbsSucceeded)
{
    using var diagnosticsCom = buildCom.GetDiagnostics();
    throw new Exception(diagnosticsCom.GetText());
}

using var managerCom = ExtensionManagerHelper.GetInstance();
using var libraryInfoCom = managerCom.RegisterLibrary(TStorageType.stCurrentUser, buildCom.GetSettingsPath());
```

Helpers: `LibraryBuilderExtensionHelper` (`Group`, `CSharpId`, `GetLibraryBuilder(id)`,
`GetCSharpLibraryBuilder()`, `CreateBuilder()`), `ExtensionLibraryBuilderHelper`
(`GetProjectPath`/`SetProjectPath`, `GetOutputFolder`/`SetOutputFolder`, `Run()`,
`TryRun(out status)`), `ExtensionLibraryBuildHelper` (`GetState`, `WaitFor`, `Cancel`,
`GetDiagnostics`, `GetLibraryPath`, `GetSettingsPath`), `ExtensionLibraryBuildDiagnosticListHelper`
(`Count`, `GetItem`, `GetText`), `ExtensionLibraryBuildDiagnosticHelper` (`GetSeverity`, `GetCode`,
`GetFilePath`, `GetLine`, `GetColumn`, `GetDescription`).

---

## IExtensionMacroBuilder — adding a macro language

A macro-builder extension teaches ENCY how to turn a recorded command sequence into a
runnable macro in one particular language. The built-in `dotnet` and `spr` builders are
exactly such extensions; the macro manager dispatches to one of them by
`ICamApiMacroInfo.LanguageId`.

This is the *producer* side. To merely record, build or run macros from a plugin, use
[`ICamApiMacroManager`](application.md#icamapimacromanager) instead — you do not need this
interface.

| Method | Description |
|---|---|
| `CheckEnvironment(languageSettings, out ret)` | Verify the toolchain is usable (compiler reachable, references resolvable). `languageSettings` is `ICamApiMacroBuilderLanguageSettings*`. `rsError` + `Description` on failure |
| `SetupEnvironment(languageSettings, out ret)` | Try to repair the environment so `CheckEnvironment` passes; no-op for languages needing no external tooling |
| `AddCommand(data)` | Feed one recorded command (`ICamApiMacroCommandData`) into the builder |
| `AddCommandSetDriveFaceItemProperties(OperationGuid, ItemCaption, AlternateFrontSide, AlternateStreamlines, StepAmount, StepMethod, CurvesDistribution, Stock, Faces, ItemPointer)` | Record a drive-face item property change. Separate from `AddCommand` because it carries a **string list** (`Faces`, `IListString*`), which the scalar command bag cannot hold. `StepMethod` and `CurvesDistribution` are integer ordinals of enums the API does not publish; `ItemPointer` identifies the edited item (0 — not provided) |
| `AddCommandAddFixture(OperationGuid, AddType)` | Record an "add fixture" command (`TFixtureAddType` of `CAMAPI.ModelFormerTypes`: `aftChuck` = 0, `aftVise` = 1, `aftClamp` = 2, `aftNode` = 3) |
| `CreateMacro(Context, mainSettings, languageSettings, out ret)` → `string` | Generate the macro **source** from the accumulated commands (`Context` is `IExtensionMacroBuilderContext*`, `mainSettings` is `ICamApiMacroBuilderSettings*`); returns its path. A new file each call — not yet runnable |
| `Build(Id, Caption, Description, MacroPath, out ret)` → `string` | Compile the source into something ENCY can execute. Stateless |
| `OpenInEditor(MacroPath, Context, out ret)` | Open the source for editing in whatever is native for the language (project folder in VS Code, host scripting IDE, …) |
| `Reset()` | Drop all accumulated commands |

`IExtensionMacroBuilderContext` carries a single member — `CamApplication`
(`ICamApiApplication*`).

> **Always `Reset()` around a build.** The builder instance is shared and long-lived, so a
> failed build otherwise leaves its commands behind and they leak into the next macro until
> ENCY restarts.

---

## IExtensionLogger

`IExtensionLogger` is the unified logging sink for the extension system. Obtain it via `ExtensionManagerHelper.Logger()` or from `IExtensionManager.Logger`. `ExtensionLoggerHelper` has a method of the same name for each member below, called on the `ComWrapper<IExtensionLogger>` directly. The event types are listed in [TLogEventType](application.md#tlogeventtype--logitem).

| Method | Level | Notes |
|---|---|---|
| `Debug(message)` | Debug | Detailed diagnostic output, typically suppressed in production. |
| `Verbose(message)` | Verbose | Finer-grained than Info, coarser than Debug. |
| `Info(message)` | Info | Normal operational messages. |
| `Head(message)` | Head | Section headings or major milestones in a log sequence. |
| `Warning(message)` | Warning | Recoverable anomalies. |
| `Error(message)` | Error | Non-recoverable failures. |
| `Log(Event)` | Any | Low-level: supply a `LogItem` struct with event type and message directly. |
| `IsEventTypeActive(EventType)` | — | Returns `true` if the given `TLogEventType` is currently being collected. Use to skip expensive message construction. |
| `Notify(eventType, message, Title)` | Any | Sends a visible notification to the user in the main application UI in addition to writing to the log. **Obsolete:** `ICamApiNotificationManager.Add` (from `ICamApiApplication.GetNotificationManager`) shows the same notification and returns its key and status. |

**Usage example:**

```csharp
using var loggerCom = ExtensionManagerHelper.Logger();
if (loggerCom.IsNull)
    throw new Exception("Logger unavailable");

var values = new[] { 1, 2, 3 };
if (loggerCom.IsEventTypeActive(TLogEventType.leDebug))
    loggerCom.Debug("Values: " + string.Join(", ", values));

loggerCom.Info("Toolpath calculation started");
loggerCom.Warning("No geometry assigned — using defaults");
loggerCom.Error("CLD receiver is null");
```

---

## License check inside an assembly

Starting with SDK 3.0.25 (dev builds: from 3.0.25-dev.1), `EncySoftware.CAMAPI.SDK.Net` compiles the
file `CamApiLicenseCheck.cs` into every C# project on .NET 5 or later that references the package: a
module initializer and the mark `[assembly: AssemblyMetadata("CamApiLicenseCheck", "1")]`. ENCY checks
such an assembly starting with the nightly build 3.6.1-dev.18.

When the assembly is loaded into the ENCY process — by the extension manager or by any other code,
for example `Assembly.LoadFrom` in another extension — the initializer asks the extension manager to
check the file of this assembly before any other code of the assembly runs. The rules are those of
loading an extension: the `*.license` sidecar, the SDK stamp, the right to run a paid extension (see
[TExtensionLicenseStatus](#textensionlicensestatus)).

| Where the assembly is loaded | What happens |
|---|---|
| ENCY, the check passes | The assembly works |
| ENCY, the check refuses | The initializer throws `InvalidOperationException("<full assembly name>: <reason>")`, and the assembly does not work in this process any more. ENCY logs `Module <path> is not allowed to run: <reason>` |
| Outside ENCY — unit tests, your own tools — or not on Windows | The check does nothing |
| ENCY without the extension manager, before the manager is created, or without its entry point for the check | The check does nothing |

- **Projects that get it.** C# 9 or later (`LangVersion`) and .NET 5 or later. A netstandard,
  .NET Framework or VB project gets neither the check nor the mark.
- **Dependencies as files.** An assembly loaded from bytes has no file, so in ENCY its check
  refuses it: Costura.Fody, assemblies embedded as resources, `Assembly.Load(byte[])`. Put the
  dependencies as files next to the library.
- **`<CamApiLicenseStamp>false</CamApiLicenseStamp>`** turns off the license stamp only; the check
  and the mark stay.
- **Paid extensions.** The extension store accepts a paid extension only when it is built with an
  SDK that has the check — the mark `CamApiLicenseCheck` is `1`.
- **Built inside ENCY.** [`IExtensionLibraryBuilder`](#iextensionlibrarybuilder--building-an-extension-library)
  compiles the same check and mark into a project that references the SDK package.

---

## Enumerations

### TExtensionLoaderType

| Value | Meaning |
|---|---|
| `eltManagedDll` (0) | Managed DLL, loaded and unloaded by the API |
| `eltNativeDll` (1) | Native DLL, loaded and unloaded by the API |
| `eltCore` (2) | Core extension, included in the core of the main application |
| `eltExecutable` (3) | Executable: its utility starts the executable as a process of its own, nothing is loaded into ENCY (see [executable library](#iextensionutility--iextensionutilityrunner)) |

### TExtensionUnloadMode

The settings file sets it in `unload_mode` (the examples use `"umBeforeProgramFinalization"`).

| Value | Meaning |
|---|---|
| `umJustAfterExecution` (0) | Unload the extension just after its method has run |
| `umBeforeProgramFinalization` (1) | Unload only before the main application finalizes |
| `umManuallyFromUI` (2) | Unload through the user interface or before the main application finalizes |

### TExtensionLicenseStatus

Result of checking the `*.license` sidecar of a library (`IExtensionLibraryInfo.LicenseStatus`).

| Value | Meaning |
|---|---|
| `lsUnsigned` (0) | No sidecar next to the `*.settings.json`: the library was not published through the store. A native library is loaded unless `lsNoSidecar` refuses it. A .NET one is loaded when its license stamp matches the license ENCY runs on, it is signed by the vendor of ENCY, or it carries no SDK stamp and is built with an SDK that predates it |
| `lsValid` (1) | The sidecar is signed by a trusted key and matches the files on disk |
| `lsMalformed` (2) | The sidecar cannot be read: broken JSON, unsupported `formatVersion` or algorithm |
| `lsUnknownKey` (3) | The sidecar is signed by a key that is not trusted |
| `lsBadSignature` (4) | The signature does not match the payload |
| `lsFileMismatch` (5) | The signature is valid, but a file on disk differs from the one listed in the payload |
| `lsNoEntitlement` (6) | The extension is paid, but there is no license container for it |
| `lsNoStamp` (7) | No sidecar and the .NET module carries no license stamp — built with the new SDK without an ENCY license, or not referencing `CAMAPI.Extensions` at all — and is not signed by the vendor of ENCY, so it is not loaded (a module built with an SDK older than the SDK stamp is loaded instead). Also the module of a paid extension that carries no SDK stamp, even next to its sidecar |
| `lsStampMismatch` (8) | No sidecar and the license stamp of the .NET module names another company or license than the one ENCY runs on, and the module is not signed by the vendor of ENCY, so it is not loaded |
| `lsNoSidecar` (9) | The `*.settings.json` of a native library lies in a store folder (the extensions folder or [`install_folder`](#registerlibraryfromfolder)) and the store of this ENCY issues sidecars, but there is no sidecar next to it: the library is neither installed nor loaded, and the error reads `Extension <module file name> has no license file: reinstall it from the Extension Store` |

`lsNoSidecar` comes with the nightly build ENCY 3.6.1-dev.18.

A .NET assembly built with SDK 3.0.25 (dev builds: from 3.0.25-dev.1) runs the same check itself
whenever it is loaded into ENCY, by the extension manager or by any other code — see
[License check inside an assembly](#license-check-inside-an-assembly).

### TExtensionEntitlementStatus

Verdict on the license container of a paid extension, given by `IExtensionEntitlementProvider` —
an interface the host application, which owns the protection subsystem, implements and hands to the
extension manager (the manager itself knows nothing about license containers). The verdict of the last
check of a library is `IExtensionLibraryInfo.EntitlementStatus`, with `EntitlementCode` and
`EntitlementExpiresAt` ([IExtensionLibraryInfo](#getlibrariesinfo)).

| Value | Meaning |
|---|---|
| `esGranted` (0) | A valid license of the container is activated on this computer |
| `esNoLicense` (1) | No license of the container is activated on this computer, or none of them fits this ENCY |
| `esExpired` (2) | A license of the container is activated on this computer, but its term is over |
| `esRejected` (3) | A license file of the container is on this computer, but the protection subsystem does not accept it for this ENCY. Of the checks of `IExtensionEntitlementProvider`, only `CheckContainerWithCode` tells it from `esNoLicense` |

`IExtensionEntitlementProvider`: `HasContainer(ContainerGuid)` → `bool` (the user may run the paid
extension; `ContainerGuid` in `{XXXXXXXX-XXXX-XXXX-XXXX-XXXXXXXXXXXX}` form, as in the `*.license`
sidecar), `CheckContainer(ContainerGuid, out ExpiresAt)` → `TExtensionEntitlementStatus` (the same check
with the reason of a refusal; `ExpiresAt` is an OLE date — the end of the right for `esGranted`, the date
it ran out for `esExpired`, 0 when the license has no end or there is none; the answer follows the license
files on disk and the calendar: a license removed or run out refuses the next call),
`CheckContainerWithCode(ContainerGuid, out ExpiresAt, out Code)` → `TExtensionEntitlementStatus` (the same
check as `CheckContainer`, but a license file the protection subsystem rejects is `esRejected` with the code
of the protection subsystem in `Code`, 0 for any other answer, and `esNoLicense` means that no license file
of the container is on this computer), `GetCompanyID()` (id of the client company the license of ENCY is
issued to; 0 for a license issued before the company id existed, or without a license) and
`GetLicenseID()` (global id of the license of ENCY; 0 without a license).

### TExtensionFileCompression

Compression of a file created by `ICamApiExtensionProjectSaveContext.GetFileWriteStream`:
`efcNone` (0), `efcFastest` (1), `efcNormal` (2), `efcMax` (3).

`TStorageType` and `TStorageField` are in [IExtensionStorage / TStorageType](#iextensionstorage--tstoragetype);
`TExtensionLibraryBuildState` and `TExtensionLibraryBuildDiagnosticSeverity` in
[IExtensionLibraryBuilder](#iextensionlibrarybuilder--building-an-extension-library).

---

## Tech solvers (CAMAPI.TechSolvers)

`CAMAPI.TechSolvers` holds stand-alone solver objects that ENCY provides as system extensions —
they are called by extensions, not implemented by them. `ICamApiPointSnapper`,
`ICamApiEdgeAnalyzer`, `ICamApiShapeAnalyzer` and their `ICamApiFaceListBuilder` /
`ICamApiPoint3DList` are documented in [geometry.md](geometry.md).

### ICamApiRouteVoyager — optimal route between points

| Member | Description |
|---|---|
| `GroupByPlanes` (read/write) | Group points by planes |
| `AddPoint5D(point)` → `int` | Add a `TST5DPoint` to the route; returns its zero-based index |
| `GetOptimalRoute(callback_, out ResultStatus)` | Find the optimal route between the points and call `callback_.ExecuteAction(index)` for each point |

The caller implements `ICamApiRouteVoyagerGetOptimalRouteCallback.ExecuteAction(index)`.
`RouteVoyagerHelper.Create()` makes a new instance (system extension `Extension.Helper.RouteVoyager`);
the voyager keeps its points and `GroupByPlanes` and has no reset, so create one per route. The
helper also has `GroupByPlanes()` / `SetGroupByPlanes(value)`, `AddPoint5D(point)` and
`GetOptimalRoute(callback)`, which throws on `rsError`.

```csharp
using var voyagerCom = RouteVoyagerHelper.Create();
voyagerCom.SetGroupByPlanes(true);
foreach (var point in points)          // IEnumerable<TST5DPoint>
    voyagerCom.AddPoint5D(point);

var collector = new RouteCollector();
voyagerCom.GetOptimalRoute(collector);
// collector.Order: indices of the points in route order

class RouteCollector : ICamApiRouteVoyagerGetOptimalRouteCallback
{
    public List<int> Order { get; } = new();

    public void ExecuteAction(int index) => Order.Add(index);
}
```
