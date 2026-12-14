namespace EBikeRental.Domain.Enums;

/// <summary>
/// Admin tier stored in <c>admin_accounts.role</c>.
/// <see cref="Admin"/> is the main administrator (full access and admin management);
/// <see cref="Manager"/> can only use document signing.
/// </summary>
public enum AdminRole
{
    Admin,
    Manager
}
