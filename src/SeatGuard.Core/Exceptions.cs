namespace SeatGuard;

/// <summary>The licence source is temporarily unreachable (throttled, 5xx, timeout, network). Safe to retry.</summary>
public sealed class LicenseSourceUnavailableException : Exception
{
    public LicenseSourceUnavailableException(string message, Exception? innerException = null, TimeSpan? retryAfter = null)
        : base(message, innerException)
    {
        RetryAfter = retryAfter;
    }

    /// <summary>Retry-After hint from the source, when it sent one.</summary>
    public TimeSpan? RetryAfter { get; }
}

/// <summary>The licence source rejected the call because of a setup problem (permissions, consent, bad request). Not retryable.</summary>
public sealed class LicenseSourceConfigurationException : Exception
{
    public LicenseSourceConfigurationException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}

/// <summary>Thrown by <see cref="LicenseGuardExtensions.EnsureLicensedAsync"/> when a user is not licensed.</summary>
public sealed class LicenseRequiredException : Exception
{
    public LicenseRequiredException(LicenseDecision decision)
        : base(LicenseMessages.ForUser(decision))
    {
        Decision = decision;
    }

    public LicenseDecision Decision { get; }
}
