# ⚠️ Exception Handling

## 📌 Vue d'ensemble

Le module Exception Handling fournit une gestion centralisée et cohérente des exceptions. Toutes les exceptions sont converties en réponses HTTP avec des détails standardisés pour le client.

## 🏗️ Architecture

```mermaid
graph TB
    Request["Requête HTTP"]
    
    Endpoint["Endpoint"]
    GlobalHandler["GlobalExceptionHandler"]
    
    Validation["ValidationExceptionHandler"]
    Business["BusinessRuleExceptionHandler"]
    External["ExternalServiceExceptionHandler"]
    Generic["GlobalExceptionHandler"]
    
    ProblemDetails["ProblemDetails"]
    Response["Réponse HTTP"]
    
    Request --> Endpoint
    Endpoint -->|Exception lancée| GlobalHandler
    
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

## 🔑 Composants Clés

### 1. **GlobalExceptionHandler**
Gestionnaire centralisé des exceptions.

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
Gère les exceptions de validation.

```csharp
public class ValidationExceptionHandler : IExceptionHandler
{
    // Gère les erreurs de validation Fluent Validation
}
```

### 3. **ExternalServiceExceptionHandler**
Gère les erreurs des services externes.

```csharp
public class ExternalServiceExceptionHandler : IExceptionHandler
{
    // Gère les timeouts, réessais, circuit breakers
}
```

### 4. **ExceptionProblemDetailsWriter**
Formatte les détails du problème.

```csharp
public class ExceptionProblemDetailsWriter
{
    public static ValueTask WriteAsync(
        HttpContext context,
        ProblemDetails problemDetails);
}
```

## 🚀 Configuration

### Dans Program.cs

```csharp
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddExceptionHandler<ValidationExceptionHandler>();
builder.Services.AddExceptionHandler<ExternalServiceExceptionHandler>();
builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseExceptionHandler();

app.Run();
```

## 💡 Exemples d'Utilisation

### 1. Exceptions de Validation

```csharp
public class CreateUserValidator : AbstractValidator<CreateUserDto>
{
    public CreateUserValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email est requis")
            .EmailAddress().WithMessage("Email invalide");
        
        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Mot de passe requis")
            .MinimumLength(8).WithMessage("Minimum 8 caractères");
    }
}

public class UserController : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> CreateUser(
        [FromBody] CreateUserDto dto,
        CancellationToken ct)
    {
        // Valider et lancer une exception si invalide
        // Le GlobalExceptionHandler la capturera
        var validator = new CreateUserValidator();
        var result = await validator.ValidateAsync(dto, ct);
        
        if (!result.IsValid)
            throw new ValidationException(result.Errors);
        
        // Créer l'utilisateur
        return Ok();
    }
}
```

Réponse:
```json
{
  "type": "https://tools.ietf.org/html/rfc7231#section-6.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "detail": "Validation failed",
  "errors": {
    "Email": ["Email est requis", "Email invalide"],
    "Password": ["Minimum 8 caractères"]
  },
  "traceId": "0af7651916cd43dd8448eb211c80319c"
}
```

### 2. Exceptions Métier

```csharp
public class InsufficientBalanceException : Exception
{
    public InsufficientBalanceException(decimal required, decimal available)
        : base($"Solde insuffisant. Requis: {required}, Disponible: {available}")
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

Réponse:
```json
{
  "type": "https://tools.ietf.org/html/rfc7231#section-6.5.4",
  "title": "Business Rule Violation",
  "status": 422,
  "detail": "Solde insuffisant. Requis: 1000, Disponible: 500",
  "required": 1000,
  "available": 500,
  "traceId": "0af7651916cd43dd8448eb211c80319c"
}
```

### 3. Exceptions de Service Externe

```csharp
public class ExternalApiException : Exception
{
    public ExternalApiException(string serviceName, int? statusCode, string? message)
        : base($"Le service {serviceName} a retourné {statusCode}: {message}")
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
                "Service externe {ServiceName} a échoué: {StatusCode} - {Message}",
                ex.ServiceName,
                ex.StatusCode,
                ex.Message);
            
            var problemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status502BadGateway,
                Title = "External Service Error",
                Detail = $"Le service {ex.ServiceName} est momentanément indisponible",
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

Réponse:
```json
{
  "type": "https://tools.ietf.org/html/rfc7231#section-6.6.3",
  "title": "External Service Error",
  "status": 502,
  "detail": "Le service PaymentGateway est momentanément indisponible",
  "service": "PaymentGateway",
  "statusCode": 503,
  "traceId": "0af7651916cd43dd8448eb211c80319c"
}
```

### 4. Exception Globale Non Gérée

```csharp
public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;
    
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // Log l'exception complète
        _logger.LogError(exception, "Exception non gérée");
        
        var problemDetails = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "An unexpected error occurred",
            Detail = "Une erreur interne s'est produite. Veuillez réessayer plus tard.",
            Extensions = new Dictionary<string, object?>
            {
                { "traceId", httpContext.TraceIdentifier }
            }
        };
        
        // En développement seulement, inclure les détails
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

| Code | Exception | Utilisation |
|---|---|---|
| **400** | ValidationException | Données invalides |
| **401** | UnauthorizedException | Authentification requise |
| **403** | ForbiddenException | Accès refusé |
| **404** | NotFoundException | Ressource non trouvée |
| **409** | ConflictException | Conflit (ex: doublon) |
| **422** | BusinessRuleException | Violation règle métier |
| **429** | TooManyRequestsException | Rate limit exceeded |
| **500** | Exception | Erreur serveur non gérée |
| **502** | ExternalApiException | Service externe indisponible |
| **503** | ServiceUnavailableException | Service indisponible |
| **504** | TimeoutException | Timeout |

## 🎯 Stratégies de Gestion

### 1. Fail Fast
```csharp
// Valider immédiatement et lancer une exception
if (string.IsNullOrEmpty(email))
    throw new ArgumentException("Email requis");
```

### 2. Retry avec Backoff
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

## ⚠️ Pièges Coumons

| Piège | Solution |
|---|---|
| ❌ Exceptions trop génériques | ✅ Créer des exceptions spécifiques |
| ❌ Pas de logging | ✅ Logger toutes les exceptions |
| ❌ Exposer les détails en production | ✅ Masquer les détails, logger complètement |
| ❌ Exceptions ignorées silencieusement | ✅ Au minimum logger un avertissement |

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

## 🔗 Ressources Associées

- [GlobalExceptionHandler.cs](../Exceptions/GlobalExceptionHandler.cs)
- [ValidationExceptionHandler.cs](../Exceptions/ValidationExceptionHandler.cs)
- [ExternalServiceExceptionHandler.cs](../Exceptions/ExternalServiceExceptionHandler.cs)

## 📚 Références

- [Problem Details RFC 7807](https://tools.ietf.org/html/rfc7807)
- [Exception Handling in ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/error-handling)
- [Polly Resilience Library](https://github.com/App-vNext/Polly)

---

**Dernière mise à jour**: Décembre 2024  
**Version**: 1.0.0
