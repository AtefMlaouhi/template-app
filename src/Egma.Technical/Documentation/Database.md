# 🗄️ Database

## 📌 Vue d'ensemble

Le module Database fournit une couche d'intégration Entity Framework Core avec interception, logging des performances, et audit automatique. Les intercepteurs capturent chaque opération pour monitoring et diagnostic.

## 🏗️ Architecture

```mermaid
graph TB
    App["Application"]
    DbContext["DbContext"]
    
    SaveInterceptor["PersistenceSaveChangesInterceptor"]
    PerformanceInterceptor["DatabaseCommandPerformanceInterceptor"]
    
    Command["Commande SQL"]
    DB["Base de Données"]
    
    Telemetry["Telemetry"]
    Logging["Logging"]
    
    App --> DbContext
    DbContext --> SaveInterceptor
    DbContext --> PerformanceInterceptor
    
    SaveInterceptor --> Command
    PerformanceInterceptor --> Command
    
    Command --> DB
    
    SaveInterceptor --> Telemetry
    PerformanceInterceptor --> Logging
    Telemetry --> Logging
    
    style App fill:#4A90E2
    style DbContext fill:#7ED321
    style SaveInterceptor fill:#F5A623
    style PerformanceInterceptor fill:#50E3C2
    style Logging fill:#BD10E0
```

## 🔑 Composants Clés

### 1. **PersistenceSaveChangesInterceptor**
Intercepteur pour SaveChanges et SaveChangesAsync.

```csharp
public class PersistenceSaveChangesInterceptor : SaveChangesInterceptor
{
    // Exécuté avant SaveChanges
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default);
    
    // Exécuté après SaveChanges
    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default);
}
```

### 2. **DatabaseCommandPerformanceInterceptor**
Intercepteur pour les commandes SQL avec monitoring de performance.

```csharp
public class DatabaseCommandPerformanceInterceptor : DbCommandInterceptor
{
    // Exécuté avant la commande SQL
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default);
    
    // Exécuté après la commande SQL
    public override ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        DbDataReader result,
        CancellationToken cancellationToken = default);
}
```

## 🚀 Configuration

### Dans Program.cs

```csharp
builder.Services.AddDbContext<ApplicationDbContext>((serviceProvider, options) =>
{
    options.UseSqlServer(configuration.GetConnectionString("DefaultConnection"))
        .AddInterceptors(
            serviceProvider.GetRequiredService<PersistenceSaveChangesInterceptor>(),
            serviceProvider.GetRequiredService<DatabaseCommandPerformanceInterceptor>()
        )
        .EnableDetailedErrors()
        .EnableSensitiveDataLogging(false); // À true seulement en développement
});

// Enregistrer les intercepteurs
builder.Services.AddScoped<PersistenceSaveChangesInterceptor>();
builder.Services.AddScoped<DatabaseCommandPerformanceInterceptor>();
```

### appsettings.json

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=myapp;Trusted_Connection=true;"
  },
  "Database": {
    "LogSqlQueries": true,
    "SlowQueryThreshold": 500,
    "EnableDetailedErrors": false,
    "EnableSensitiveDataLogging": false
  }
}
```

## 💡 Exemples d'Utilisation

### 1. Opérations CRUD Standard

```csharp
public class UserRepository
{
    private readonly ApplicationDbContext _dbContext;
    
    public async Task<User> CreateAsync(User user, CancellationToken ct)
    {
        // Ajouter l'entité
        _dbContext.Users.Add(user);
        
        // SaveChanges déclenche les intercepteurs
        await _dbContext.SaveChangesAsync(ct);
        
        return user;
    }
    
    public async Task<User?> GetByIdAsync(int id, CancellationToken ct)
    {
        return await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
    }
    
    public async Task UpdateAsync(User user, CancellationToken ct)
    {
        _dbContext.Users.Update(user);
        await _dbContext.SaveChangesAsync(ct);
    }
    
    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var user = await _dbContext.Users.FindAsync(new object[] { id }, cancellationToken: ct);
        if (user != null)
        {
            _dbContext.Users.Remove(user);
            await _dbContext.SaveChangesAsync(ct);
        }
    }
}
```

### 2. Batch Operations

```csharp
public class BulkInsertService
{
    private readonly ApplicationDbContext _dbContext;
    
    public async Task InsertMultipleAsync(IEnumerable<User> users, CancellationToken ct)
    {
        // Désactiver le tracking pour les grandes insertions
        _dbContext.ChangeTracker.AutoDetectChangesEnabled = false;
        
        try
        {
            const int batchSize = 1000;
            var batch = new List<User>(batchSize);
            
            foreach (var user in users)
            {
                batch.Add(user);
                
                if (batch.Count >= batchSize)
                {
                    _dbContext.Users.AddRange(batch);
                    await _dbContext.SaveChangesAsync(ct);
                    batch.Clear();
                }
            }
            
            // Insérer les éléments restants
            if (batch.Count > 0)
            {
                _dbContext.Users.AddRange(batch);
                await _dbContext.SaveChangesAsync(ct);
            }
        }
        finally
        {
            _dbContext.ChangeTracker.AutoDetectChangesEnabled = true;
        }
    }
}
```

### 3. Transactions

```csharp
public class TransferService
{
    private readonly ApplicationDbContext _dbContext;
    
