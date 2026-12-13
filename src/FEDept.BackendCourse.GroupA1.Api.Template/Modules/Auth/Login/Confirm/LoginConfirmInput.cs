using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login.Confirm;

/// <summary>Validated, parsed confirm request. Handler never sees raw strings.</summary>
public abstract record LoginConfirmInput
{
    private LoginConfirmInput() { }

    public abstract Guid AttemptId { get; }

    public abstract ChallengeMethod Method { get; }

    /// <summary>Hash to compare with the stored one, built the same way the challenge was created.</summary>
    public abstract byte[] Protect(byte[] key);

    public sealed record Otp(Guid AttemptId, string Code) : LoginConfirmInput
    {
        public override Guid AttemptId { get; } = AttemptId;

        public override ChallengeMethod Method => ChallengeMethod.Otp;

        public override byte[] Protect(byte[] key) => CodeProtector.Protect(Code, key);
    }

    public sealed record MagicLink(Guid AttemptId, byte[] Secret) : LoginConfirmInput
    {
        public override Guid AttemptId { get; } = AttemptId;

        public override ChallengeMethod Method => ChallengeMethod.MagicLink;

        public override byte[] Protect(byte[] key) => CodeProtector.ProtectBytes(Secret, key);
    }
}
