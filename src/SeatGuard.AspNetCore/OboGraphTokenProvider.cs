using Microsoft.Identity.Client;
using Microsoft.Identity.Web;
using SeatGuard.Graph;

namespace SeatGuard.AspNetCore;

/// <summary>
/// Gets a Graph token for the signed-in user with the on-behalf-of (OBO) flow, scope <c>User.Read</c>.
/// Requires <c>EnableTokenAcquisitionToCallDownstreamApi()</c> in the host app and a client credential
/// (certificate or Key Vault–stored secret) on the app registration.
/// </summary>
public sealed class OboGraphTokenProvider : IGraphAccessTokenProvider
{
    private static readonly string[] Scopes = ["https://graph.microsoft.com/User.Read"];

    private readonly ITokenAcquisition _tokenAcquisition;

    public OboGraphTokenProvider(ITokenAcquisition tokenAcquisition)
    {
        _tokenAcquisition = tokenAcquisition ?? throw new ArgumentNullException(nameof(tokenAcquisition));
    }

    public async ValueTask<string> GetAccessTokenAsync(LicenseCheckRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        try
        {
            return await _tokenAcquisition
                .GetAccessTokenForUserAsync(Scopes, tenantId: request.TenantId)
                .ConfigureAwait(false);
        }
        catch (MsalServiceException ex) when (ex.StatusCode == 429 || ex.StatusCode >= 500)
        {
            throw new LicenseSourceUnavailableException("Microsoft Entra ID is temporarily unavailable.", ex);
        }
        catch (MicrosoftIdentityWebChallengeUserException ex)
        {
            throw new LicenseSourceConfigurationException(
                "Could not get a Graph token on behalf of the user. Check that the customer tenant has consented to User.Read for this app.",
                ex);
        }
    }
}
