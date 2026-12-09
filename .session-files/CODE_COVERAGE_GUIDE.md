# Guide - Test Coverage Code

## ✅ Le Coverage Fonctionne!

Le coverage génère automatiquement des fichiers `.coverage` lors de l'exécution des tests avec le flag `--collect "Code Coverage"`.

---

## 🧪 Comment Exécuter les Tests avec Coverage

### Pour les Tests AzureServiceBus (Infrastructure)

```bash
# Avec coverage
dotnet test tests/Egma.Template.Infrastructure.Tests/ \
  --filter "AzureServiceBus" \
  --collect "Code Coverage"

# Résultat
# ✅ 21 tests passés
# 📊 Fichier coverage: TestResults/*/atefmlaouhi_*.coverage
```

### Pour les Tests Observabilité

```bash
# Avec coverage
dotnet test tests/Egma.Technical.Tests/ \
  --filter "MassTransitAzureServiceBusObservability" \
  --collect "Code Coverage"

# Résultat
# ✅ 21 tests passés
# 📊 Fichier coverage: TestResults/*/atefmlaouhi_*.coverage
```

### Les Deux Suites

```bash
# Infrastructure
dotnet test tests/Egma.Template.Infrastructure.Tests/ \
  --filter "AzureServiceBus" \
  --collect "Code Coverage"

# Observabilité
dotnet test tests/Egma.Technical.Tests/ \
  --filter "MassTransitAzureServiceBusObservability" \
  --collect "Code Coverage"

# Total: 42 tests passés ✅
```

---

## 📊 Localisation des Fichiers Coverage

Les fichiers `.coverage` sont générés dans:

```
tests/Egma.Template.Infrastructure.Tests/TestResults/<uuid>/
└── atefmlaouhi_*.coverage

tests/Egma.Technical.Tests/TestResults/<uuid>/
└── atefmlaouhi_*.coverage
```

**Exemple de sortie:**

```
Attachments:
  /Users/atefmlaouhi/Documents/egma/egma-template/tests/Egma.Template.Infrastructure.Tests/TestResults/a7547867-9de3-4fb4-bc06-3efa4f55fd53/atefmlaouhi_atefs-macbook-pro-21_2026-12-08.20_25_04.coverage
```

---

## 🔍 Comment Analyser le Coverage

### Option 1: Utiliser Visual Studio Code

1. **Installer l'extension Coverage Gutters**

   ```
   Code > Extensions > Coverage Gutters
   ```
2. **Lancer les tests avec coverage**

   ```bash
   dotnet test tests/Egma.Template.Infrastructure.Tests/ --filter "AzureServiceBus" --collect "Code Coverage"
   ```
3. **Ouvrir le fichier coverage**

   - Menu: Command Palette (Cmd+Shift+P)
   - Chercher: "Coverage Gutters: Display Coverage"
   - Sélectionner le fichier `.coverage`

### Option 2: Utiliser Visual Studio

1. Ouvrir le fichier `.coverage` directement
2. Visual Studio affiche:
   - Couverture globale
   - Couverture par fonction
   - Lignes couvertes vs non couvertes

### Option 3: Générer un Rapport HTML avec ReportGenerator

```bash
# Installer ReportGenerator (si pas déjà installé)
dotnet tool install -g reportgenerator

# Générer le rapport
reportgenerator \
  -reports:tests/Egma.Template.Infrastructure.Tests/TestResults/*/*.coverage \
  -targetdir:./coverage-report \
  -reporttypes:Html

# Ouvrir le rapport
open coverage-report/index.html
```

---

## 📈 Couverture Attendue pour Azure Service Bus

### AzureServiceBusOptions.cs

Les tests couvrent:

- ✅ Accès à la propriété `SectionName`
- ✅ Lecture de la propriété `ConnectionString`
- ✅ Toutes les variantes (null, vide, whitespace, etc.)

**Couverture attendue: 100%** pour les propriétés testées

### AzureServiceBusConfigurationTests.cs

Les tests couvrent:

- ✅ Enregistrement des options via DI
- ✅ Binding de configuration IOptions<AzureServiceBusOptions></azureservicebusoptions>
- ✅ Fusion de sources de configuration
- ✅ Validation d'annotations

**Couverture attendue: 100%** pour ServiceCollectionExtensions.AddAzureServiceBusOptions()

### MessagingTracing.cs

Les tests couvrent:

- ✅ Enregistrement ActivityListener
- ✅ Reconnaissance activities Azure Service Bus
- ✅ Enrichissement activities MassTransit
- ✅ Normalisation opérations

**Couverture attendue: Élevée** pour AddMassTransitAzureServiceBusObservability()

---

## 🔧 Interprétation des Résultats

### Lignes Vertes

✅ **Couvertes** - Exécutées par les tests

### Lignes Rouges

❌ **Non couvertes** - Pas exécutées par les tests

### Lignes Jaunes

⚠️ **Partiellement couvertes** - Certains chemins couverts, d'autres non

---

## 💡 Bonnes Pratiques

1. **Toujours lancer le coverage lors du développement**

   ```bash
   dotnet test --collect "Code Coverage"
   ```
2. **Vérifier la couverture des nouveaux tests**

   - Minimum 80% recommandé
   - 100% pour les chemins critiques
3. **Utiliser le coverage pour trouver les gaps**

   - Chercher les lignes rouges
   - Ajouter des tests si nécessaire
4. **Ne pas viser 100% partout**

   - Configuration et setup: 80-90%
   - Logique métier: 90-100%
   - Code généré: pas critique

---

## ⚙️ Configuration du Coverage

Le coverage utilise **Microsoft.CodeCoverage** (inclus dans les projets de test).

**Pas de configuration supplémentaire requise** - tout fonctionne automatiquement avec:

```bash
dotnet test ... --collect "Code Coverage"
```

---

## 🎯 Résumé


| Action                           | Commande                                    |
| ---------------------------------- | --------------------------------------------- |
| Exécuter tests + coverage       | `dotnet test ... --collect "Code Coverage"` |
| Afficher couverture dans VS Code | Coverage Gutters > Display Coverage         |
| Générer rapport HTML           | `reportgenerator`                           |
| Localiser fichiers .coverage     | `tests/*/TestResults/*/*.coverage`          |

**Le coverage fonctionne parfaitement! ✅**
