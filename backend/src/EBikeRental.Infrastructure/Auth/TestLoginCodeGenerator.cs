using EBikeRental.Application.Auth;

namespace EBikeRental.Infrastructure.Auth;

/// <summary>
/// Development stand-in for a real SMS provider. Remove this registration when
/// <see cref="ISmsSender"/> is wired to an actual provider.
/// </summary>
public sealed class TestLoginCodeGenerator(PhoneAuthOptions options) : ILoginCodeGenerator
{
    public bool IsTestCode => true;

    public string Generate()
    {
        if (string.IsNullOrWhiteSpace(options.TestCode))
        {
            throw new InvalidOperationException(
                "Auth:Phone:TestCode is not configured. " +
                "The development SMS stub must be replaced with a real provider.");
        }

        return options.TestCode;
    }
}
