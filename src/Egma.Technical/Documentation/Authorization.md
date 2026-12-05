# 🔐 Authorization & Authentication

## 📌 Vue d'ensemble

Le module d'autorisation fournit une implémentation complète de l'authentification OAuth2/OIDC et de l'autorisation basée sur les rôles et permissions. Il intègre la traçabilité avec OpenTelemetry.

## 🏗️ Architecture

```mermaid
graph LR
    Request["Requête HTTP"]
    Auth["Authentication Middleware"]
    AuthPolicy["Authorization Policy"]
    Tracing["Authorization Tracing"]
    Handler["Authorization Handler"]
    Endpoint["Endpoint"]
    
    Request --> Auth
    Auth --> AuthPolicy
    AuthPolicy --> Tracing
    Tracing --> Handler
    Handler --> Endpoint
    
    style Auth fill:#4A90E2
    style AuthPolicy fill:#7ED321
    style Tracing fill:#F5A623
    style Handler fill:#50E3C2
```

## 🔑 Composants Clés

### 1. **Authorization**
Classe principale qui gère la logique d'autorisation avec traçabilité.

**Fichier**: `Authorizations/Authorization.cs`

```csharp
public class Authorization
{
    // Vérifier si un utilisateur a une permission
    public Task<bool> HasPermissionAsync(string permission, CancellationToken ct);
    
    // Vérifier si un utilisateur a un rôle
    public Task<bool> HasRoleAsync(string role, CancellationToken ct);
    
    // Vérifier si un utilisateur a une ressource
    public Task<bool> HasResourceAsync(string resource, CancellationToken ct);
}
```

### 2. **AuthorizationPolicies**
Définition des politiques d'autorisation.

```csharp
public class AuthorizationPolicies
{
    public const string AdminOnly = "AdminOnly";
    public const string UserManagement = "UserManagement";
    public const string ReportAccess = "ReportAccess";
}
```

### 3. **TracingAuthorizationService**
Service avec traçabilité OpenTelemetry intégrée.

```csharp
public class TracingAuthorizationService
{
    // Chaque appel est tracé avec OpenTelemetry
    public Task<AuthorizationResult> CheckAsync(AuthorizationContext context);
}
```

### 4. **Identity Provider Integration**
Support des fournisseurs d'identité externes (OAuth2, OIDC, SAML).

## 🚀 Configuration

### Dans Program.cs

```csharp
builder.Services.AddAuthorization(options =>
{
    // Politique d'administrateur
    options.AddPolicy(AuthorizationPolicies.AdminOnly, policy =>
        policy.RequireRole("Admin"));
    
    // Politique de gestion utilisateurs
    options.AddPolicy(AuthorizationPolicies.UserManagement, policy =>
        policy.RequireClaim("permission", "user.manage"));
});

// Configuration de l'authentification
builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = "jwt";
    options.DefaultChallengeScheme = "jwt";
})
.AddJwtBearer("jwt", options =>
{
    options.Authority = configuration["Auth:Authority"];
    options.Audience = configuration["Auth:Audience"];
    options.RequireHttpsMetadata = false;
});
```

### appsettings.json

```json
{
  "Auth": {
    "Enabled": true,
    "Authority": "https://auth.example.com",
    "Audience": "api",
    "Issuer": "https://auth.example.com",
    "RequireHttpsMetadata": false
  }
}
```

## 💡 Exemples d'Utilisation

### 1. Protéger une Endpoint

```csharp
[ApiController]
[Route("api/[controller]")]
public class AdminController : ControllerBase
{
    [HttpGet("dashboard")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    public IActionResult GetDashboard()
    {
        return Ok(new { message = "Admin Dashboard" });
    }
}
```

### 2. Vérifier les Permissions Dynamiquement

```csharp
public class ReportService
{
    private readonly Authorization _authorization;
    
    public async Task<Report> GetReportAsync(string reportId, CancellationToken ct)
    {
        // Vérifier la permission
        if (!await _authorization.HasPermissionAsync("report.read", ct))
            throw new UnauthorizedAccessException("Cannot read reports");
            
        return await _dbContext.Reports.FindAsync(reportId);
    }
}
```

### 3. Utiliser l'Authorization dans MediatR

