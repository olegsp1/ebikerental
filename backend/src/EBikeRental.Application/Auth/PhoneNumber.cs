namespace EBikeRental.Application.Auth;

public static class PhoneNumber
{
    public static string Normalize(string? rawPhone)
    {
        if (string.IsNullOrWhiteSpace(rawPhone))
        {
            throw new AuthException("invalid_phone", "Укажите номер телефона.");
        }

        var digits = new string(rawPhone.Where(char.IsDigit).ToArray());

        if (digits.Length == 11 && digits[0] == '8')
        {
            digits = "7" + digits[1..];
        }
        else if (digits.Length == 10)
        {
            digits = "7" + digits;
        }

        if (digits.Length != 11 || digits[0] != '7')
        {
            throw new AuthException(
                "invalid_phone",
                "Телефон должен быть в формате +7XXXXXXXXXX или 8XXXXXXXXXX.");
        }

        return "+" + digits;
    }
}
