# ⚠️ Exception Handling

## 📌 Overview

The Exception Handling module provides centralized and consistent exception management. All exceptions are converted into HTTP responses with standardized details for the client.

## 🏗️ Architecture

```mermaid
graph TB
    Request["HTTP Request"]
    
    Endpoint["Endpoint"]
    GlobalHandler["GlobalExceptionHandler"]
    
    Validation["ValidationExceptionHandler"]
    Business["BusinessRuleExceptionHandler"]
    External["ExternalServiceExceptionHandler"]
    Generic["GlobalExceptionHandler"]
    
    ProblemDetails["ProblemDetails"]
    Response["HTTP Response"]
    
    Request --> Endpoint
    Endpoint -->|Exception thrown| GlobalHandler
    
    GlobalHandler --> Validation
    GlobalHandler --> Business
    GlobalHandler --> External
    GlobalHandler --> Generic
    
    Validation --> ProblemDetails
    Business --> ProblemDetails
    External --> ProblemDetails
    Generic --> ProblemDetails
    
    ProblemDetails --> Response
    
    style Endpoint fill:#4A90E2
    style GlobalHandler fill:#7ED321
    style ProblemDetails fill:#F5A623
    style Response fill:#50E3C2
```

## 🔑 Key Components

### 1. **GlobalExceptionHandler**
Centralized exception manager.

```csharp
public class GlobalExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken);
}
```

### 2. **ValidationExceptionHandler**
Handles validation exceptions.

```csharp
public class ValidationExceptionHandler : IExceptionHandler
{
    // Handles Fluent Validation errors
}
```

### 3. **ExternalServiceExceptionHandler**
Handles external service errors.

```csharp
public class ExternalServiceExceptionHandler : IExceptionHandler
{
    // Handles timeouts, retries, circuit breakers
}
```

### 4. **ExceptionProblemDetailsWriter**
Formats problem details.

```csharp
public class ExceptionProblemDetailsWriter
{
    public static ValueTask WriteAsync(
        HttpContext context,
        ProblemDetails problemDetails);
}
```

## 🚀 Configuration

### In Program.cs

```csharp
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddExceptionHandler<ValidationExceptionHandler>();
builder.Services.AddExceptionHandler<ExternalServiceExceptionHandler>();
builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseExceptionHandler();

app.Run();
```

## 💡 Usage Examples

### 1. Validation Exceptions

```csharp
public class CreateUserValidator : AbstractValidator<CreateUserDto>
{
    public CreateUserValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required")
            .EmailAddress().WithMessage("Invalid email");
        
        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required")
            .MinimumLength(8).WithMessage("Minimum 8 characters");
    }
}

public class UserController : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> CreateUser(
        [FromBody] CreateUserDto dto,
        CancellationToken ct)
    {
        // Validate and throw exception if invalid
        // GlobalExceptionHandler will catch it
        var validator = new CreateUserValidator();
        var result = await validator.ValidateAsync(dto, ct);
        
        if (!result.IsValid)
            throw new ValidationException(result.Errors);
        
        // Create the user
        return Ok();
    }
}
```

Response:
```json
{
  "type": "https://tools.ietf.org/html/rfc7231#section-6.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "detail": "Validation failed",
  "errors": {
    "Email": ["Email is required", "Invalid email"],
    "Password": ["Minimum 8 characters"]
  },
  "traceId": "0af7651916cd43dd8448eb211c80319c"
}
```

### 2. Business Exceptions

```csharp
public class InsufficientBalanceException : Exception
{
    public InsufficientBalanceException(decimal required, decimal available)
        : base($"Insufficient balance. Required: {required}, Available: {available}")
    {
        Required = required;
        Available = available;
    }
    
    public decimal Required { get; }
    public decimal Available { get; }
}

public class AccountService
{
    public async Task WithdrawAsync(string accountId, decimal amount, CancellationToken ct)
    {
        var account = await _repository.GetAsync(accountId, ct);
        
        if (account.Balance < amount)
        {
            throw new InsufficientBalanceException(amount, account.Balance);
        }
        
        account.Balance -= amount;
        await _repository.UpdateAsync(account, ct);
    }
}

// Handler
public class BusinessRuleExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is InsufficientBalanceException ex)
        {
            var problemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status422UnprocessableEntity,
                Title = "Business Rule Violation",
                Detail = ex.Message,
                Extensions = new Dictionary<string, object?>
                {
                    { "required", ex.Required },
                    { "available", ex.Available }
                }
            };
            
            await ExceptionProblemDetailsWriter.WriteAsync(httpContext, problemDetails);
            return true;
        }
        
        return false;
    }
}
```

Response:
```json
{
  "type": "https://tools.ietf.org/html/rfc7231#section-6.5.4",
  "title": "Business Rule Violation",
  "status": 422,
  "detail": "Insufficient balance. Required: 1000, Available: 500",
  "required": 1000,
  "available": 500,
  "traceId": "0af7651916cd43dd8448eb211c80319c"
}
```

### 3. External Service Exceptions

