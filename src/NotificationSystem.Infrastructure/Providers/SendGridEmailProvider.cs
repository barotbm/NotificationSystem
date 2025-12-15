using NotificationSystem.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace NotificationSystem.Infrastructure.Providers;

/// <summary>
/// Mock/pseudo implementation of email provider (SendGrid, AWS SES, etc.)
/// In production, this would make actual HTTP calls to provider APIs.
/// 
/// Reliability patterns:
/// - Retry on transient errors (429, 5xx)
/// - Map provider errors to domain errors
/// - Structured logging for debugging
/// </summary>
public class SendGridEmailProvider : IEmailProvider
{
    private readonly ILogger<SendGridEmailProvider> _logger;
    private readonly HttpClient _httpClient;

    public string ProviderId => "SendGrid";

    public SendGridEmailProvider(
        IHttpClientFactory httpClientFactory,
        ILogger<SendGridEmailProvider> logger)
    {
        _httpClient = httpClientFactory.CreateClient("SendGrid");
        _logger = logger;
    }

    public async Task<ProviderResult> SendEmailAsync(
        string recipient,
        string subject,
        string body,
        string correlationId,
        CancellationToken cancellationToken = default)
    {
        var startTime = DateTime.UtcNow;

        try
        {
            _logger.LogInformation(
                "Sending email via SendGrid. Recipient: {Recipient}, Subject: {Subject}, CorrelationId: {CorrelationId}",
                recipient, subject, correlationId);

            // TODO: In production, make actual API call to SendGrid
            // var request = new SendGridMessage
            // {
            //     To = recipient,
            //     Subject = subject,
            //     HtmlContent = body
            // };
            // var response = await _httpClient.PostAsJsonAsync("/v3/mail/send", request, cancellationToken);

            // Simulate network call
            await Task.Delay(Random.Shared.Next(50, 200), cancellationToken);

            // Simulate 95% success rate
            var isSuccess = Random.Shared.Next(100) < 95;

            var responseTime = (int)(DateTime.UtcNow - startTime).TotalMilliseconds;

            if (isSuccess)
            {
                return new ProviderResult(
                    IsSuccess: true,
                    ProviderId: ProviderId,
                    ResponseTimeMs: responseTime);
            }
            else
            {
                // Simulate transient error (429 Too Many Requests)
                var isTransient = Random.Shared.Next(100) < 80; // 80% of failures are transient

                return new ProviderResult(
                    IsSuccess: false,
                    ErrorMessage: isTransient ? "Rate limit exceeded" : "Invalid recipient",
                    IsTransientError: isTransient,
                    ProviderId: ProviderId,
                    ResponseTimeMs: responseTime);
            }
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex,
                "HTTP error sending email via SendGrid. CorrelationId: {CorrelationId}",
                correlationId);

            return new ProviderResult(
                IsSuccess: false,
                ErrorMessage: ex.Message,
                IsTransientError: true, // Network errors are typically transient
                ProviderId: ProviderId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Unexpected error sending email via SendGrid. CorrelationId: {CorrelationId}",
                correlationId);

            return new ProviderResult(
                IsSuccess: false,
                ErrorMessage: ex.Message,
                IsTransientError: false,
                ProviderId: ProviderId);
        }
    }
}
