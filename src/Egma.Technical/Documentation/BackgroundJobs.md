# ⏰ Background Jobs

## 📌 Overview

The Background Jobs module provides a complete solution for scheduled and asynchronous tasks with Hangfire. This includes the monitoring interface, persistence, and failover management.

## 🏗️ Architecture

```mermaid
graph TB
    App["Application"]
    
    Enqueue["Enqueue Job"]
    Queue["Job Queue"]
    Worker["Background Worker"]
    
    Storage["Persistent Storage"]
    Dashboard["Hangfire Dashboard"]
    
    Result["Job Result"]
    Retry["Retry Logic"]
    
    App --> Enqueue
    Enqueue --> Queue
    Queue --> Worker
    Worker --> Storage
    
    Storage --> Dashboard
    Storage --> Retry
    
    Retry --> Queue
    
    Worker --> Result
    
    style App fill:#4A90E2
    style Queue fill:#7ED321
    style Worker fill:#F5A623
    style Dashboard fill:#50E3C2
    style Retry fill:#BD10E0
```

## 🔑 Key Components

### 1. **HangfireExtensions**
Basic Hangfire configuration.

```csharp
public static class HangfireExtensions
{
    public static IServiceCollection AddHangfireServices(
        this IServiceCollection services,
        IConfiguration configuration);
        
    public static IApplicationBuilder UseHangfireServices(
        this IApplicationBuilder app);
}
```

### 2. **HangfireDashboardExtensions**
Dashboard configuration and security.

```csharp
public static class HangfireDashboardExtensions
{
    public static IApplicationBuilder MapHangfireDashboard(
        this IApplicationBuilder app,
        string path = "/hangfire");
}
```

### 3. **Job Scheduler**
Job registration and scheduling.

## 🚀 Configuration

### In Program.cs

```csharp
// Register Hangfire
builder.Services.AddHangfireServices(builder.Configuration);

var app = builder.Build();

// Configure Hangfire
app.UseHangfireServices();

// Map the dashboard
app.MapHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = new[] { new HangfireAuthorizationFilter() },
    IgnoreAntiforgeryToken = true
});

app.Run();
```

### appsettings.json

```json
{
  "Hangfire": {
    "Enabled": true,
    "StorageType": "SqlServer",
    "ConnectionString": "Server=localhost;Database=hangfire;Trusted_Connection=true;",
    "WorkerCount": 4,
    "JobExpirationDays": 30,
    "Dashboard": {
      "Enabled": true,
      "Path": "/hangfire",
      "RequireAuthorization": true
    }
  }
}
```

### Configuring recurring-job schedules

Recurring job cron expressions can be configured per job in the consuming
application's `appsettings.json`. Use Hangfire's five-field cron format:

```json
{
  "Hangfire": {
    "RecurringJobs": {
      "PurgeDeletedItems": { "Cron": "0 2 * * *" },
      "MemoryCleanup": { "Cron": "*/10 * * * *" },
      "NotificationPublishing": { "Cron": "*/10 * * * *" }
    }
  }
}
```

The NuGet package reads these settings when scheduling its memory-cleanup and
notification-publishing jobs. Applications can use
`IConfiguration.GetRecurringJobCron(jobName, defaultCron)` for their own
recurring jobs. Missing entries use the supplied default; explicitly empty cron
values are rejected.

## 💡 Usage Examples

### 1. Fire & Forget Jobs

```csharp
public class NotificationService
{
    private readonly IBackgroundJobClient _backgroundJobClient;
    
    public void SendEmailAsync(string email, string subject, string body)
    {
        // Enqueue the job immediately
        _backgroundJobClient.Enqueue<EmailSender>(x => 
            x.SendAsync(email, subject, body, CancellationToken.None));
    }
}

public class EmailSender
{
    public async Task SendAsync(string email, string subject, string body, CancellationToken ct)
    {
        // Send the email
        // This code executes in a background worker
    }
}
```

