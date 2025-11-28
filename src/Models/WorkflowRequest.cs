using System.ComponentModel.DataAnnotations;
using N8N.Task;

namespace N8N.Task
{
    /// <summary>
    /// Represents the request payload sent to the n8n workflow webhook.
    /// This model includes validation attributes to ensure data integrity before transmission.
    /// </summary>
    public class WorkflowRequest
    {
        /// <summary>
        /// The user's query or prompt to be processed by the LLM.
        /// Required field with length constraints.
        /// </summary>
        [Required(ErrorMessage = "Query is required")]
        [StringLength(4000, MinimumLength = 1, ErrorMessage = "Query must be between 1 and 4000 characters")]
        [Display(Name = "Your Query")]
        public string Query { get; set; } = string.Empty;

        /// <summary>
        /// Optional context category for the query (e.g., "educational", "technical", "creative").
        /// Defaults to "general" if not provided.
        /// </summary>
        [StringLength(100, ErrorMessage = "Context cannot exceed 100 characters")]
        [Display(Name = "Context (Optional)")]
        public string? Context { get; set; }

        /// <summary>
        /// Maximum number of tokens for the LLM response.
        /// Valid range: 50-2000 tokens. Defaults to 500.
        /// </summary>
        [Range(50, 2000, ErrorMessage = "Max tokens must be between 50 and 2000")]
        [Display(Name = "Max Tokens")]
        public int MaxTokens { get; set; } = 500;

        /// <summary>
        /// Temperature controls response creativity/randomness.
        /// Valid range: 0.0 (deterministic) to 1.0 (creative). Defaults to 0.7.
        /// </summary>
        [Range(0.0, 1.0, ErrorMessage = "Temperature must be between 0.0 and 1.0")]
        [Display(Name = "Temperature")]
        public double Temperature { get; set; } = 0.7;

        /// <summary>
        /// Validates the model and returns a sanitized copy with trimmed strings.
        /// </summary>
        /// <returns>A sanitized WorkflowRequest instance</returns>
        public WorkflowRequest Sanitize()
        {
            return new WorkflowRequest
            {
                Query = Query?.Trim() ?? string.Empty,
                Context = string.IsNullOrWhiteSpace(Context) ? "general" : Context.Trim(),
                MaxTokens = Math.Clamp(MaxTokens, 50, 2000),
                Temperature = Math.Clamp(Temperature, 0.0, 1.0)
            };
        }
    }
}
