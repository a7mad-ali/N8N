using Microsoft.AspNetCore.Mvc;
using N8N.Task;
using System.Diagnostics;
using Microsoft.Extensions.Options;
using System.Collections.Generic;

namespace N8N.Task
{
    /// <summary>
    /// Controller responsible for handling user interactions with the n8n workflow.
    /// Implements proper async/await patterns, comprehensive error handling,
    /// and user-friendly responses.
    /// </summary>
    public class WorkflowController : Controller
    {
        private readonly IWorkflowService _workflowService;
        private readonly ILogger<WorkflowController> _logger;
        private readonly ApplicationSettings _appSettings;

        /// <summary>
        /// Initializes a new instance of the WorkflowController.
        /// Dependencies are injected via ASP.NET Core's DI container.
        /// </summary>
        /// <param name="workflowService">Service for n8n workflow communication</param>
        /// <param name="logger">Logger for structured logging</param>
        /// <param name="appSettings">Application-wide settings</param>
        public WorkflowController(
            IWorkflowService workflowService,
            ILogger<WorkflowController> logger,
            IOptions<ApplicationSettings> appSettings)
        {
            _workflowService = workflowService ?? throw new ArgumentNullException(nameof(workflowService));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _appSettings = appSettings?.Value ?? new ApplicationSettings();
        }

        /// <summary>
        /// GET: /Workflow
        /// Displays the main query input form.
        /// </summary>
        /// <returns>View with empty WorkflowRequest model</returns>
        [HttpGet]
        public IActionResult Index()
        {
            _logger.LogInformation("Workflow index page requested");

            // Initialize with default values
            var model = new WorkflowRequest
            {
                Query = string.Empty,
                Context = "general",
                MaxTokens = 500,
                Temperature = 0.7
            };

            return View(model);
        }

        /// <summary>
        /// POST: /Workflow/Query
        /// Processes the user's query by sending it to the n8n workflow.
        /// Implements comprehensive validation, error handling, and logging.
        /// </summary>
        /// <param name="request">The user's query request with parameters</param>
        /// <param name="cancellationToken">Cancellation token for request cancellation</param>
        /// <returns>View with WorkflowResponse or error information</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Query(
            [Bind("Query,Context,MaxTokens,Temperature")] WorkflowRequest request,
            CancellationToken cancellationToken)
        {
            var sessionId = HttpContext.Session.Id[..8];
            _logger.LogInformation(
                "[Session: {SessionId}] Query submission received. Query length: {Length}",
                sessionId,
                request?.Query?.Length ?? 0);

            if (!ModelState.IsValid)
            {
                return HandleError("Please correct the validation errors and try again.", request);
            }

            try
            {
                var stopwatch = Stopwatch.StartNew();
                _logger.LogInformation("[Session: {SessionId}] Sending query to workflow service", sessionId);
                var response = await _workflowService.SendQueryAsync(request, cancellationToken);
                stopwatch.Stop();

                if (response == null)
                {
                    return HandleError("Failed to communicate with the n8n workflow. Please try again later.", request);
                }

                if (response.HasError)
                {
                    return HandleError(response.ErrorMessage, request);
                }

                // Store response in session for redirect
                HttpContext.Session.SetString("LastWorkflowResponse", System.Text.Json.JsonSerializer.Serialize(response));
                // Store in history if enabled
                if (_appSettings.EnableHistory)
                {
                    var history = GetHistory();
                    history.Insert(0, response); // newest first
                    if (history.Count > _appSettings.MaxHistoryItems)
                        history.RemoveAt(history.Count - 1);
                    HttpContext.Session.SetString("WorkflowHistory", System.Text.Json.JsonSerializer.Serialize(history));
                }
                return RedirectToAction("Result");
            }
            catch (OperationCanceledException)
            {
                return HandleError("The request was cancelled. Please try again.", request);
            }
            catch (HttpRequestException)
            {
                return HandleError("Failed to connect to the n8n workflow. Please check your network connection and try again.", request);
            }
            catch (Exception)
            {
                return HandleError("An unexpected error occurred. Please try again later.", request);
            }
        }

        [HttpGet]
        public IActionResult Result()
        {
            var responseJson = HttpContext.Session.GetString("LastWorkflowResponse");
            if (string.IsNullOrEmpty(responseJson))
            {
                ViewBag.ShowError = true;
                ViewBag.ErrorMessage = "No result available. Please submit a query first.";
                return View("Index", new WorkflowRequest());
            }
            var response = System.Text.Json.JsonSerializer.Deserialize<N8N.Tasks.WorkflowResponse>(responseJson);
            return View(response);
        }

        [HttpGet]
        public IActionResult History()
        {
            if (!_appSettings.EnableHistory)
            {
                ViewBag.ShowError = true;
                ViewBag.ErrorMessage = "Request history is disabled.";
                return View("Index", new WorkflowRequest());
            }
            var history = GetHistory();
            return View(history);
        }

        private List<WorkflowResponse> GetHistory()
        {
            var historyJson = HttpContext.Session.GetString("WorkflowHistory");
            if (string.IsNullOrEmpty(historyJson))
                return new List<WorkflowResponse>();
            try
            {
                return System.Text.Json.JsonSerializer.Deserialize<List<WorkflowResponse>>(historyJson) ?? new List<WorkflowResponse>();
            }
            catch
            {
                return new List<WorkflowResponse>();
            }
        }

        private IActionResult HandleError(string errorMessage, WorkflowRequest request)
        {
            ViewBag.ShowError = true;
            ViewBag.ErrorMessage = errorMessage;
            return View("Index", request);
        }

        /// <summary>
        /// GET: /Workflow/HealthCheck
        /// Performs a health check on the n8n workflow endpoint.
        /// Useful for monitoring and troubleshooting.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>JSON result with health status</returns>
        [HttpGet]
        public async Task<IActionResult> HealthCheck(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Health check endpoint called");

            try
            {
                var isHealthy = await _workflowService.HealthCheckAsync(cancellationToken);

                var result = new
                {
                    Status = isHealthy ? "Healthy" : "Unhealthy",
                    Timestamp = DateTime.UtcNow.ToString("O"),
                    Service = "n8n Workflow Integration"
                };

                _logger.LogInformation(
                    "Health check completed. Status: {Status}",
                    result.Status);

                return Json(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Health check failed with exception");

                return Json(new
                {
                    Status = "Error",
                    Message = ex.Message,
                    Timestamp = DateTime.UtcNow.ToString("O"),
                    Service = "n8n Workflow Integration"
                });
            }
        }

        /// <summary>
        /// GET: /Workflow/About
        /// Displays information about the application and integration.
        /// </summary>
        /// <returns>About view</returns>
        [HttpGet]
        public IActionResult About()
        {
            _logger.LogInformation("About page requested");
            return View();
        }

        /// <summary>
        /// Handles errors and displays a user-friendly error page.
        /// </summary>
        /// <returns>Error view</returns>
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            _logger.LogError(
                "Error page displayed. Request ID: {RequestId}",
                Activity.Current?.Id ?? HttpContext.TraceIdentifier);

            return View("Error");
        }
    }
}