### 2. Scheduled Jobs

```csharp
public class ReportGenerationService
{
    private readonly IRecurringJobManager _recurringJobManager;
    
    public void ScheduleDailyReports()
    {
        // Generate a report every day at 2 AM
        _recurringJobManager.AddOrUpdate<ReportGenerator>(
            jobId: "daily-sales-report",
            methodCall: x => x.GenerateSalesReportAsync(CancellationToken.None),
            cronExpression: Cron.Daily(2, 0));
        
        // Every hour
        _recurringJobManager.AddOrUpdate<ReportGenerator>(
            jobId: "hourly-metrics",
            methodCall: x => x.GenerateMetricsAsync(CancellationToken.None),
            cronExpression: Cron.Hourly());
        
        // Every Monday at noon
        _recurringJobManager.AddOrUpdate<ReportGenerator>(
            jobId: "weekly-summary",
            methodCall: x => x.GenerateWeeklySummaryAsync(CancellationToken.None),
            cronExpression: Cron.Weekly(DayOfWeek.Monday, 12, 0));
    }
}

public class ReportGenerator
{
    public async Task GenerateSalesReportAsync(CancellationToken ct)
    {
        // Generate the report
    }
    
    public async Task GenerateMetricsAsync(CancellationToken ct)
    {
        // Generate the metrics
    }
    
    public async Task GenerateWeeklySummaryAsync(CancellationToken ct)
    {
        // Generate the weekly summary
    }
}
```

### 3. Delayed Jobs

```csharp
public class OrderService
{
    private readonly IBackgroundJobClient _backgroundJobClient;
    
    public void ProcessRefund(string orderId)
    {
        // Enqueue the job to run in 24 hours
        _backgroundJobClient.Schedule<RefundProcessor>(x =>
            x.ProcessAsync(orderId, CancellationToken.None),
            TimeSpan.FromHours(24));
    }
}

public class RefundProcessor
{
    public async Task ProcessAsync(string orderId, CancellationToken ct)
    {
        // Process the refund
    }
}
```

### 4. Continuations

```csharp
public class ComplexWorkflowService
{
    private readonly IBackgroundJobClient _backgroundJobClient;
    
    public void StartComplexWorkflow()
    {
        // Initial job
        var jobId = _backgroundJobClient.Enqueue<WorkflowStep1>(x => 
            x.ExecuteAsync(CancellationToken.None));
        
        // Job 2 executes after Job 1
        var jobId2 = _backgroundJobClient.ContinueJobWith<WorkflowStep2>(jobId, x =>
            x.ExecuteAsync(CancellationToken.None));
        
        // Job 3 executes after Job 2
        _backgroundJobClient.ContinueJobWith<WorkflowStep3>(jobId2, x =>
            x.ExecuteAsync(CancellationToken.None));
    }
}

public class WorkflowStep1
{
    public async Task ExecuteAsync(CancellationToken ct) { /* ... */ }
}

public class WorkflowStep2
{
    public async Task ExecuteAsync(CancellationToken ct) { /* ... */ }
}

public class WorkflowStep3
{
    public async Task ExecuteAsync(CancellationToken ct) { /* ... */ }
}
```

### 5. Batch Jobs

```csharp
public class BulkExportService
{
    private readonly IBackgroundJobClient _backgroundJobClient;
    
    public void ExportAllUsers(ExportFormat format)
    {
        // Get user IDs
        var userIds = GetAllUserIds(); // IEnumerable<string>
        
        // Create a batch job
        var batch = new BatchClient(_backgroundJobClient);
        
        // Enqueue a job for each user
        batch.StartNew(batchId =>
        {
            foreach (var userId in userIds)
            {
                _backgroundJobClient.Enqueue<UserExporter>(x =>
                    x.ExportAsync(userId, format, CancellationToken.None));
            }
        });
        
        // Execute a finalization job after all others
        _backgroundJobClient.ContinueJobWith<ExportFinalizer>(
            batchId,
            x => x.FinalizeAsync(format, CancellationToken.None));
    }
}
```

