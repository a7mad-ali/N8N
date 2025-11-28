using Microsoft.AspNetCore.HttpOverrides;
using N8N.Task;
using Serilog;
using System.Net;

namespace N8N.Task
{
    /// <summary>
    /// Main entry point for the n8n LLM Integration MVC application.
    /// Configures dependency injection, middleware pipeline, logging, and HTTP client factory.
    /// </summary>
    public class Program
    {
        public static void Main(string[] args)
        {
            // Configure Serilog early to capture startup errors
            Log.Logger = new LoggerConfiguration()
                .WriteTo.Console()
                .CreateBootstrapLogger();

            Log.Information("Starting n8n LLM Integration application...");

            try
            {
                var builder = WebApplication.CreateBuilder(args);

                // Configure Serilog from appsettings.json
                builder.Host.UseSerilog((context, services, configuration) => configuration
                    .ReadFrom.Configuration(context.Configuration)
                    .ReadFrom.Services(services)
                    .Enrich.FromLogContext()
                    .Enrich.WithProperty("Application", "N8nLlmMvcIntegration")
                    .Enrich.WithProperty("Environment", context.HostingEnvironment.EnvironmentName));

                // Add services to the container
                ConfigureServices(builder.Services, builder.Configuration, builder.Environment);

                var app = builder.Build();

                // Configure the HTTP request pipeline
                ConfigureMiddleware(app);

                // Log startup completion
                Log.Information(
                    "Application started successfully. Environment: {Environment}",
                    app.Environment.EnvironmentName);

                // Perform startup health check
                PerformStartupHealthCheck(app);

                app.Run();
            }
            catch (Exception ex)
            {
                Log.Fatal(ex, "Application terminated unexpectedly");
                throw;
            }
            finally
            {
                Log.CloseAndFlush();
            }
        }

