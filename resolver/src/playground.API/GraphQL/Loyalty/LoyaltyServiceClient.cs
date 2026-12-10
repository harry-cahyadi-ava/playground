using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace playground.API.GraphQL.Loyalty;

/// <summary>
/// <see cref="ILoyaltyValidator"/> that calls the loyalty service REST API:
/// <c>POST {BaseUrl}/{ValidationUrlPath}</c> with <c>{ "ccpId": ..., "loyaltyAssociationCode": ... }</c>, answered with
/// <c>{ "valid": true|false }</c>. Any failure is treated as not valid, so a receipt query still succeeds without the
/// number when the loyalty service is unavailable.
/// </summary>
/// <param name="httpClient">Configured with <see cref="LoyaltyOptions"/>: the service base URL as base address and the timeout.</param>
/// <param name="options">Supplies the validation path, resolved against the base address.</param>
/// <param name="logger">Records numbers that are not confirmed, without the number itself.</param>
internal sealed partial class LoyaltyServiceClient(HttpClient httpClient, IOptions<LoyaltyOptions> options, ILogger<LoyaltyServiceClient> logger) : ILoyaltyValidator
{
    // A leading slash would replace the base address's path instead of appending to it.
    private readonly string _validationPath = options.Value.ValidationUrlPath.TrimStart('/');

    public async Task<bool> IsValidAsync(string ccpId, string loyaltyAssociationCode, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                _validationPath,
                new ValidationRequest(ccpId, loyaltyAssociationCode),
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                Log.UnexpectedStatus(logger, (int)response.StatusCode, ccpId);
                return false;
            }

            var result = await response.Content.ReadFromJsonAsync<ValidationResponse>(cancellationToken);
            if (result?.Valid != true)
            {
                Log.NotValid(logger, ccpId);
                return false;
            }

            return true;
        }
        // An OperationCanceledException without a cancelled token is the HttpClient timeout.
        catch (Exception exception) when (exception is HttpRequestException or JsonException or NotSupportedException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            Log.ValidationFailed(logger, exception, ccpId);
            return false;
        }
    }

    private sealed record ValidationRequest(string CcpId, string LoyaltyAssociationCode);

    private sealed record ValidationResponse(bool Valid);

    // The loyalty number itself is never logged.
    private static partial class Log
    {
        [LoggerMessage(Level = LogLevel.Information, Message = "The loyalty association number supplied for CCP id {CcpId} does not belong to the customer; it is ignored.")]
        public static partial void NotValid(ILogger logger, string ccpId);

        [LoggerMessage(Level = LogLevel.Warning, Message = "The loyalty service answered {StatusCode} when validating the loyalty association number for CCP id {CcpId}; it is ignored.")]
        public static partial void UnexpectedStatus(ILogger logger, int statusCode, string ccpId);

        [LoggerMessage(Level = LogLevel.Warning, Message = "The loyalty association number for CCP id {CcpId} could not be validated; it is ignored.")]
        public static partial void ValidationFailed(ILogger logger, Exception exception, string ccpId);
    }
}
