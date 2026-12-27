using System.Threading.Channels;
using Microsoft.Extensions.Options;

/// <summary>
/// Tells the operator about automatically hidden reports by posting to a webhook (spec 0016).
/// Messages are queued, so the person flagging never waits for the webhook or sees it fail.
/// </summary>
public class ModerationAlerts(
    IHttpClientFactory clients, IOptions<ModerationOptions> options, ILogger<ModerationAlerts> logger) : BackgroundService
{
    public const string HttpClientName = "moderation-alerts";
    private const int Attempts = 3;

    private readonly Channel<int> _reports = Channel.CreateBounded<int>(
        new BoundedChannelOptions(100) { FullMode = BoundedChannelFullMode.DropWrite });

    public void ReportHidden(int reportId)
    {
        if (!string.IsNullOrEmpty(options.Value.AlertWebhookUrl)) _reports.Writer.TryWrite(reportId);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var reportId in _reports.Reader.ReadAllAsync(stoppingToken))
        {
            await SendAsync(reportId, stoppingToken);
        }
    }

    private async Task SendAsync(int reportId, CancellationToken stoppingToken)
    {
        var message = $"PawMap report {reportId} was hidden after several people flagged it. Please review it.";
        for (var attempt = 1; attempt <= Attempts; attempt++)
        {
            try
            {
                // Slack reads "text" and Discord reads "content".
                using var response = await clients.CreateClient(HttpClientName).PostAsJsonAsync(
                    options.Value.AlertWebhookUrl, new { text = message, content = message }, stoppingToken);
                if (response.IsSuccessStatusCode) return;
                // The webhook address is a secret, so it and the exception text stay out of the log.
                logger.LogWarning("Alert for report {ReportId} got status {Status} (attempt {Attempt})",
                    reportId, (int)response.StatusCode, attempt);
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("Alert for report {ReportId} failed with {Error} (attempt {Attempt})",
                    reportId, error.GetType().Name, attempt);
            }
            if (attempt < Attempts) await Task.Delay(options.Value.AlertRetryDelay * attempt, stoppingToken);
        }
        logger.LogError("Could not send the alert for hidden report {ReportId}", reportId);
    }
}
