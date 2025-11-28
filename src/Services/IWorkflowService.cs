using N8N.Task;

namespace N8N.Task
{
    /// <summary>
    /// Interface for n8n workflow communication service.
    /// Defines the contract for sending requests to the n8n webhook and receiving responses.
    /// This abstraction enables dependency injection, testability, and separation of concerns.
    /// </summary>
    public interface IWorkflowService
    {
        /// <summary>
        /// Sends a query request to the n8n workflow webhook asynchronously.
        /// Handles HTTP communication, error handling, and response deserialization.
        /// </summary>
        /// <param name="request">The workflow request containing the query and parameters</param>
        /// <param name="cancellationToken">Cancellation token for request cancellation</param>
        /// <returns>
        /// A task representing the asynchronous operation, containing the workflow response
        /// or null if a critical error occurred
        /// </returns>
        /// <exception cref="ArgumentNullException">Thrown when request is null</exception>
        /// <exception cref="HttpRequestException">Thrown when HTTP communication fails</exception>
        Task<WorkflowResponse?> SendQueryAsync(
            WorkflowRequest request,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Performs a health check on the n8n workflow endpoint.
        /// Useful for startup validation and monitoring.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token for request cancellation</param>
        /// <returns>True if the endpoint is reachable and responding, false otherwise</returns>
        Task<bool> HealthCheckAsync(CancellationToken cancellationToken = default);
    }
}
