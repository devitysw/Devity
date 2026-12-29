namespace Devity.Identity.Pages;

/// <summary>Downloading the data in the account, and deleting it.</summary>
[AccountPage("/Account/Manage/PersonalData")]
public abstract class PersonalDataPage<TUser> : ManagePageBase<TUser>
    where TUser : class
{
    [AccountPart] protected AccountFormInfo DownloadForm { get; } = AccountFormInfo.PostTo("Account/Manage/DownloadPersonalData");
    [AccountPart] protected string DeleteUrl => "Account/Manage/DeletePersonalData";
}