### 6. Retry & Failover

```csharp
public class ResilientJobService
{
    private readonly IBackgroundJobClient _backgroundJobClient;
    
    public void EnqueueWithRetry(string jobData)
    {
        // Enqueue with 3 retries on error
        var jobId = _backgroundJobClient.Enqueue<ResilientProcessor>(x =>
            x.ProcessWithRetryAsync(jobData, CancellationToken.None));
    }
}

public class ResilientProcessor
{
    private readonly ILogger<ResilientProcessor> _logger;
    
    public async Task ProcessWithRetryAsync(string jobData, CancellationToken ct)
    {
        try
        {
            // Process the data
            await ProcessAsync(jobData, ct);
        }
        catch (TemporaryException ex)
        {
            _logger.LogWarning($"Temporary error: {ex.Message}. Retrying...");
            throw; // Hangfire will automatically retry
        }
        catch (PermanentException ex)
        {
            _logger.LogError($"Permanent error: {ex.Message}. Giving up.");
            // Send an alert
        }
    }
    
    private async Task ProcessAsync(string jobData, CancellationToken ct)
    {
        // Business logic
    }
}
```

## 📊 Telemetry

### Hangfire Dashboard

The web interface is accessible at `/hangfire` and displays:
- 📊 Job status (Succeeded, Failed, Enqueued, Processing)
- 📈 Performance statistics
- 🔄 Execution history
- 🛠️ Maintenance actions

### Logs

```json
{
  "timestamp": "2024-12-05T10:30:45Z",
  "level": "Information",
  "message": "Background job executed",
  "properties": {
    "jobId": "job-123",
    "jobType": "EmailSender",
    "status": "Succeeded",
    "duration_ms": 1250,
    "retryCount": 0
  }
}
```

## 🎯 Common CRON Expressions

| Expression | Frequency |
|---|---|
| `Cron.Minutely()` | Every minute |
| `Cron.Hourly()` | Every hour |
| `Cron.Daily()` | Every day at midnight |
| `Cron.Daily(2, 30)` | Every day at 2:30 AM |
| `Cron.Weekly()` | Every Monday at midnight |
| `Cron.Weekly(DayOfWeek.Friday, 15, 0)` | Every Friday at 3 PM |
| `Cron.Monthly()` | 1st of every month |
| `Cron.YearlyOnJanuary1()` | January 1st |

## ⚠️ Common Pitfalls

| Pitfall | Solution |
|---|---|
| ❌ Overlapping jobs | ✅ Use locks or check previous state |
| ❌ Uninjected dependencies | ✅ Register dependencies in DI |
| ❌ No error handling | ✅ Implement retry and fallback |
| ❌ Jobs too long | ✅ Split into sub-jobs with continuations |
| ❌ No monitoring | ✅ Use the Hangfire Dashboard |

## 🧪 Tests

```csharp
[Fact]
public async Task ProcessAsync_WithValidData_Succeeds()
{
    // Arrange
    var processor = new EmailSender();
    
    // Act
    await processor.SendAsync("test@example.com", "Subject", "Body", CancellationToken.None);
    
    // Assert
    // Verify that the email was sent
}
```

## 🔗 Associated Resources

- [HangfireExtensions.cs](../Jobs/HangfireExtensions.cs)
- [HangfireDashboardExtensions.cs](../Jobs/HangfireDashboardExtensions.cs)

## 📚 References

- [Hangfire Documentation](https://docs.hangfire.io/)
- [CRON Expressions](https://en.wikipedia.org/wiki/Cron)
- [Background Job Best Practices](https://docs.microsoft.com/en-us/dotnet/fundamentals/networking/sockets/socket-performance-tips)

---

**Last Updated**: December 2024  
**Version**: 1.0.0