```csharp
public class ExternalApiException : Exception
{
    public ExternalApiException(string serviceName, int? statusCode, string? message)
        : base($"The service {serviceName} returned {statusCode}: {message}")
    {
        ServiceName = serviceName;
        StatusCode = statusCode;
    }
    
    public string ServiceName { get; }
    public int? StatusCode { get; }
    public string? ErrorCode { get; set; }
}

public class PaymentService
{
    private readonly HttpClient _httpClient;
    
    public async Task<PaymentResult> ProcessPaymentAsync(
        string orderId,
        decimal amount,
        CancellationToken ct)
    {
        try
        {
            var response = await _httpClient.PostAsync(
                "/api/payments",
                new StringContent(JsonConvert.SerializeObject(new { orderId, amount })),
                ct);
            
            if (!response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(ct);
                throw new ExternalApiException("PaymentGateway", (int)response.StatusCode, content);
            }
            
            return await response.Content.ReadAsAsync<PaymentResult>(cancellationToken: ct);
        }
        catch (OperationCanceledException)
        {
            throw new ExternalApiException("PaymentGateway", null, "Timeout");
        }
    }
}

// Handler
public class ExternalServiceExceptionHandler : IExceptionHandler
{
    private readonly ILogger<ExternalServiceExceptionHandler> _logger;
    
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is ExternalApiException ex)
        {
            _logger.LogWarning(
                "External service {ServiceName} failed: {StatusCode} - {Message}",
                ex.ServiceName,
                ex.StatusCode,
                ex.Message);
            
            var problemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status502BadGateway,
                Title = "External Service Error",
                Detail = $"The service {ex.ServiceName} is temporarily unavailable",
                Extensions = new Dictionary<string, object?>
                {
                    { "service", ex.ServiceName },
                    { "statusCode", ex.StatusCode }
                }
            };
            
            await ExceptionProblemDetailsWriter.WriteAsync(httpContext, problemDetails);
            return true;
        }
        
        return false;
    }
}
```

Response:
```json
{
  "type": "https://tools.ietf.org/html/rfc7231#section-6.6.3",
  "title": "External Service Error",
  "status": 502,
  "detail": "The service PaymentGateway is temporarily unavailable",
  "service": "PaymentGateway",
  "statusCode": 503,
  "traceId": "0af7651916cd43dd8448eb211c80319c"
}
```

### 4. Unhandled Global Exception

```csharp
public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;
    
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // Log the full exception
        _logger.LogError(exception, "Unhandled exception");
        
        var problemDetails = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "An unexpected error occurred",
            Detail = "An internal error has occurred. Please try again later.",
            Extensions = new Dictionary<string, object?>
            {
                { "traceId", httpContext.TraceIdentifier }
            }
        };
        
        // In development only, include details
        if (httpContext.RequestServices.GetService<IHostEnvironment>()?.IsDevelopment() ?? false)
        {
            problemDetails.Extensions["exception"] = exception.GetType().Name;
            problemDetails.Extensions["message"] = exception.Message;
            problemDetails.Extensions["stackTrace"] = exception.StackTrace;
        }
        
        await ExceptionProblemDetailsWriter.WriteAsync(httpContext, problemDetails);
        return true;
    }
}
```

## 📊 HTTP Status Codes

| Code | Exception | Usage |
|---|---|---|
| **400** | ValidationException | Invalid data |
| **401** | UnauthorizedException | Authentication required |
| **403** | ForbiddenException | Access denied |
| **404** | NotFoundException | Resource not found |
| **409** | ConflictException | Conflict (e.g., duplicate) |
| **422** | BusinessRuleException | Business rule violation |
| **429** | TooManyRequestsException | Rate limit exceeded |
| **500** | Exception | Unhandled server error |
| **502** | ExternalApiException | External service unavailable |
| **503** | ServiceUnavailableException | Service unavailable |
| **504** | TimeoutException | Timeout |

## 🎯 Management Strategies

### 1. Fail Fast
```csharp
// Validate immediately and throw exception
if (string.IsNullOrEmpty(email))
    throw new ArgumentException("Email is required");
```

### 2. Retry with Backoff
```csharp
var policy = Policy
    .Handle<ExternalApiException>()
    .WaitAndRetryAsync(
        retryCount: 3,
        sleepDurationProvider: attempt =>
            TimeSpan.FromSeconds(Math.Pow(2, attempt)));

await policy.ExecuteAsync(async () => await _paymentService.ProcessAsync(ct));
```

### 3. Circuit Breaker
```csharp
var circuitBreaker = Policy
    .Handle<ExternalApiException>()
    .CircuitBreakerAsync(
        handledEventsAllowedBeforeBreaking: 5,
        durationOfBreak: TimeSpan.FromSeconds(30));
```

## ⚠️ Common Pitfalls

| Pitfall | Solution |
|---|---|
| ❌ Too generic exceptions | ✅ Create specific exceptions |
| ❌ No logging | ✅ Log all exceptions |
| ❌ Exposing details in production | ✅ Hide details, log completely |
| ❌ Silently ignoring exceptions | ✅ At minimum log a warning |

## 🧪 Tests

```csharp
[Fact]
public async Task TryHandleAsync_WithValidationException_Returns400()
{
    // Arrange
    var handler = new ValidationExceptionHandler();
    var httpContext = new DefaultHttpContext();
    var exception = new ValidationException("Invalid email");
    
    // Act
    var handled = await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);
    
    // Assert
    Assert.True(handled);
    Assert.Equal(400, httpContext.Response.StatusCode);
}
```

## 🔗 Associated Resources

- [GlobalExceptionHandler.cs](../Exceptions/GlobalExceptionHandler.cs)
- [ValidationExceptionHandler.cs](../Exceptions/ValidationExceptionHandler.cs)
- [ExternalServiceExceptionHandler.cs](../Exceptions/ExternalServiceExceptionHandler.cs)

## 📚 References

- [Problem Details RFC 7807](https://tools.ietf.org/html/rfc7807)
- [Exception Handling in ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/error-handling)
- [Polly Resilience Library](https://github.com/App-vNext/Polly)

---

**Last Updated**: December 2024  
**Version**: 1.0.0