```csharp
public class GetUserQuery : IRequest<UserDto>
{
    public string UserId { get; set; }
}

public class GetUserQueryHandler : IRequestHandler<GetUserQuery, UserDto>
{
    private readonly Authorization _authorization;
    private readonly IUserRepository _userRepository;
    
    public async Task<UserDto> Handle(GetUserQuery request, CancellationToken ct)
    {
        // Vérifier l'accès aux ressources utilisateur
        if (!await _authorization.HasResourceAsync($"user:{request.UserId}", ct))
            throw new UnauthorizedAccessException();
            
        return await _userRepository.GetUserDtoAsync(request.UserId, ct);
    }
}
```

### 4. Policy Handler Personnalisé

```csharp
public class AgeRequirementHandler : AuthorizationHandler<AgeRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        AgeRequirement requirement)
    {
        var ageClaim = context.User.FindFirst("age");
        if (ageClaim != null && int.TryParse(ageClaim.Value, out int age))
        {
            if (age >= requirement.MinimumAge)
                context.Succeed(requirement);
        }
        
        return Task.CompletedTask;
    }
}

public class AgeRequirement : IAuthorizationRequirement
{
    public int MinimumAge { get; set; }
}
```

## 🎯 Cas d'Usage Courants

### Admin Uniquement
```csharp
[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
public IActionResult AdminAction() { }
```

### Rôle Spécifique
```csharp
[Authorize(Roles = "Manager,Admin")]
public IActionResult ManagerAction() { }
```

### Permission Spécifique
```csharp
[Authorize(Policy = AuthorizationPolicies.UserManagement)]
public IActionResult ManageUsers() { }
```

### Combinaison de Politiques
```csharp
options.AddPolicy("ManagerOrAdmin", policy =>
    policy.RequireAssertion(context =>
        context.User.IsInRole("Manager") || 
        context.User.IsInRole("Admin")));
```

## 📊 Telemetry

### Span Tracé

```csharp
// Chaque vérification d'autorisation crée un span:
Activity.Current?.AddTag("authorization.check", "user.manage");
Activity.Current?.AddTag("authorization.result", result);
Activity.Current?.AddTag("authorization.duration_ms", duration);
```

### Logs Associés

```json
{
  "timestamp": "2024-12-05T10:30:45Z",
  "level": "Information",
  "message": "Authorization check",
  "properties": {
    "userId": "user-123",
    "permission": "user.manage",
    "result": "Allowed",
    "duration_ms": 15.5,
    "traceId": "0af7651916cd43dd8448eb211c80319c"
  }
}
```

## ⚠️ Pièges Courants

| Piège | Solution |
|---|---|
| ❌ Authentification non configurée | ✅ Toujours appeler `AddAuthentication()` avant `AddAuthorization()` |
| ❌ Oublier `[Authorize]` | ✅ Utiliser `[AllowAnonymous]` explicitement pour endpoints publiques |
| ❌ Chevauchement de politiques | ✅ Utiliser des noms de politiques descriptifs et uniques |
| ❌ Claims non présents | ✅ Vérifier la source du token et les mappings de claims |

## 🧪 Tests

```csharp
[Fact]
public async Task HasPermissionAsync_WithValidPermission_ReturnsTrue()
{
    // Arrange
    var authorization = new Authorization(_httpContextAccessor);
    var mockPrincipal = new ClaimsPrincipal(new ClaimsIdentity(new[]
    {
        new Claim("permission", "user.manage")
    }));
    
    // Act
    var result = await authorization.HasPermissionAsync("user.manage", CancellationToken.None);
    
    // Assert
    Assert.True(result);
}
```

## 🔗 Ressources Associées

- [Authorization.cs](../Authorizations/Authorization.cs)
- [AuthorizationPolicies.cs](../Authorizations/AuthorizationPolicies.cs)
- [TracingAuthorizationService.cs](../Authorizations/TracingAuthorizationService.cs)
- [Configuration.md](./Configuration.md)

## 📚 Références

- [ASP.NET Core Authorization](https://learn.microsoft.com/en-us/aspnet/core/security/authorization/)
- [OAuth 2.0 Specification](https://tools.ietf.org/html/rfc6749)
- [OpenID Connect](https://openid.net/connect/)

---

**Dernière mise à jour**: Décembre 2024  
**Version**: 1.0.0
