using Microsoft.Extensions.Options;
using N8nLlmMvcIntegration.Models;
using N8N.Task;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace N8N.Task
{
    /// <summary>
    /// Production-ready service for communicating with n8n workflow webhooks.
    /// Implements the IWorkflowService interface with robust error handling,
    /// retry logic, logging, and proper HttpClient lifecycle management.
    /// </summary>
    public class WorkflowService : IWorkflowService
    {
        private readonly HttpClient _httpClient;
        private readonly N8nWorkflowSettings _settings;
        private readonly ILogger<WorkflowService> _logger;
        private readonly JsonSerializerOptions _jsonOptions;

        /// <summary>
        /// Initializes a new instance of the WorkflowService.
        /// HttpClient is injected via IHttpClientFactory for proper connection pooling.
        /// </summary>
        /// <param name="httpClient">Configured HttpClient instance from factory</param>
        /// <param name="settings">n8n workflow configuration settings</param>
        /// <param name="logger">Logger for structured logging</param>
        public WorkflowService(
            HttpClient httpClient,
            IOptions<N8nWorkflowSettings> settings,
            ILogger<WorkflowService> logger)
        {
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            _settings = settings?.Value ?? throw new ArgumentNullException(nameof(settings));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));

            // Validate settings on initialization
            if (!_settings.IsValid())
            {
                var errorMessage = "Invalid n8n workflow settings. Please check appsettings.json configuration.";
                _logger.LogCritical(errorMessage);
                throw new InvalidOperationException(errorMessage);
            }

            // Configure JSON serialization options for consistency
            _jsonOptions = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                WriteIndented = false,
                DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
            };

            _logger.LogInformation(
                "WorkflowService initialized with webhook URL: {WebhookUrl}, Timeout: {Timeout}ms",
                MaskUrl(_settings.WebhookUrl),
                _settings.TimeoutMs);
        }

        /// <summary>
        /// Sends a query request to the n8n workflow webhook with retry logic and comprehensive error handling.
        /// </summary>
        public async Task<WorkflowResponse?> SendQueryAsync(
            WorkflowRequest request,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            // Sanitize input to prevent injection and ensure data integrity
            var sanitizedRequest = request.Sanitize();

            var requestId = Guid.NewGuid().ToString("N")[..8];
            _logger.LogInformation(
                "[{RequestId}] Sending query to n8n workflow. Query length: {QueryLength} chars",
                requestId,
                sanitizedRequest.Query.Length);

            if (_settings.EnableDetailedLogging)
            {
                _logger.LogDebug(
                    "[{RequestId}] Request details - Context: {Context}, MaxTokens: {MaxTokens}, Temperature: {Temperature}",
                    requestId,
                    sanitizedRequest.Context,
                    sanitizedRequest.MaxTokens,
                    sanitizedRequest.Temperature);
            }

            // Attempt request with retry logic for transient failures
            for (int attempt = 0; attempt <= _settings.MaxRetries; attempt++)
            {
                try
                {
                    var response = await SendRequestAsync(sanitizedRequest, requestId, cancellationToken);

                    if (response != null)
                    {
                        _logger.LogInformation(
                            "[{RequestId}] Successfully received response. Success: {Success}",
                            requestId,
                            response.Success);
                        return response;
                    }
                }
                catch (HttpRequestException ex) when (attempt < _settings.MaxRetries && IsTransientError(ex))
                {
                    var delay = TimeSpan.FromSeconds(Math.Pow(2, attempt)); // Exponential backoff
                    _logger.LogWarning(
                        ex,
                        "[{RequestId}] Transient error on attempt {Attempt}/{MaxAttempts}. Retrying after {Delay}s",
                        requestId,
                        attempt + 1,
                        _settings.MaxRetries + 1,
                        delay.TotalSeconds);

                    await Task.Delay(delay, cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "[{RequestId}] Error sending request to n8n workflow on attempt {Attempt}",
                        requestId,
                        attempt + 1);

                    // Don't retry on non-transient errors
                    if (!IsTransientError(ex))
                    {
                        return CreateErrorResponse(ex, requestId);
                    }
                }
            }

            // All retry attempts exhausted
            _logger.LogError(
                "[{RequestId}] All {MaxRetries} retry attempts exhausted",
                requestId,
                _settings.MaxRetries);

            return CreateErrorResponse(
                new Exception($"Failed after {_settings.MaxRetries + 1} attempts"),
                requestId);
        }

        /// <summary>
        /// Performs the actual HTTP POST request to the n8n webhook.
        /// </summary>
        private async Task<WorkflowResponse?> SendRequestAsync(
            WorkflowRequest request,
            string requestId,
            CancellationToken cancellationToken)
        {
            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, _settings.WebhookUrl);

            // Set headers
            httpRequest.Headers.Add("User-Agent", "N8nLlmMvcIntegration/1.0");
            httpRequest.Headers.Add("X-Request-ID", requestId);

            // Add API key authentication if configured
            if (!string.IsNullOrWhiteSpace(_settings.ApiKey))
            {
                httpRequest.Headers.Add("Authorization", $"Bearer {_settings.ApiKey}");
            }

            // Serialize request body
            var jsonContent = JsonSerializer.Serialize(new
            {
                query = request.Query,
                context = request.Context,
                maxTokens = request.MaxTokens,
                temperature = request.Temperature
            }, _jsonOptions);

            httpRequest.Content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

            if (_settings.EnableDetailedLogging)
            {
                _logger.LogDebug(
                    "[{RequestId}] Request payload: {Payload}",
                    requestId,
                    jsonContent);
            }

            // Send request with configured timeout
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(_settings.Timeout);

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var httpResponse = await _httpClient.SendAsync(httpRequest, cts.Token);
            stopwatch.Stop();

            _logger.LogInformation(
                "[{RequestId}] Received HTTP {StatusCode} in {ElapsedMs}ms",
                requestId,
                (int)httpResponse.StatusCode,
                stopwatch.ElapsedMilliseconds);

            // Read response content
            var responseContent = await httpResponse.Content.ReadAsStringAsync(cancellationToken);

            if (_settings.EnableDetailedLogging)
            {
                _logger.LogDebug(
                    "[{RequestId}] Response content: {Content}",
                    requestId,
                    responseContent);
            }

            // Handle non-success HTTP status codes
            if (!httpResponse.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "[{RequestId}] Non-success status code: {StatusCode}. Response: {Response}",
                    requestId,
                    (int)httpResponse.StatusCode,
                    responseContent);

                return new WorkflowResponse
                {
                    Success = false,
                    RequestId = requestId,
                    Error = new ErrorDetails
                    {
                        Message = $"HTTP {(int)httpResponse.StatusCode}: {httpResponse.ReasonPhrase}",
                        Code = "HTTP_ERROR",
                        Timestamp = DateTime.UtcNow.ToString("O")
                    }
                };
            }

            // Deserialize successful response
            try
            {
                var workflowResponse = JsonSerializer.Deserialize<WorkflowResponse>(
                    responseContent,
                    _jsonOptions);

                return workflowResponse;
            }
            catch (JsonException ex)
            {
                _logger.LogError(
                    ex,
                    "[{RequestId}] Failed to deserialize response. Content: {Content}",
                    requestId,
                    responseContent);

                return new WorkflowResponse
                {
                    Success = false,
                    RequestId = requestId,
                    Error = new ErrorDetails
                    {
                        Message = "Failed to parse workflow response",
                        Code = "DESERIALIZATION_ERROR",
                        Timestamp = DateTime.UtcNow.ToString("O")
                    }
                };
            }
        }

        /// <summary>
        /// Performs a health check on the n8n workflow endpoint.
        /// Note: This sends a minimal valid request to check endpoint availability.
        /// </summary>
        public async Task<bool> HealthCheckAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                _logger.LogInformation("Performing health check on n8n workflow endpoint");

                // Send a minimal test request
                var testRequest = new WorkflowRequest
                {
                    Query = "health check",
                    MaxTokens = 50,
                    Temperature = 0.0
                };

                var response = await SendQueryAsync(testRequest, cancellationToken);

                var isHealthy = response != null;
                _logger.LogInformation(
                    "Health check completed. Endpoint is {Status}",
                    isHealthy ? "healthy" : "unhealthy");

                return isHealthy;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Health check failed");
                return false;
            }
        }

        /// <summary>
        /// Determines if an exception represents a transient error that should be retried.
        /// </summary>
        private static bool IsTransientError(Exception ex)
        {
            if (ex is HttpRequestException httpEx)
            {
                // Network errors, timeouts, connection failures
                return httpEx.StatusCode == HttpStatusCode.RequestTimeout ||
                       httpEx.StatusCode == HttpStatusCode.ServiceUnavailable ||
                       httpEx.StatusCode == HttpStatusCode.GatewayTimeout ||
                       httpEx.StatusCode == null; // Network-level failures
            }

            if (ex is TaskCanceledException)
            {
                return true; // Timeout
            }

            return false;
        }

        /// <summary>
        /// Creates a standardized error response for exceptions.
        /// </summary>
        private static WorkflowResponse CreateErrorResponse(Exception ex, string requestId)
        {
            return new WorkflowResponse
            {
                Success = false,
                RequestId = requestId,
                Error = new ErrorDetails
                {
                    Message = ex.Message,
                    Code = ex.GetType().Name.Replace("Exception", "").ToUpperInvariant(),
                    Timestamp = DateTime.UtcNow.ToString("O")
                }
            };
        }

        /// <summary>
        /// Masks sensitive parts of URLs for logging (keeps only protocol and host).
        /// </summary>
        private static string MaskUrl(string url)
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                return $"{uri.Scheme}://{uri.Host}/***";
            }
            return "***";
        }
    }
}
