namespace EBikeRental.Application.Passports;

public interface IPassportDataProtector
{
    byte[] Protect(Guid userId, PassportData data);

    PassportData Unprotect(Guid userId, byte[] protectedData);
}
