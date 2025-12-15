using Microsoft.AspNetCore.Mvc;
using NotificationSystem.Application.DTOs;
using NotificationSystem.Application.UseCases;
using System.Diagnostics;

namespace NotificationSystem.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class NotificationsController : ControllerBase
{
    private readonly CreateNotificationUseCase _createNotificationUseCase;
    private readonly ILogger<NotificationsController> _logger;

    public NotificationsController(
        CreateNotificationUseCase createNotificationUseCase,
        ILogger<NotificationsController> logger)
    {
        _createNotificationUseCase = createNotificationUseCase;
        _logger = logger;
    }

    /// <summary>
    /// Creates a new notification for delivery.
    /// Idempotent via IdempotencyKey header.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(NotificationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<NotificationResponse>> CreateNotification(
        [FromBody] CreateNotificationRequest request,
        [FromHeader(Name = "X-Idempotency-Key")] string? idempotencyKeyHeader,
        CancellationToken cancellationToken)
    {
        // Generate correlation ID for distributed tracing
        var correlationId = Activity.Current?.Id ?? Guid.NewGuid().ToString();

        // Use idempotency key from header or request body
        var idempotencyKey = idempotencyKeyHeader ?? request.IdempotencyKey;
        
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return BadRequest(new { error = "IdempotencyKey is required (header or body)" });
        }

        request.IdempotencyKey = idempotencyKey;

        try
        {
            _logger.LogInformation(
                "Received notification request. Channel: {Channel}, CorrelationId: {CorrelationId}",
                request.Channel, correlationId);

            var response = await _createNotificationUseCase.ExecuteAsync(
                request,
                correlationId,
                cancellationToken);

            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Error creating notification. CorrelationId: {CorrelationId}",
                correlationId);

            return StatusCode(500, new { error = "Internal server error", correlationId });
        }
    }

    /// <summary>
    /// Health check endpoint
    /// </summary>
    [HttpGet("health")]
    public IActionResult Health()
    {
        return Ok(new { status = "healthy", timestamp = DateTime.UtcNow });
    }
}
