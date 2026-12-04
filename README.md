# Egma.Template

Modèle de solution .NET 10 issu d'Egma.Trading. Il reprend toute la partie technique (couches, CQRS, persistance, messaging, jobs, sécurité, observabilité, tests) avec un domaine d'exemple volontairement simple : `Item`.

Pour démarrer un nouveau service : copiez ce dossier, renommez `Egma.Template`, puis remplacez `Item` par votre domaine (voir « Ajouter une fonctionnalité »).

---

## Architecture

```text
src/
  Egma.Template.Domain          Agrégats, règles, événements de domaine (aucune dépendance technique, sans MediatR)
  Egma.Template.Application     CQRS (MediatR), validation, pipeline, traduction des événements, abstractions
  Egma.Template.Infrastructure  EF Core, MassTransit/outbox, Hangfire jobs, auth, corrélation, services externes
  Egma.Template.Api             Minimal APIs versionnées, OpenAPI, exceptions → ProblemDetails, logs, OTel, Hangfire
  Egma.Template.Contract        DTOs, événements d'intégration, client Refit de l'API
  Egma.Technical                Aspects techniques transverses (NuGet)
tests/
  Domain / Application / Infrastructure / Integration (Testcontainers) / Architecture (NetArchTest)
```

Les règles de dépendance et les conventions (suffixes, visibilité, domaine sans MediatR, handlers de domaine sans effet externe, publication sur le bus uniquement via l'outbox) sont **vérifiées par les tests d'architecture**.

### Parcours d'une commande

```text
POST /v1/api/items
  └─► LoggingBehavior ─► ValidationBehavior (FluentValidation → 400) ─► TransactionBehavior ─► CreateItemCommandHandler
        Item.Create(...) lève ItemCreated
        TransactionBehavior : IUnityOfWork.CommitAsync()  (une transaction SQL : données + outbox)
          └─► SaveChanges ─► AuditableDataInterceptor (CreatedAt/By) ─► DomainEventPublisherInterceptor
                └─► PublishIntegrationEventsOnDomainEvents ─► ItemCreatedIntegrationEvent ─► outbox MassTransit
                      ├─► trigger SQL : copie dans OutboxMessageArchive (même transaction)
                      └─► après commit : RabbitMQ (exchange egma-template.item-created) ─► ItemCreatedConsumer
        réponse reconstruite après commit (IPostCommitResponse) : champs d'audit à jour
```

## Ce que contient le modèle

| Sujet | Mise en œuvre |
| --- | --- |
| CQRS | `ICommand<T>` / `IQuery<T>`, réponses `ErrorOr<T>`, handlers `internal sealed`, validateurs publics |
| Pipeline | Logging → Validation → Transaction (commit automatique des commandes réussies, erreur de commit renvoyée) |
| Événements de domaine | Levés par les agrégats, distribués pendant `SaveChanges` (tours successifs), ordre explicite (`[DomainEventHandlerOrder]`) |
| Événements d'intégration | `Contract/IntegrationEvents`, types primitifs uniquement, URN et exchange fixes pour les consommateurs externes |
| Outbox | Outbox EF MassTransit dans la même transaction que les données ; consommateurs derrière l'inbox EF (idempotence) + retry |
| Archive | Chaque message de l'outbox est copié dans `OutboxMessageArchive` par un trigger (migration) ; l'application refuse de démarrer sans lui ; health check ; rejeu via `/outbox-archive/{id}/replay` (rôle admin) |
| Persistance | EF Core SQL Server, 2 contextes (`AppDbContext`, `MassTransitDbContext`) sur une connexion partagée, retry, audit, soft delete, concurrence optimiste (`Version`) |
| Jobs | Hangfire (stockage SQL, schéma `hangfire`), corrélation propagée, dashboard protégé par OIDC Keycloak, job récurrent `purge-deleted-items` |
| Sécurité | JWT Keycloak ; policy par défaut `Reader` (rôle `read`), écriture `User` (`write`), administration `Admin` (`admin`) ; CORS limité aux origines configurées |
| Services externes | Interface en Application ; implémentation fake (`UseFake = true`) ou client Refit réel (`UseFake = false`) ; `UseFake` obligatoire |
| Démarrage | `ValidateOnBuild` + `ValidateScopes` dans tous les environnements : une dépendance manquante fait échouer le démarrage |
| Erreurs | `IExceptionHandler` → ProblemDetails ; détail des exceptions seulement en Development/Localhost |
| Observabilité | Serilog (JSON, Elasticsearch, Seq), OpenTelemetry (OTLP, Prometheus, Zipkin), identifiant de corrélation HTTP → messages → jobs |
| Multi-tenant | `Tenant`, `ICurrentTenantService`, `ITenantManagementService` (socle, sans logique métier) |
| API | Minimal APIs versionnées (`/v1/api`), Swagger OAuth2 (PKCE) en Development/Localhost, compression, health check `/q/health/ready` |

Les services et le pipeline de présentation communs sont configurés via `Egma.Technical.Http` (`AddApiHost`, `AddPresentation`, `UsePresentation`) : chaque API fournit sa politique CORS, ses métadonnées OpenAPI, son nom Swagger et les options de sa page d'accueil. L'assembly fourni permet à `AddPresentation` de trouver la documentation XML et à `AddEndpoints` de découvrir les implémentations de `IEndpoint`.

## Démarrer en local

Prérequis : .NET SDK 10, Docker, et en local SQL Server, RabbitMQ et Keycloak (les ports de `appsettings.Localhost.json` correspondent à l'environnement EGMA : SQL `1435`, RabbitMQ `5673`, Keycloak `8084`).

1. Copier `src/Egma.Template.Api/appsettings.Localhost.secrets.example.json` en `appsettings.Localhost.secrets.json` (ignoré par git) et renseigner les secrets.
2. Lancer l'API (profil `Localhost`, http://localhost:5520) : les migrations s'appliquent automatiquement en `Development` et `Localhost`.
3. Swagger : http://localhost:5520/swagger. Dans Keycloak, ajouter `http://localhost:5520/*` et `https://localhost:7020/*` aux redirections et origines du client.

### VS Code

`.vscode` fournit les lancements `Localhost` (profil `http localhost`, Swagger ouvert automatiquement), `Development` et `Uat`, les tâches `build` / `publish` et `test with full coverage report` (rapport HTML dans `coverage/report`, via `dotnet tool restore`). Les outils EF pointent sur `src/Egma.Template.Infrastructure`.

### Migrations

```bash
# ASPNETCORE_ENVIRONMENT choisit la configuration utilisée par les outils EF (Localhost par défaut)
dotnet ef migrations add <Nom> --context AppDbContext \
  --project src/Egma.Template.Infrastructure --startup-project src/Egma.Template.Infrastructure \
  --output-dir Database/Migrations/App
```

En UAT/Prod, les migrations (y compris celles de `MassTransitDbContext`, qui créent le trigger d'archive) doivent être déployées avant l'application.

### Tests

```bash
dotnet test Egma.Template.slnx   # les tests d'intégration démarrent SQL Server via Testcontainers (Docker requis)
dotnet test tests/Egma.Technical.Tests --collect:"XPlat Code Coverage"   # tests techniques et rapport Cobertura, sans conteneurs
```

## Ajouter une fonctionnalité

1. **Domaine** : agrégat (`Entity<TId>`, `IAggregateRoot`), méthodes qui renvoient `ErrorOr`, événements de domaine.
2. **Application** : commandes/requêtes dans `Features/<Nom>`, validateurs, repository en abstraction ; les handlers ne commitent pas (le pipeline le fait).
3. **Événements sortants** : contrat dans `Contract/IntegrationEvents`, traduction dans `PublishIntegrationEventsOnDomainEvents`, type ajouté au registre de rejeu (`OutboxReplayMessageRegistry`).
4. **Infrastructure** : configuration EF, repository, migration.
5. **Api** : classe `IV1Endpoint` dans `Features/<Nom>` avec la policy adaptée.
6. **Tests** : domaine, handlers, et un test d'intégration si la persistance est en jeu.

## Configuration

| Clé | Rôle |
| --- | --- |
| `UseFake` | **Obligatoire.** `true` : services externes simulés ; `false` : clients réels (`ExternalServices:*:BaseUrl`) |
| `ConnectionStrings:Default` | SQL Server (données, outbox, Hangfire) |
| `Options:AppSchema` / `Options:MassTransitSchema` | Schémas SQL (doivent correspondre aux migrations) |
| `Messaging:RabbitMq` | Hôte, port, vhost, identifiants |
| `Messaging:ForceGcAfterConsume` | Diagnostic uniquement, `false` par défaut : force un GC complet et bloquant après chaque consommation, même en échec. Ne concerne pas le polling SQL de l'outbox et ne garantit pas une baisse de la mémoire résidente. Peut suspendre tout le processus et dégrader le débit ; laisser désactivé en production. |
| `Auth` | Keycloak : autorité, audience, client, rôles par policy |
| `Cors:AllowedOrigins` | Origines autorisées (aucune par défaut) |
| `OpenApi` | Version, titre, description, licence et nom du document dans Swagger UI |
| `WelcomePage` | Titre, nom du service et liens de la page d'accueil |
| `OpenTelemetry`, `Zipkin`, `Elasticsearch`, `Serilog` | Observabilité |

Les deux contextes EF partagent une connexion SQL par scope. Le conteneur la dispose en fin de scope ; avec le pooling SQL activé, la connexion physique peut être conservée pour réutilisation. La mémoire managée est récupérée par le GC et n'est pas nécessairement rendue immédiatement au système.

Le canal Elasticsearch du sink Serilog reste actif pendant la vie de l'application. À l'arrêt, Serilog ferme le sink et tente de vider ses buffers ; leur mémoire devient récupérable par le GC lorsqu'elle n'est plus référencée. Cela ne garantit ni la livraison des logs en cas d'échec ni une baisse immédiate de la mémoire résidente.

**Libération de la mémoire :** .NET n'offre pas de garantie de libération immédiate vers le système d'exploitation. `Log.CloseAndFlushAsync()` libère les ressources non-managées (connexions, canaux) ; la mémoire managée restante est rendue au GC, qui décide de son moment de libération. Forcer `GC.Collect()` à l'arrêt est contre-productif et masque les vrais problèmes. Vérifiez plutôt l'absence de fuite avec un profileur (aucune fuite n'est détectée depuis 5 heures dans ce projet).

`OpenApi:Version` modifie la version affichée dans le document ; son chemin reste `/swagger/v1/swagger.json`.

## Pistes d'amélioration volontairement laissées de côté

- Résilience HTTP des clients externes (`Microsoft.Extensions.Http.Resilience`) et propagation d'en-têtes.
- Pipeline CI (build, tests, analyse des paquets vulnérables).
- Saga MassTransit : non incluse ; voir `QuoteToBookStateMachine` dans Egma.Trading pour le pattern.
