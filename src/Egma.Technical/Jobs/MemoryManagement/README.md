# Memory Management Module

Ce répertoire contient le service de gestion et d'analyse de la mémoire pour l'application.

## Structure

```
MemoryManagement/
├── IMemoryManagementService.cs      # Interface du service
├── MemoryManagementService.cs       # Implémentation du service
├── MemoryStatistics.cs              # Modèle de données
├── PInvoke.cs                       # Interopabilité P/Invoke (Windows)
└── MemoryManagementExports.cs       # Export barrel (documentation)
```

## Composants

### IMemoryManagementService
Interface définissant les opérations de gestion de mémoire:
- `AnalyzeAndCleanMemoryAsync(CancellationToken)` - Analyse et nettoie la mémoire
- `GetMemoryStatistics()` - Récupère les statistiques actuelles

### MemoryManagementService
Implémentation complète du service:
- Gestion du garbage collection agressif
- Trimming du working set (Windows)
- Suivi des métriques de mémoire
- Logging détaillé avec indicateurs emoji

### MemoryStatistics
Modèle de données contenant:
- WorkingSet (mémoire physique utilisée)
- PrivateMemory (mémoire non partagée)
- ManagedMemory (tas CLR)
- Métriques d'analyse et de durée

### PInvoke
Classe d'interopabilité pour les appels Windows:
- `SetProcessWorkingSetSize()` - Libère le working set non utilisé

## Utilisation

### Enregistrement (Dependency Injection)
```csharp
using Egma.Technical.Jobs.MemoryManagement;

// Dans HangfireExtensions.cs
builder.Services.AddSingleton<IMemoryManagementService, MemoryManagementService>();
```

### Utilisation
```csharp
using Egma.Technical.Jobs.MemoryManagement;

public class MyClass
{
    private readonly IMemoryManagementService _memoryService;
    
    public MyClass(IMemoryManagementService memoryService)
    {
        _memoryService = memoryService;
    }
    
    public async Task CleanMemoryAsync()
    {
        // Analyser et nettoyer la mémoire
        await _memoryService.AnalyzeAndCleanMemoryAsync(CancellationToken.None);
        
        // Récupérer les statistiques
        var stats = _memoryService.GetMemoryStatistics();
        Console.WriteLine($"Mémoire libérée: {stats.BytesFreed / 1024 / 1024}MB");
    }
}
```

## Logging

Le service utilise des logs détaillés avec indicateurs emoji:
- 🔍 Analyse initiée
- ✅ Analyse complétée
- 📊 Statistiques finales
- ⚠️ Avertissements (mémoire élevée)
- ❌ Erreurs
- ⏸️ Annulation

## Tests

Les tests sont situés dans:
- `tests/Egma.Technical.Tests/Jobs/MemoryManagementServiceTests.cs`
- `tests/Egma.Technical.Tests/Jobs/MemoryCleanupJobTests.cs`

Exécuter les tests:
```bash
dotnet test tests/Egma.Technical.Tests/ --filter "Memory"
```

## Performance

- **Exécution:** 50-500ms par cycle
- **Mémoire overhead:** <5MB
- **Impact CPU:** Minimal (toutes les 10 minutes)
- **I/O:** Stockage Hangfire uniquement

## Plateformes Supportées

- ✅ Windows (avec P/Invoke)
- ✅ Linux (graceful fallback)
- ✅ macOS (graceful fallback)

---

**Status:** ✅ Production Ready
**Namespace:** `Egma.Technical.Jobs.MemoryManagement`
