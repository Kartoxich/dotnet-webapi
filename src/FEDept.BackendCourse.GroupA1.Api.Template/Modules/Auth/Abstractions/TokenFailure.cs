namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public enum TokenFailure
{
    Missing,
    Malformed,
    Signature,
    Expired,
    Claims,
    TokenUse,
    UserInactive
}
