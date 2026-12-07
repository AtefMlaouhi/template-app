# 🔐 Authorization & Authentication

## 📌 Overview

The authorization module provides a complete implementation of OAuth2/OIDC authentication and role and permission-based authorization. It integrates traceability with OpenTelemetry.

## 🏗️ Architecture

```mermaid
graph LR
    Request["HTTP Request"]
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

## 🔑 Key Components

### 1. **Authorization**
Main class managing authorization logic with traceability.

**File**: `Authorizations/Authorization.cs`

```csharp
public class Authorization
{
    // Check if user has permission
    public Task<bool> HasPermissionAsync(string permission, CancellationToken ct);
    
    // Check if user has role
    public Task<bool> HasRoleAsync(string role, CancellationToken ct);
    
    // Check if user has resource
    public Task<bool> HasResourceAsync(string resource, CancellationToken ct);
}
```

### 2. **AuthorizationPolicies**
Definition of authorization policies.

```csharp
public class AuthorizationPolicies
{
    public const string AdminOnly = "AdminOnly";
    public const string UserManagement = "UserManagement";
    public const string ReportAccess = "ReportAccess";
}
```

### 3. **TracingAuthorizationService**
Service with integrated OpenTelemetry traceability.

```csharp
public class TracingAuthorizationService
{
    // Each call is traced with OpenTelemetry
    public Task<AuthorizationResult> CheckAsync(AuthorizationContext context);
}
```

### 4. **Identity Provider Integration**
Support for external identity providers (OAuth2, OIDC, SAML).

## 🚀 Configuration

### In Program.cs

```csharp
builder.Services.AddAuthorization(options =>
{
    // Administrator policy
    options.AddPolicy(AuthorizationPolicies.AdminOnly, policy =>
        policy.RequireRole("Admin"));
    
    // User management policy
    options.AddPolicy(AuthorizationPolicies.UserManagement, policy =>
        policy.RequireClaim("permission", "user.manage"));
});

// Authentication configuration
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

## 💡 Usage Examples

### 1. Protect an Endpoint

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

### 2. Check Permissions Dynamically

```csharp
public class ReportService
{
    private readonly Authorization _authorization;
    
    public async Task<Report> GetReportAsync(string reportId, CancellationToken ct)
    {
        // Check permission
        if (!await _authorization.HasPermissionAsync("report.read", ct))
            throw new UnauthorizedAccessException("Cannot read reports");
            
        return await _dbContext.Reports.FindAsync(reportId);
    }
}
```

### 3. Use Authorization in MediatR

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
        // Check access to user resources
        if (!await _authorization.HasResourceAsync($"user:{request.UserId}", ct))
            throw new UnauthorizedAccessException();
            
        return await _userRepository.GetUserDtoAsync(request.UserId, ct);
    }
}
```

### 4. Custom Policy Handler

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

## 🎯 Common Use Cases

### Admin Only
```csharp
[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
public IActionResult AdminAction() { }
```

### Specific Role
```csharp
[Authorize(Roles = "Manager,Admin")]
public IActionResult ManagerAction() { }
```

### Specific Permission
```csharp
[Authorize(Policy = AuthorizationPolicies.UserManagement)]
public IActionResult ManageUsers() { }
```

### Combination of Policies
```csharp
options.AddPolicy("ManagerOrAdmin", policy =>
    policy.RequireAssertion(context =>
        context.User.IsInRole("Manager") || 
        context.User.IsInRole("Admin")));
```

## 📊 Telemetry

### Traced Span

```csharp
// Each authorization check creates a span:
Activity.Current?.AddTag("authorization.check", "user.manage");
Activity.Current?.AddTag("authorization.result", result);
Activity.Current?.AddTag("authorization.duration_ms", duration);
```

### Associated Logs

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

## ⚠️ Common Pitfalls

| Pitfall | Solution |
|---|---|
| ❌ Authentication not configured | ✅ Always call `AddAuthentication()` before `AddAuthorization()` |
| ❌ Forget `[Authorize]` | ✅ Use `[AllowAnonymous]` explicitly for public endpoints |
| ❌ Policy overlap | ✅ Use descriptive and unique policy names |
| ❌ Claims not present | ✅ Check token source and claim mappings |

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

## 🔗 Related Resources

- [Authorization.cs](../Authorizations/Authorization.cs)
- [AuthorizationPolicies.cs](../Authorizations/AuthorizationPolicies.cs)
- [TracingAuthorizationService.cs](../Authorizations/TracingAuthorizationService.cs)
- [Configuration.md](./Configuration.md)

## 📚 References

- [ASP.NET Core Authorization](https://learn.microsoft.com/en-us/aspnet/core/security/authorization/)
- [OAuth 2.0 Specification](https://tools.ietf.org/html/rfc6749)
- [OpenID Connect](https://openid.net/connect/)

---

**Last updated**: December 2024  
**Version**: 1.0.0
