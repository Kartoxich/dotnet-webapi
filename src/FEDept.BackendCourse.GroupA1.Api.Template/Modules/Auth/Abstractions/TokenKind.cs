namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public enum TokenKind
{
    Access,
    Refresh
}

public static class TokenKindExtensions
{
    public static string ToClaimValue(this TokenKind kind) => kind switch
    {
        TokenKind.Access => "access",
        TokenKind.Refresh => "refresh",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
    };
}
