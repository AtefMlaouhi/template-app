# ⏰ Background Jobs

## 📌 Vue d'ensemble

Le module Background Jobs fournit une solution complète pour les tâches planifiées et asynchrones avec Hangfire. Cela inclut l'interface de monitoring, la persistance, et la gestion des failovers.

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

## 🔑 Composants Clés

### 1. **HangfireExtensions**
Configuration de base de Hangfire.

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
Configuration et sécurité du dashboard.

```csharp
public static class HangfireDashboardExtensions
{
    public static IApplicationBuilder MapHangfireDashboard(
        this IApplicationBuilder app,
        string path = "/hangfire");
}
```

### 3. **Job Scheduler**
Enregistrement et planification des jobs.

## 🚀 Configuration

### Dans Program.cs

```csharp
// Enregistrer Hangfire
builder.Services.AddHangfireServices(builder.Configuration);

var app = builder.Build();

// Configurer Hangfire
app.UseHangfireServices();

// Mapper le dashboard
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

## 💡 Exemples d'Utilisation

### 1. Fire & Forget Jobs

```csharp
public class NotificationService
{
    private readonly IBackgroundJobClient _backgroundJobClient;
    
    public void SendEmailAsync(string email, string subject, string body)
    {
        // Enqueuer le job immédiatement
        _backgroundJobClient.Enqueue<EmailSender>(x => 
            x.SendAsync(email, subject, body, CancellationToken.None));
    }
}

public class EmailSender
{
    public async Task SendAsync(string email, string subject, string body, CancellationToken ct)
    {
        // Envoyer l'email
        // Ce code s'exécute dans un worker en arrière-plan
    }
}
```

### 2. Scheduled Jobs (Planifiés)

```csharp
public class ReportGenerationService
{
    private readonly IRecurringJobManager _recurringJobManager;
    
    public void ScheduleDailyReports()
    {
        // Générer un rapport chaque jour à 2h du matin
        _recurringJobManager.AddOrUpdate<ReportGenerator>(
            jobId: "daily-sales-report",
            methodCall: x => x.GenerateSalesReportAsync(CancellationToken.None),
            cronExpression: Cron.Daily(2, 0));
        
        // Toutes les heures
        _recurringJobManager.AddOrUpdate<ReportGenerator>(
            jobId: "hourly-metrics",
            methodCall: x => x.GenerateMetricsAsync(CancellationToken.None),
            cronExpression: Cron.Hourly());
        
        // Chaque lundi à midi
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
        // Générer le rapport
    }
    
    public async Task GenerateMetricsAsync(CancellationToken ct)
    {
        // Générer les métriques
    }
    
    public async Task GenerateWeeklySummaryAsync(CancellationToken ct)
    {
        // Générer le résumé hebdomadaire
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
        // Enqueuer le job pour s'exécuter dans 24 heures
        _backgroundJobClient.Schedule<RefundProcessor>(x =>
            x.ProcessAsync(orderId, CancellationToken.None),
            TimeSpan.FromHours(24));
    }
}

public class RefundProcessor
{
    public async Task ProcessAsync(string orderId, CancellationToken ct)
    {
        // Traiter le remboursement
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
        // Job initial
        var jobId = _backgroundJobClient.Enqueue<WorkflowStep1>(x => 
            x.ExecuteAsync(CancellationToken.None));
        
        // Job 2 s'exécute après Job 1
        var jobId2 = _backgroundJobClient.ContinueJobWith<WorkflowStep2>(jobId, x =>
            x.ExecuteAsync(CancellationToken.None));
        
        // Job 3 s'exécute après Job 2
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
        // Récupérer les IDs utilisateurs
        var userIds = GetAllUserIds(); // IEnumerable<string>
        
        // Créer un job batch
        var batch = new BatchClient(_backgroundJobClient);
        
        // Enqueuer un job pour chaque utilisateur
        batch.StartNew(batchId =>
        {
            foreach (var userId in userIds)
            {
                _backgroundJobClient.Enqueue<UserExporter>(x =>
                    x.ExportAsync(userId, format, CancellationToken.None));
            }
        });
        
        // Exécuter un job de finalisation après tous les autres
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
        // Enqueuer avec 3 tentatives en cas d'erreur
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
            // Traiter les données
            await ProcessAsync(jobData, ct);
        }
        catch (TemporaryException ex)
        {
            _logger.LogWarning($"Erreur temporaire: {ex.Message}. Nouvelle tentative...");
            throw; // Hangfire va réessayer automatiquement
        }
        catch (PermanentException ex)
        {
            _logger.LogError($"Erreur permanente: {ex.Message}. Abandon.");
            // Envoyer une alerte
        }
    }
    
    private async Task ProcessAsync(string jobData, CancellationToken ct)
    {
        // Logique métier
    }
}
```

## 📊 Telemetry

### Dashboard Hangfire

L'interface web est accessible à `/hangfire` et affiche :
- 📊 État des jobs (Succeeded, Failed, Enqueued, Processing)
- 📈 Statistiques de performance
- 🔄 Historique des exécutions
- 🛠️ Actions de maintenance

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

## 🎯 Expressions CRON Courantes

| Expression | Fréquence |
|---|---|
| `Cron.Minutely()` | Chaque minute |
| `Cron.Hourly()` | Chaque heure |
| `Cron.Daily()` | Chaque jour à minuit |
| `Cron.Daily(2, 30)` | Chaque jour à 2h30 |
| `Cron.Weekly()` | Chaque lundi à minuit |
| `Cron.Weekly(DayOfWeek.Friday, 15, 0)` | Chaque vendredi à 15h |
| `Cron.Monthly()` | Le 1er de chaque mois |
| `Cron.YearlyOnJanuary1()` | 1er janvier |

## ⚠️ Pièges Courants

| Piège | Solution |
|---|---|
| ❌ Jobs qui se chevauchent | ✅ Utiliser des locks ou vérifier l'état précédent |
| ❌ Dépendances non injectées | ✅ Enregistrer les dépendances dans DI |
| ❌ Pas de gestion d'erreur | ✅ Implémenter retry et fallback |
| ❌ Jobs trop longs | ✅ Diviser en sous-jobs avec continuations |
| ❌ Pas de monitoring | ✅ Utiliser le Hangfire Dashboard |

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
    // Vérifier que l'email a été envoyé
}
```

## 🔗 Ressources Associées

- [HangfireExtensions.cs](../Jobs/HangfireExtensions.cs)
- [HangfireDashboardExtensions.cs](../Jobs/HangfireDashboardExtensions.cs)

## 📚 Références

- [Hangfire Documentation](https://docs.hangfire.io/)
- [CRON Expressions](https://en.wikipedia.org/wiki/Cron)
- [Background Job Best Practices](https://docs.microsoft.com/en-us/dotnet/fundamentals/networking/sockets/socket-performance-tips)

---

**Dernière mise à jour**: Décembre 2024  
**Version**: 1.0.0
