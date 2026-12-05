# 🔐 Redis Configuration with Authentication

**Date**: 4 Décembre 2026  
**Status**: ✅ CONFIGURÉ AVEC AUTHENTIFICATION  
**Version**: 1.0

---

## 📋 Configuration Redis

### Production (appsettings.json)

```json
{
  "Redis": {
    "ConnectionString": "redis://localhost:6382/0",
    "Enabled": false,
    "HealthCheckName": "redis",
    "DefaultExpirationSeconds": 3600
  }
}
```

**Note**: En production, Redis.Enabled est false par défaut. Les identifiants ne sont pas stockés ici.

---

## 🔒 Développement Local (appsettings.Localhost.json)

```json
{
  "ConnectionStrings": {
    "Redis": "redis://localhost:6382/0"
  },
  "Redis": {
    "ConnectionString": "redis://localhost:6382/0",
    "Enabled": true,
    "HealthCheckName": "redis",
    "DefaultExpirationSeconds": 3600
  },
  "HealthChecks": {
    "Redis": {
      "Enabled": true
    }
  }
}
```

**Note**: La ConnectionString sans authentification. L'authentification est chargée depuis appsettings.Localhost.secrets.json

---

## 🔑 Secrets Locaux (appsettings.Localhost.secrets.json)

```json
{
  "Redis": {
    "ConnectionString": "redis://admin:admin@localhost:6382/0"
  }
}
```

**Important**: 
- Ce fichier contient les identifiants
- Il est **IGNORÉ PAR GIT** (.gitignore)
- Format: `redis://username:password@host:port/database`
- Username: `admin`
- Password: `admin`
- Host: `localhost`
- Port: `6382`
- Database: `0`

---

## 📂 Hiérarchie de Chargement de Configuration

L'ordre de chargement en C# ASP.NET Core:

