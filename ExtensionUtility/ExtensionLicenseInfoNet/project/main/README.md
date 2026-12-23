# ExtensionLicenseInfo usage example

This example demonstrates a utility extension that greets the user by the name of the ENCY account and shows the license ENCY runs under: its edition and term, whose license it is, how ENCY gets it and whether its maintenance is valid. It reads the real account and license of the running ENCY.

The example uses SDK `EncySoftware.CAMAPI.Sdk.Net` 3.0.25-dev.29 and needs an ENCY develop build of that SDK or newer.

# How it works

`ExtensionLicenseInfo.Run` wraps `context.CamApplication` in `ComWrapper` and shows a message box with the card:

1. `applicationCom.UserAccount()` gives the account ENCY is signed in with. `DisplayName()` reads the `name` claim of the access token of the account. It is empty when ENCY is not signed in, the token carries no name or the server gave no token; the card then says that the user is not signed in. `DisplayName` is a method of the helper `UserAccountHelper`, not of `ICamApiUserAccount`. It gets the token first, so it may block ENCY for up to 15 seconds when the server does not answer.
2. `applicationCom.LicenseInfo()` gives `ICamApiLicenseInfo`, the `LicenseInfo` property of `ICamApiApplication`. The helper `LicenseInfoHelper` reads it:
   - `Edition()` - name of the edition, for display only: it may be localized, so do not branch on it. Empty without a license.
   - `IsTrial()` - the license is a trial one.
   - `ExpirationDate()` - the day the license stops being valid as `YYYY-MM-DD`; empty for a perpetual license.
   - `DaysLeft()` - days left before the license stops working, the same remaining time the version window shows. `-1` when the license has no time limit, or while the term of an account license has not yet come from the server.
   - `CompanyId()` - id of the company the license is issued to, the same in all its licenses. `0` without a license and when the license does not carry the id: an older license, or one ENCY has fetched again, may not have it.
   - `LicenseNumber()` - number of the license, the License ID of the version window. `0` without a license.
   - `ConnectionType()` - how ENCY gets the license, a value of `TCamApiLicenseConnection`: a hardware key, a network license server, a license file, an account or a free license.
   - `MaintenanceEndDate()` - the last day of the maintenance as `YYYY-MM-DD`; empty without a license and when the license has no maintenance.
   - `HasValidMaintenance()` - the license has a maintenance and today is within its term, the first and the last day included.
3. `UIDialogs.CreateHelper()` gives the dialogs helper; its `MessageBox` shows the card with the **OK** button built by `MessageBoxHelper.BuildButtons`.

Every property reads the current license anew. The values do not tell whether the license still works: when it expires while ENCY runs, they stay, and ENCY lets the user only save the project and close it.

Every wrapper is disposed with `using`. An exception goes to `resultStatus` as `rsError`: an exception must never leave a method that ENCY calls.

The card looks like this:

```
Hello, John Smith!

Edition: 5X
Trial: yes
Expires: 2026-12-25
Days left: 12
Company id: 12345
License number: 67890
Connection: license file
Maintenance ends: 2026-12-25
Maintenance is valid today: yes
```

# How to build

1. Compile this project with **"./commands/build.cmd"** or menu **"Terminal/Run build task"** in VSCode.
2. Install the extension on the CAM start page: open **Extensions**, switch to **Manage** at the top, click **Install from file** on the right and select the file **bin/Debug/ExtensionLicenseInfoNet.settings.json**.
3. Restart ENCY.
4. In the utilities list (the **Utilities** button on the top panel or **Ctrl+Shift+E**), select "**Show the license and the account (C#)**". A message box shows the greeting and the license.
