using System.Globalization;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.Features;

namespace Garage_spare_parts.Data;

// Branch is session-scoped, and changing it invalidates previously rendered Admin transaction forms.
// The normal ASP.NET authentication and antiforgery checks remain enabled.
public static class BranchContext
{
    public const int AllBranches=0;
    public static bool IsAll(ISession session)=>session.GetInt32("BranchId")==AllBranches;
    // Organization-wide controllers; existing authorization still applies.
    // No transaction or branch-specific settings route is allowed here.
    public static bool CanOpenInAll(string controller,string action)=>controller switch
    {
        "Home" or "Masters" or "Audit" => action=="Index",
        "Account" => action is "SwitchBranch" or "ChangePassword" or "LoginHistory",
        "Users" or "Roles" or "Branches" => action is "Index" or "Edit",
        "Company" => action=="Edit",
        "Settings" => action=="Modules",
        "AdminDelete" => action is "Confirm" or "Delete",
        _=>false
    };
    public const string NonceKey="BranchContextNonce";
    public static void Set(ISession session,int userId,int branchId)
    {
        if(userId<=0 || branchId<0)throw new ArgumentOutOfRangeException();
        session.SetInt32("BranchId",branchId);
        session.SetInt32("BranchUser",userId);
        session.Remove("PosTerminalId");
        session.SetString(NonceKey,Guid.NewGuid().ToString("N"));
    }
}

public sealed class BranchAntiforgeryData : IAntiforgeryAdditionalDataProvider
{
    public string GetAdditionalData(HttpContext context)
    {
        // Non-admin users cannot switch branches; their existing form/token flow stays unchanged.
        if(context.User.Identity?.IsAuthenticated!=true || !context.User.IsInRole("Admin"))return "";
        var session=context.Features.Get<ISessionFeature>()?.Session;
        if(session?.GetInt32("BranchId") is not int branchId || session.GetInt32("BranchUser") is not int userId)
            return "admin:no-branch";
        return "admin:"+userId.ToString(CultureInfo.InvariantCulture)+":"+branchId.ToString(CultureInfo.InvariantCulture)+":"+(session.GetString(BranchContext.NonceKey)??"legacy");
    }

    public bool ValidateAdditionalData(HttpContext context,string additionalData) =>
        string.Equals(GetAdditionalData(context),additionalData,StringComparison.Ordinal);
}
