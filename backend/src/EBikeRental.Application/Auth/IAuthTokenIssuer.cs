using EBikeRental.Domain.Entities;

namespace EBikeRental.Application.Auth;

public interface IAuthTokenIssuer
{
    AuthSession IssueCustomerToken(User user);
    AuthSession IssueAdminToken(AdminAccount admin);
    string IssuePhoneRegistrationToken(string phone, DateTimeOffset now);
    bool TryReadPhoneRegistrationToken(string token, out string phone);
}
