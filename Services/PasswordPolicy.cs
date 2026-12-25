namespace HMS.Services;

/// <summary>
/// Central password rules so user creation, password reset and the
/// forced first-login change all behave the same way.
/// </summary>
public static class PasswordPolicy
{
    public const int MinimumLength = 8;

    public const string Requirements =
        "Use at least 8 characters with an uppercase letter, a lowercase " +
        "letter, a number and a symbol, without leading or trailing spaces.";

    public static void EnsureValid(string password)
    {
        if (string.IsNullOrWhiteSpace(password) ||
            password.Length < MinimumLength)
        {
            throw new InvalidOperationException(
                $"A password must contain at least {MinimumLength} characters. " +
                Requirements
            );
        }

        if (password != password.Trim())
        {
            throw new InvalidOperationException(
                "The password cannot start or end with spaces. " +
                Requirements
            );
        }

        if (!password.Any(char.IsUpper))
        {
            throw new InvalidOperationException(
                "The password must contain at least one uppercase letter. " +
                Requirements
            );
        }

        if (!password.Any(char.IsLower))
        {
            throw new InvalidOperationException(
                "The password must contain at least one lowercase letter. " +
                Requirements
            );
        }

        if (!password.Any(char.IsDigit))
        {
            throw new InvalidOperationException(
                "The password must contain at least one number. " +
                Requirements
            );
        }

        if (!password.Any(character => !char.IsLetterOrDigit(character)))
        {
            throw new InvalidOperationException(
                "The password must contain at least one symbol. " +
                Requirements
            );
        }
    }

    public static bool IsValid(string password)
    {
        try
        {
            EnsureValid(password);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
