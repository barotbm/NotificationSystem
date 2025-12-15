namespace NotificationSystem.Shared.Extensions;

/// <summary>
/// Extension methods for retry logic with exponential backoff and jitter.
/// </summary>
public static class RetryExtensions
{
    /// <summary>
    /// Calculates exponential backoff delay with jitter.
    /// Formula: min(max_delay, base * 2^attempt) + random_jitter
    /// </summary>
    public static TimeSpan CalculateExponentialBackoff(
        int attemptNumber,
        TimeSpan baseDelay,
        TimeSpan maxDelay,
        double jitterFactor = 0.25)
    {
        var exponentialDelay = baseDelay.TotalSeconds * Math.Pow(2, attemptNumber);
        var cappedDelay = Math.Min(exponentialDelay, maxDelay.TotalSeconds);
        
        // Add random jitter (0% to jitterFactor% of delay)
        var jitter = Random.Shared.Next(0, (int)(cappedDelay * jitterFactor));
        
        return TimeSpan.FromSeconds(cappedDelay + jitter);
    }
}

/// <summary>
/// Extension methods for string validation.
/// </summary>
public static class StringExtensions
{
    public static bool IsValidEmail(this string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return false;

        try
        {
            var addr = new System.Net.Mail.MailAddress(email);
            return addr.Address == email;
        }
        catch
        {
            return false;
        }
    }

    public static bool IsValidPhoneNumber(this string phoneNumber)
    {
        if (string.IsNullOrWhiteSpace(phoneNumber))
            return false;

        // Basic validation - in production, use libphonenumber-csharp
        var digits = new string(phoneNumber.Where(char.IsDigit).ToArray());
        return digits.Length >= 10 && digits.Length <= 15;
    }
}
