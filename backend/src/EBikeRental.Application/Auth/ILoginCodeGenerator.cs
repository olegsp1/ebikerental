namespace EBikeRental.Application.Auth;

public interface ILoginCodeGenerator
{
    bool IsTestCode { get; }
    string Generate();
}