    public async Task TransferMoneyAsync(
        int fromAccountId,
        int toAccountId,
        decimal amount,
        CancellationToken ct)
    {
        using var transaction = await _dbContext.Database.BeginTransactionAsync(ct);
        
        try
        {
            // Débiter le compte source
            var fromAccount = await _dbContext.Accounts.FindAsync(
                new object[] { fromAccountId }, cancellationToken: ct);
            fromAccount.Balance -= amount;
            
            // Créditer le compte destination
            var toAccount = await _dbContext.Accounts.FindAsync(
                new object[] { toAccountId }, cancellationToken: ct);
            toAccount.Balance += amount;
            
            // Sauvegarder (déclenche les intercepteurs)
            await _dbContext.SaveChangesAsync(ct);
            
            // Valider la transaction
            await transaction.CommitAsync(ct);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }
}
```

### 4. Querys Complexes

```csharp
public class ProductSearchService
{
    private readonly ApplicationDbContext _dbContext;
    
    public async Task<IEnumerable<ProductDto>> SearchAsync(
        string searchTerm,
        int categoryId,
        decimal minPrice,
        decimal maxPrice,
        CancellationToken ct)
    {
        // La requête est interceptée et loggée
        return await _dbContext.Products
            .AsNoTracking()
            .Where(p => p.Category.Id == categoryId)
            .Where(p => p.Price >= minPrice && p.Price <= maxPrice)
            .Where(p => p.Name.Contains(searchTerm) || p.Description.Contains(searchTerm))
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new ProductDto
            {
                Id = p.Id,
                Name = p.Name,
                Price = p.Price,
                CategoryName = p.Category.Name
            })
            .Take(100)
            .ToListAsync(ct);
    }
}
```

## 📊 Telemetry & Logging

### Performance Monitoring

```json
{
  "timestamp": "2024-12-05T10:30:45Z",
  "level": "Warning",
  "message": "Slow database query detected",
  "properties": {
    "query": "SELECT [u].[Id], [u].[Name] FROM [Users] AS [u] WHERE [u].[IsActive] = 1",
    "duration_ms": 1250,
    "threshold_ms": 500,
    "parameters": [],
    "severity": "Warning"
  }
}
```

### Automatic Audit Logging

```json
{
  "timestamp": "2024-12-05T10:30:45Z",
  "level": "Information",
  "message": "Database changes saved",
  "properties": {
    "added_count": 2,
    "updated_count": 5,
    "deleted_count": 1,
    "total_duration_ms": 125,
    "user": "user@example.com"
  }
}
```

## 🎯 Stratégies d'Optimisation

### 1. Projections (Select)

```csharp
// ❌ Mauvais: Charge tout l'objet
var users = await _dbContext.Users
    .Where(u => u.IsActive)
    .ToListAsync();

// ✅ Bon: Charge seulement les colonnes nécessaires
var users = await _dbContext.Users
    .AsNoTracking()
    .Where(u => u.IsActive)
    .Select(u => new { u.Id, u.Name })
    .ToListAsync();
```

### 2. Lazy Loading vs Eager Loading

```csharp
// ❌ N+1 Query Problem
var users = await _dbContext.Users.ToListAsync();
foreach (var user in users)
{
    Console.WriteLine(user.Orders.Count); // Requête pour chaque utilisateur!
}

// ✅ Eager Loading
var users = await _dbContext.Users
    .Include(u => u.Orders)
    .ToListAsync();
```

### 3. Batch Operations

```csharp
// ❌ Lent: Une requête par élément
foreach (var id in ids)
{
    var user = await _dbContext.Users.FindAsync(id);
    // traiter...
}

// ✅ Rapide: Une seule requête
var users = await _dbContext.Users
    .Where(u => ids.Contains(u.Id))
    .ToListAsync();
```

## ⚠️ Pièges Courants

| Piège | Solution |
|---|---|
| ❌ N+1 Query Problem | ✅ Utiliser Include() pour Eager Loading |
| ❌ Tracking d'entités inutiles | ✅ Utiliser AsNoTracking() pour les requêtes read-only |
| ❌ Querys non optimisées | ✅ Utiliser des projections (Select) pour les DTOs |
| ❌ Pas de pagination | ✅ Implémenter Skip/Take pour les grandes listes |
| ❌ Transactions trop longues | ✅ Minimiser le scope des transactions |

## 🧪 Tests

```csharp
[Fact]
public async Task SaveAsync_LogsPerformance()
{
    // Arrange
    var user = new User { Name = "John Doe" };
    
    // Act
    _dbContext.Users.Add(user);
    await _dbContext.SaveChangesAsync();
    
    // Assert
    // Vérifier les logs de performance
}
```

## 🔗 Ressources Associées

- [PersistenceSaveChangesInterceptor.cs](../Database/Interceptors/PersistenceSaveChangesInterceptor.cs)
- [DatabaseCommandPerformanceInterceptor.cs](../Database/Interceptors/DatabaseCommandPerformanceInterceptor.cs)
- [HealthChecks.md](./HealthChecks.md)

## 📚 Références

- [Entity Framework Core Documentation](https://learn.microsoft.com/en-us/ef/core/)
- [EF Core Interceptors](https://learn.microsoft.com/en-us/ef/core/logging-events-diagnostics/interceptors)
- [Query Performance Tuning](https://learn.microsoft.com/en-us/ef/core/performance/query-performance-advice)

---

**Dernière mise à jour**: Décembre 2024  
**Version**: 1.0.0
