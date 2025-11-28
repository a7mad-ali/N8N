using System.Text.Json.Serialization;
using N8N.Task;

namespace N8N.Task
{
    /// <summary>
    /// Represents the complete response received from the n8n workflow.
    /// This model matches the JSON structure returned by the workflow's response node.
    /// </summary>
    public class WorkflowResponse
    {
        /// <summary>
        /// Indicates whether the workflow execution was successful.
        /// True for successful LLM responses, false for validation or processing errors.
        /// </summary>
        [JsonPropertyName("success")]
        public bool Success { get; set; }

        /// <summary>
        /// Unique identifier for tracking this specific request/response pair.
        /// Format: "req_[timestamp]_[random]" for success, "err_[timestamp]" for errors.
        /// </summary>
        [JsonPropertyName("requestId")]
        public string RequestId { get; set; } = string.Empty;

        /// <summary>
        /// The original query that was processed.
        /// </summary>
        [JsonPropertyName("query")]
        public string? Query { get; set; }

        /// <summary>
        /// The LLM's response to the query.
        /// Null if an error occurred before reaching the LLM.
        /// </summary>
        [JsonPropertyName("response")]
        public string? Response { get; set; }

        /// <summary>
        /// Metadata about the LLM processing (model used, tokens, timing).
        /// Only present on successful responses.
        /// </summary>
        [JsonPropertyName("metadata")]
        public ResponseMetadata? Metadata { get; set; }

        /// <summary>
        /// Error information if the request failed.
        /// Only present when Success is false.
        /// </summary>
        [JsonPropertyName("error")]
        public ErrorDetails? Error { get; set; }

        /// <summary>
        /// Indicates if this response contains an error.
        /// Convenience property for view logic.
        /// </summary>
        [JsonIgnore]
        public bool HasError => !Success || Error != null;

        /// <summary>
        /// Gets a user-friendly error message.
        /// </summary>
        [JsonIgnore]
        public string ErrorMessage => Error?.Message ?? "An unknown error occurred";
    }

    /// <summary>
    /// Metadata about the LLM processing and response generation.
    /// </summary>
    public class ResponseMetadata
    {
        /// <summary>
        /// The LLM model used for processing (e.g., "gpt-4", "gpt-3.5-turbo").
        /// </summary>
        [JsonPropertyName("model")]
        public string Model { get; set; } = string.Empty;

        /// <summary>
        /// Token usage statistics for this request.
        /// </summary>
        [JsonPropertyName("tokensUsed")]
        public TokenUsage TokensUsed { get; set; } = new();

        /// <summary>
        /// Processing time in milliseconds from request receipt to response generation.
        /// </summary>
        [JsonPropertyName("processingTime")]
        public int ProcessingTime { get; set; }

        /// <summary>
        /// ISO 8601 timestamp when the response was generated.
        /// </summary>
        [JsonPropertyName("timestamp")]
        public string Timestamp { get; set; } = string.Empty;

        /// <summary>
        /// The context category provided in the request.
        /// </summary>
        [JsonPropertyName("context")]
        public string Context { get; set; } = string.Empty;

        /// <summary>
        /// Gets processing time in seconds with 2 decimal precision.
        /// </summary>
        [JsonIgnore]
        public string ProcessingTimeFormatted => $"{ProcessingTime / 1000.0:F2}s";
    }

    /// <summary>
    /// Token usage statistics from the LLM API.
    /// </summary>
    public class TokenUsage
    {
        /// <summary>
        /// Number of tokens in the prompt/input.
        /// </summary>
        [JsonPropertyName("prompt")]
        public int Prompt { get; set; }

        /// <summary>
        /// Number of tokens in the completion/output.
        /// </summary>
        [JsonPropertyName("completion")]
        public int Completion { get; set; }

        /// <summary>
        /// Total tokens used (prompt + completion).
        /// </summary>
        [JsonPropertyName("total")]
        public int Total { get; set; }
    }

    /// <summary>
    /// Error details when a workflow request fails.
    /// </summary>
    public class ErrorDetails
    {
        /// <summary>
        /// Human-readable error message describing what went wrong.
        /// </summary>
        [JsonPropertyName("message")]
        public string Message { get; set; } = string.Empty;

        /// <summary>
        /// Error code for programmatic error handling (e.g., "VALIDATION_ERROR").
        /// </summary>
        [JsonPropertyName("code")]
        public string Code { get; set; } = string.Empty;

        /// <summary>
        /// ISO 8601 timestamp when the error occurred.
        /// </summary>
        [JsonPropertyName("timestamp")]
        public string Timestamp { get; set; } = string.Empty;
    }
}
