namespace EBikeRental.Application.Auth;

/// <summary>
/// Boundary for the external SMS provider. The current implementation is a
/// development stub; the plain code is never persisted or logged.
/// </summary>
public interface ISmsSender
{
    Task SendLoginCodeAsync(
        string phone,
        string code,
        CancellationToken cancellationToken = default);
}