        /// <summary>
        /// Configures all application services and dependency injection.
        /// </summary>
        private static void ConfigureServices(IServiceCollection services, IConfiguration configuration, IWebHostEnvironment environment)
        {
            // Add MVC services with view compilation
            services.AddControllersWithViews()
                .AddRazorRuntimeCompilation(); // Enable hot reload in development

            // Configure strongly-typed settings with validation
            services.AddOptions<N8nWorkflowSettings>()
                .Bind(configuration.GetSection(N8nWorkflowSettings.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart(); // Fail fast if configuration is invalid

            services.AddOptions<ApplicationSettings>()
                .Bind(configuration.GetSection(ApplicationSettings.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();

            // Configure HttpClient factory for WorkflowService
            // This provides optimal connection pooling and lifecycle management
            services.AddHttpClient<IWorkflowService, WorkflowService>((serviceProvider, client) =>
            {
                var settings = serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<N8nWorkflowSettings>>().Value;

                // Configure HttpClient defaults
                client.Timeout = settings.Timeout;
                client.DefaultRequestHeaders.Add("User-Agent", "N8nLlmMvcIntegration/1.0");
                client.DefaultRequestHeaders.Add("Accept", "application/json");

                // Set base address if needed
                if (!string.IsNullOrWhiteSpace(settings.WebhookUrl))
                {
                    var uri = new Uri(settings.WebhookUrl);
                    client.BaseAddress = new Uri($"{uri.Scheme}://{uri.Host}");
                }
            })
            .ConfigurePrimaryHttpMessageHandler(() =>
            {
                // Configure HttpClientHandler for production scenarios
                return new HttpClientHandler
                {
                    // Enable automatic decompression
                    AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,

                    // Connection settings
                    MaxConnectionsPerServer = 10,
                    UseProxy = true,
                    UseCookies = false, // Stateless API calls

                    // SSL/TLS settings - adjust for production
                    ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator // ONLY for development
                };
            })
            .SetHandlerLifetime(TimeSpan.FromMinutes(5)); // Rotate handler every 5 minutes

            // Register WorkflowService as scoped (one per request)
            services.AddScoped<IWorkflowService, WorkflowService>();

            // Add session support for tracking user interactions
            services.AddDistributedMemoryCache();
            services.AddSession(options =>
            {
                options.IdleTimeout = TimeSpan.FromMinutes(30);
                options.Cookie.HttpOnly = true;
                options.Cookie.IsEssential = true;
                // Require HTTPS in production, allow HTTP in development
                options.Cookie.SecurePolicy = environment.IsDevelopment()
                    ? CookieSecurePolicy.SameAsRequest
                    : CookieSecurePolicy.Always;
            });

            // Add memory cache for response caching
            services.AddMemoryCache();

            // Add response compression for better performance
            services.AddResponseCompression(options =>
            {
                options.EnableForHttps = true;
            });

            // Configure forwarded headers for reverse proxy scenarios
            services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                options.KnownNetworks.Clear();
                options.KnownProxies.Clear();
            });

            // Add health checks
            services.AddHealthChecks()
                .AddCheck<WorkflowHealthCheck>("n8n_workflow");

            // Add anti-forgery token configuration
            services.AddAntiforgery(options =>
            {
                // Require HTTPS in production, allow HTTP in development
                options.Cookie.SecurePolicy = environment.IsDevelopment()
                    ? CookieSecurePolicy.SameAsRequest
                    : CookieSecurePolicy.Always;
                options.Cookie.HttpOnly = true;
            });
        }

        /// <summary>
        /// Configures the middleware pipeline.
        /// </summary>
        private static void ConfigureMiddleware(WebApplication app)
        {
            // Use forwarded headers (important for reverse proxy scenarios)
            app.UseForwardedHeaders();

            // Enable Serilog request logging
            app.UseSerilogRequestLogging(options =>
            {
                options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";
                options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
                {
                    diagnosticContext.Set("RequestHost", httpContext.Request.Host.Value);
                    diagnosticContext.Set("UserAgent", httpContext.Request.Headers["User-Agent"].ToString());
                };
            });

            // Configure error handling based on environment
            if (app.Environment.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
                Log.Information("Running in Development mode with detailed error pages");
            }
            else
            {
                app.UseExceptionHandler("/Workflow/Error");
                app.UseHsts(); // Enable HTTP Strict Transport Security
                Log.Information("Running in Production mode with secure settings");
            }

            // Redirect HTTP to HTTPS
            app.UseHttpsRedirection();

            // Enable static files (CSS, JS, images)
            app.UseStaticFiles();

            // Enable routing
            app.UseRouting();

            // Enable session
            app.UseSession();

            // Enable authorization (if needed in future)
            app.UseAuthorization();

            // Enable response compression
            app.UseResponseCompression();

            // Map controller routes
            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Workflow}/{action=Index}/{id?}");

            // Map health check endpoint
            app.MapHealthChecks("/health");

            // Add a simple root endpoint redirect
            app.MapGet("/", context =>
            {
                context.Response.Redirect("/Workflow");
                return Task.CompletedTask;
            });
        }


        /// <summary>
        /// Performs a health check on startup to verify n8n workflow connectivity.
        /// Logs warning if unreachable but doesn't prevent startup.
        /// </summary>
        private static void PerformStartupHealthCheck(WebApplication app)
        {
            Task.Run(async () =>
            {
                try
                {
                    using var scope = app.Services.CreateScope();
                    var workflowService = scope.ServiceProvider.GetRequiredService<IWorkflowService>();

                    Log.Information("Performing startup health check on n8n workflow...");
                    var isHealthy = await workflowService.HealthCheckAsync();

                    if (isHealthy)
                    {
                        Log.Information("n8n workflow endpoint is healthy and responding");
                    }
                    else
                    {
                        Log.Warning("n8n workflow endpoint is not responding. Check configuration.");
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Startup health check failed. Application will continue but n8n integration may not work.");
                }
            });
        }
    }

    /// <summary>
    /// Custom health check for n8n workflow endpoint.
    /// </summary>
    public class WorkflowHealthCheck : Microsoft.Extensions.Diagnostics.HealthChecks.IHealthCheck
    {
        private readonly IWorkflowService _workflowService;
        private readonly ILogger<WorkflowHealthCheck> _logger;

        public WorkflowHealthCheck(IWorkflowService workflowService, ILogger<WorkflowHealthCheck> logger)
        {
            _workflowService = workflowService;
            _logger = logger;
        }

        public async Task<Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult> CheckHealthAsync(
            Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckContext context,
            CancellationToken cancellationToken = default)
        {
            try
            {
                var isHealthy = await _workflowService.HealthCheckAsync(cancellationToken);

                if (isHealthy)
                {
                    return Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Healthy("n8n workflow is responding");
                }

                return Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Unhealthy("n8n workflow is not responding");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Health check failed");
                return Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Unhealthy("Health check failed", ex);
            }
        }
    }
}
