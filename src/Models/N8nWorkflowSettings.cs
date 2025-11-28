using System.ComponentModel.DataAnnotations;
using N8N.Task;

namespace N8N.Task
{
    /// <summary>
    /// Configuration settings for n8n workflow integration.
    /// These settings are populated from appsettings.json via the Options pattern.
    /// </summary>
    public class N8nWorkflowSettings
    {
        /// <summary>
        /// Configuration section name in appsettings.json.
        /// </summary>
        public const string SectionName = "N8nWorkflow";

        /// <summary>
        /// The full webhook URL for the n8n workflow.
        /// Example: "https://your-n8n-instance.com/webhook/llm-query"
        /// </summary>
        [Required(ErrorMessage = "Webhook URL is required")]
        [Url(ErrorMessage = "Webhook URL must be a valid URL")]
        public string WebhookUrl { get; set; } = string.Empty;

        /// <summary>
        /// Request timeout in milliseconds.
        /// Default: 30000ms (30 seconds).
        /// Recommended range: 10000-60000ms.
        /// </summary>
        [Range(5000, 120000, ErrorMessage = "Timeout must be between 5000 and 120000 milliseconds")]
        public int TimeoutMs { get; set; } = 30000;

        /// <summary>
        /// Maximum number of retry attempts for transient failures.
        /// Default: 2 retries.
        /// </summary>
        [Range(0, 5, ErrorMessage = "Retry count must be between 0 and 5")]
        public int MaxRetries { get; set; } = 2;

        /// <summary>
        /// Enable detailed request/response logging.
        /// Useful for debugging but may log sensitive data.
        /// Default: false in production.
        /// </summary>
        public bool EnableDetailedLogging { get; set; } = false;

        /// <summary>
        /// Optional API key for authenticating with the n8n webhook.
        /// Leave empty if webhook doesn't require authentication.
        /// </summary>
        public string? ApiKey { get; set; }

        /// <summary>
        /// Validates that all required settings are configured properly.
        /// </summary>
        /// <returns>True if settings are valid, false otherwise</returns>
        public bool IsValid()
        {
            if (string.IsNullOrWhiteSpace(WebhookUrl))
                return false;

            if (!Uri.TryCreate(WebhookUrl, UriKind.Absolute, out var uri))
                return false;

            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                return false;

            if (TimeoutMs < 5000 || TimeoutMs > 120000)
                return false;

            return true;
        }

        /// <summary>
        /// Gets timeout as TimeSpan for HttpClient configuration.
        /// </summary>
        public TimeSpan Timeout => TimeSpan.FromMilliseconds(TimeoutMs);
    }

    /// <summary>
    /// Application-level settings for the MVC application.
    /// </summary>
    public class ApplicationSettings
    {
        /// <summary>
        /// Configuration section name in appsettings.json.
        /// </summary>
        public const string SectionName = "Application";

        /// <summary>
        /// Application name displayed in the UI.
        /// </summary>
        public string Name { get; set; } = "n8n LLM Integration";

        /// <summary>
        /// Application version.
        /// </summary>
        public string Version { get; set; } = "1.0.0";

        /// <summary>
        /// Enable request history tracking (stores in memory).
        /// </summary>
        public bool EnableHistory { get; set; } = true;

        /// <summary>
        /// Maximum number of history items to keep in memory.
        /// </summary>
        [Range(0, 1000)]
        public int MaxHistoryItems { get; set; } = 50;
    }
}
