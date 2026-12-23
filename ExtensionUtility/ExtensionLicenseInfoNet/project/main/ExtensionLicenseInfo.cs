using System.Text;
using CAMAPI.Application;
using CAMAPI.Extensions;
using CAMAPI.ResultStatus;
using CAMAPI.DotnetHelper;
using CAMAPI.UIDialogs;
using CAMAPI.UIDialogs.DotnetHelper;

namespace ExtensionLicenseInfoNet;

/// <summary>
/// Utility that greets the user by the name of the ENCY account and shows the license ENCY runs under
/// </summary>
public class ExtensionLicenseInfo : IExtension, IExtensionUtility
{
    /// <inheritdoc />
    public IExtensionInfo? Info { get; set; }

    /// <summary>
    /// Reads the account and the license and shows them in a message box. Errors return in resultStatus, an
    /// exception never leaves the method
    /// </summary>
    /// <param name="context">Information about current running instance</param>
    /// <param name="resultStatus">Structure to return error</param>
    public void Run(IExtensionUtilityContext context, out TResultStatus resultStatus)
    {
        resultStatus = default;
        try
        {
            string card;
            using (var applicationCom = ComWrapper.Create(context.CamApplication))
                card = Greeting(applicationCom) + Environment.NewLine + Environment.NewLine + License(applicationCom);
            ShowCard(card);
        }
        catch (Exception e)
        {
            resultStatus.Code = TResultStatusCode.rsError;
            resultStatus.Description = e.Message;
        }
    }

    /// <summary>
    /// Greeting by the name of the account ENCY is signed in with
    /// </summary>
    private static string Greeting(ComWrapper<ICamApiApplication> applicationCom)
    {
        using var accountCom = applicationCom.UserAccount();

        // Blocks for up to 15 seconds while the access token comes from the server
        var displayName = accountCom.DisplayName();
        return string.IsNullOrEmpty(displayName)
            ? "Hello! You are not signed in to an ENCY account."
            : $"Hello, {displayName}!";
    }

    /// <summary>
    /// Edition and term of the license ENCY runs under, whose license it is, how ENCY gets it and its maintenance
    /// </summary>
    private static string License(ComWrapper<ICamApiApplication> applicationCom)
    {
        using var licenseCom = applicationCom.LicenseInfo();

        var edition = licenseCom.Edition();
        var isTrial = licenseCom.IsTrial();
        var expirationDate = licenseCom.ExpirationDate();
        var daysLeft = licenseCom.DaysLeft();
        var companyId = licenseCom.CompanyId();
        var licenseNumber = licenseCom.LicenseNumber();
        var connectionType = licenseCom.ConnectionType();
        var maintenanceEndDate = licenseCom.MaintenanceEndDate();
        var hasValidMaintenance = licenseCom.HasValidMaintenance();

        var text = new StringBuilder();
        text.AppendLine($"Edition: {(string.IsNullOrEmpty(edition) ? "no license" : edition)}");
        text.AppendLine($"Trial: {(isTrial ? "yes" : "no")}");
        text.AppendLine($"Expires: {(string.IsNullOrEmpty(expirationDate) ? "never, perpetual license" : expirationDate)}");
        text.AppendLine(daysLeft < 0
            ? "Days left: no time limit, or the server has not answered yet"
            : $"Days left: {daysLeft}");
        text.AppendLine($"Company id: {(companyId == 0 ? "no license, or it does not carry the id" : companyId)}");
        text.AppendLine($"License number: {(licenseNumber == 0 ? "no license" : licenseNumber)}");
        text.AppendLine($"Connection: {ConnectionName(connectionType)}");
        text.AppendLine($"Maintenance ends: {(string.IsNullOrEmpty(maintenanceEndDate) ? "no maintenance" : maintenanceEndDate)}");
        text.Append($"Maintenance is valid today: {(hasValidMaintenance ? "yes" : "no")}");
        return text.ToString();
    }

    /// <summary>
    /// How ENCY gets the license, in words
    /// </summary>
    private static string ConnectionName(TCamApiLicenseConnection connectionType)
    {
        return connectionType switch
        {
            TCamApiLicenseConnection.lcnHardwareKey => "hardware key",
            TCamApiLicenseConnection.lcnNetwork => "network license server",
            TCamApiLicenseConnection.lcnLicenseFile => "license file",
            TCamApiLicenseConnection.lcnAccount => "account",
            TCamApiLicenseConnection.lcnFree => "free license",
            _ => "no license, or a way this example does not know"
        };
    }

    /// <summary>
    /// Shows the card in an ENCY message box
    /// </summary>
    private static void ShowCard(string card)
    {
        using var helperCom = UIDialogs.CreateHelper();
        var buttons = MessageBoxHelper.BuildButtons(TUIButtonType.btOk);
        helperCom.Invoke(helper =>
        {
            helper.MessageBox(card, TMessageDialogType.mdtInformation, buttons, TUIButtonType.btOk, "License and account");
        });
    }
}
