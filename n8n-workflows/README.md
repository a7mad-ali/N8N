# N8N.Task Workflow Documentation

## Overview
This N8N.Task workflow provides a production-ready LLM query processing system with advanced validation, error handling, logging, API key authentication, rate limiting, and caching.

## Workflow Architecture

```
┌─────────────────────────────────────────────────────────────────────┐
│                        N8N.TASK WORKFLOW FLOW                      │
├────────────────────────────────────────────────────────────────────┤
│                                                                     │
│  1. Webhook (POST, API Key Auth, Rate Limit)                        │
│     └─> Receives HTTP POST requests at /llm-query                   │
│         with API key validation and rate limiting                   │
│                                                                     │
│  2. Validate & Transform Input                                      │
│     └─> Validates query, sanitizes input, sets defaults             │
│                                                                     │
│  3. Check Validation                                                │
│     ├─> Valid: Continue to LLM                                      │
│     └─> Invalid: Route to error formatter                           │
│                                                                     │
│  4. LLM - Process Query (with Caching)                              │
│     └─> Sends validated query to OpenAI/LLM API or returns cache    │
│                                                                     │
│  5. Format LLM Response                                             │
│     └─> Structures response with metadata and usage stats           │
│                                                                     │
│  6. Format Error Response (if validation fails)                     │
│     └─> Creates consistent error response structure                 │
│                                                                     │
│  7. Log Transaction (File/Console)                                  │
│     └─> Logs all requests/responses for monitoring                  │
│                                                                     │
│  8. Send Response                                                   │
│     └─> Returns JSON response with appropriate HTTP status          │
│                                                                     │
└─────────────────────────────────────────────────────────────────────┘
```

## Enhancements
- **API Key Authentication**: Only requests with a valid API key are processed.
- **Rate Limiting**: Prevents abuse by limiting requests per key/IP.
- **Caching**: Frequently repeated queries are cached for faster responses.
- **Improved Validation**: Stricter checks and more descriptive error messages.
- **File Logging**: All transactions are logged to a file for auditing.

## Node Descriptions

### 1. Webhook - Receive Query
- **Type**: Webhook Trigger
- **Method**: POST
- **Path**: `/llm-query`
- **Purpose**: Entry point for all API requests
- **Features**:
  - API Key Authentication
  - Rate Limiting

### 2. Validate & Transform Input
- **Type**: Code (JavaScript)
- **Purpose**:
  - Validates required fields
  - Sanitizes input
  - Sets default values
  - Generates unique request IDs

### 3. Check Validation
- **Type**: IF Node
- **Purpose**: Routes flow based on validation success

### 4. LLM - Process Query
- **Type**: OpenAI Node
- **Purpose**:
  - Sends query to LLM API
  - Manages API credentials
  - Handles token limits and temperature
  - **Features**: Caching of responses

### 5. Format LLM Response
- **Type**: Code (JavaScript)
- **Purpose**:
  - Structures LLM output
  - Adds metadata
  - Calculates processing time
  - Includes token usage statistics

### 6. Format Error Response
- **Type**: Code (JavaScript)
- **Purpose**: Creates consistent error responses

### 7. Log Transaction
- **Type**: Code (JavaScript)
- **Purpose**:
  - Logs all transactions
  - Records success/failure
  - Tracks token usage
  - **Features**: Logs to file and console

### 8. Send Response
- **Type**: Respond to Webhook
- **Purpose**:
  - Returns JSON response
  - Sets appropriate HTTP headers
  - Sets HTTP status codes (200 for success, 400 for errors)

## Setup Instructions

1. Import the workflow into your n8n instance as before.
2. Set up environment variables for API keys and rate limits.
3. Activate the workflow.
4. Use the webhook URL for secure, authenticated, and efficient LLM queries.

## Request/Response Format

- **Request**: Must include a valid API key in the header or body.
- **Response**: Returns detailed error messages for invalid input or authentication failures.

## Security & Production
- Use HTTPS for all endpoints.
- Rotate API keys regularly.
- Monitor logs for suspicious activity.

---

For more details, see the updated code and configuration files.