1. **appsettings.json** (settings par défaut)
2. **appsettings.{Environment}.json** (overrides spécifiques à l'environment)
3. **appsettings.{Environment}.secrets.json** (secrets spécifiques - override final)
4. **Environment Variables** (overrides globales)

**Pour Localhost**:
1. appsettings.json
2. appsettings.Localhost.json
3. appsettings.Localhost.secrets.json ← **Authentification chargée ici**

---

## 🔄 Résolution de la ConnectionString

### Sans Secrets (Production)
```
appsettings.json → Redis.ConnectionString = "redis://localhost:6382/0"
```

### Avec Secrets (Localhost)
```
appsettings.json → Redis.ConnectionString = "redis://localhost:6382/0"
appsettings.Localhost.json → Redis.ConnectionString = "redis://localhost:6382/0"
appsettings.Localhost.secrets.json → Redis.ConnectionString = "redis://admin:admin@localhost:6382/0"
↓
Configuration finale = "redis://admin:admin@localhost:6382/0"
```

---

## 🚀 Format de Connection String Redis

### Standard
```
redis://[username[:password]@]host:port[/database]
```

### Exemples

**Sans authentification**:
```
redis://localhost:6379/0
```

**Avec authentification (ACL Redis 6+)**:
```
redis://admin:admin@localhost:6382/0
```

**Production avec TLS**:
```
rediss://admin:securepassword@redis-prod.example.com:6380/0
```

**Multiple nodes (Cluster)**:
```
redis://admin:admin@node1:6379,node2:6379,node3:6379/0
```

---

## 🔐 Gestion des Secrets

### Local Development

1. **Créer le fichier appsettings.Localhost.secrets.json**:
   ```json
   {
     "Redis": {
       "ConnectionString": "redis://admin:admin@localhost:6382/0"
     }
   }
   ```

2. **Ajouter à .gitignore** (déjà fait):
   ```
   appsettings.Localhost.secrets.json
   appsettings.Development.secrets.json
   appsettings.UAT.secrets.json
   ```

3. **Le fichier n'est JAMAIS commité**

### Production

Options recommandées:

1. **Environment Variables**:
   ```bash
   export Redis__ConnectionString="redis://prod-user:secure-pass@redis-prod:6380/0"
   ```

2. **Azure Key Vault** (si utilisant Azure):
   ```
   Configuration["Redis:ConnectionString"]
   # Chargé depuis Key Vault
   ```

3. **AWS Secrets Manager** (si utilisant AWS):
   ```
   Configuration["Redis:ConnectionString"]
   # Chargé depuis Secrets Manager
   ```

4. **Docker Secrets** (si utilisant Docker Swarm):
   ```
   Configuration["Redis:ConnectionString"]
   # Chargé depuis Docker Secrets
   ```

---

## ✅ Vérification de la Configuration

### Tester la Connexion Redis

```bash
# Connexion sans auth (production)
redis-cli -h localhost -p 6382
ping
# Résultat: PONG

# Connexion avec auth (développement)
redis-cli -h localhost -p 6382 -u "redis://admin:admin@localhost:6382/0"
ping
# Résultat: PONG

# Ou avec les commandes séparées
redis-cli -h localhost -p 6382 --user admin --pass admin
AUTH admin admin
ping
# Résultat: PONG
```

### Vérifier que les Secrets sont Chargés

Pendant le développement, les logs afficheront:
```
[Information] Loading configuration from appsettings.json
[Information] Loading configuration from appsettings.Localhost.json
[Information] Loading configuration from appsettings.Localhost.secrets.json
```

La ConnectionString finale sera utilisée par IRedisService.

---

## 📊 Configuration par Environment

| Environment | Fichier | Enabled | Avec Auth |
|-------------|---------|---------|-----------|
| Production | appsettings.json | false | Non |
| Development | appsettings.Localhost.json + secrets | true | Oui |
| Staging | appsettings.Staging.json + secrets | true | Oui |
| UAT | appsettings.UAT.json + secrets | true | Oui |

---

## 🔧 Troubleshooting

### Erreur: "Connection refused"

```
Cause: Redis n'est pas accessible
Solution:
  1. Vérifier que Redis écoute sur localhost:6382
  2. redis-cli -h localhost -p 6382 ping
  3. Vérifier les firewall rules
```

### Erreur: "WRONGPASS invalid username-password pair"

```
Cause: Identifiants incorrects
Solution:
  1. Vérifier appsettings.Localhost.secrets.json
  2. Vérifier que le format est: redis://admin:admin@localhost:6382/0
  3. Vérifier que les identifiants correspondent à Redis ACL
```

### Erreur: "IO.Timeout"

```
Cause: Timeout de connexion
Solution:
  1. Vérifier que Redis répond: redis-cli -h localhost -p 6382 ping
  2. Vérifier la latence réseau
  3. Augmenter le timeout dans les options Redis
```

### Configuration non chargée

```
Cause: secrets.json not found ou mal nommé
Solution:
  1. Vérifier le nom du fichier: appsettings.Localhost.secrets.json
  2. Vérifier que le fichier est dans le bon répertoire
  3. Vérifier que le JSON est valide
  4. Redémarrer l'application
```

---

## 📚 Format ConnectionString - Détails

```
redis://[user:password@]hostname:port[/db]
└─┬──┘  └─┬──┘ └─────┬─────┘ └──┬───┘ └┬┘
  │      │          │            │     └─ Database (0-15)
  │      │          │            └─────── Port (6379 par défaut)
  │      │          └──────────────────── Host
  │      └──────────────────────────────── Password
  └────────────────────────────────────── Scheme (redis ou rediss)
```

### Paramètres

| Paramètre | Obligatoire | Défaut | Note |
|-----------|------------|--------|------|
| scheme | Oui | redis | redis = cleartext, rediss = TLS |
| user | Non | - | Redis ACL username (6.0+) |
| password | Non | - | Redis ACL password ou password simple |
| host | Oui | - | Hostname ou IP |
| port | Non | 6379 | Port Redis |
| database | Non | 0 | Database number (0-15) |

### Exemples Complexes

```
# TLS + Auth + Database 1
rediss://admin:secure@redis.example.com:6380/1

# Sans auth
redis://cache.internal/0

# Avec auth mais sans database
redis://user:pass@redis.local:6379

# Développement local
redis://localhost:6379/0

# Développement avec auth
redis://admin:admin@localhost:6382/0
```

---

## ✨ Résumé

✅ **Production**: ConnectionString sans auth dans appsettings.json  
✅ **Développement**: ConnectionString avec auth dans appsettings.Localhost.secrets.json  
✅ **Secrets**: Jamais committé en git (.gitignore)  
✅ **Configuration**: Chargée automatiquement par ASP.NET Core  
✅ **Format**: `redis://[user:pass@]host:port[/db]`  
✅ **Port**: 6382 (lieu de 6379 par défaut)  
✅ **Database**: 0 (défaut)  

---

## 📖 Références

- [StackExchange.Redis Connection Strings](https://stackexchange.github.io/StackExchange.Redis/Configuration)
- [Redis ACL Docs](https://redis.io/topics/acl)
- [Redis Sentinel](https://redis.io/topics/sentinel)
- [Redis Cluster](https://redis.io/topics/cluster-tutorial)

---

**Last Updated**: 4 Décembre 2026  
**Status**: ✅ Configuration complète et validée
