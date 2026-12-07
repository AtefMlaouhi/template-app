# 🔐 Redis Configuration with Authentication

**Date**: December 4, 2026  
**Status**: ✅ CONFIGURED WITH AUTHENTICATION  
**Version**: 1.0

---

## 📋 Redis Configuration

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

**Note**: In production, Redis.Enabled is false by default. Credentials are not stored here.

---

## 🔒 Local Development (appsettings.Localhost.json)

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

**Note**: ConnectionString without authentication. Authentication is loaded from appsettings.Localhost.secrets.json

---

## 🔑 Local Secrets (appsettings.Localhost.secrets.json)

```json
{
  "Redis": {
    "ConnectionString": "redis://admin:admin@localhost:6382/0"
  }
}
```

**Important**: 
- This file contains credentials
- It is **GIT-IGNORED** (.gitignore)
- Format: `redis://username:password@host:port/database`
- Username: `admin`
- Password: `admin`
- Host: `localhost`
- Port: `6382`
- Database: `0`

---

## 📂 Configuration Loading Hierarchy

Configuration loading order in C# ASP.NET Core:

1. **appsettings.json** (default settings)
2. **appsettings.{Environment}.json** (environment-specific overrides)
3. **appsettings.{Environment}.secrets.json** (environment-specific secrets - final override)
4. **Environment Variables** (global overrides)

**For Localhost**:
1. appsettings.json
2. appsettings.Localhost.json
3. appsettings.Localhost.secrets.json ← **Authentication loaded here**

---

## 🔄 ConnectionString Resolution

### Without Secrets (Production)
```
appsettings.json → Redis.ConnectionString = "redis://localhost:6382/0"
```

### With Secrets (Localhost)
```
appsettings.json → Redis.ConnectionString = "redis://localhost:6382/0"
appsettings.Localhost.json → Redis.ConnectionString = "redis://localhost:6382/0"
appsettings.Localhost.secrets.json → Redis.ConnectionString = "redis://admin:admin@localhost:6382/0"
↓
Final configuration = "redis://admin:admin@localhost:6382/0"
```

---

## 🚀 Redis Connection String Format

### Standard
```
redis://[username[:password]@]host:port[/database]
```

### Examples

**Without authentication**:
```
redis://localhost:6379/0
```

**With authentication (Redis 6+ ACL)**:
```
redis://admin:admin@localhost:6382/0
```

**Production with TLS**:
```
rediss://admin:securepassword@redis-prod.example.com:6380/0
```

**Multiple nodes (Cluster)**:
```
redis://admin:admin@node1:6379,node2:6379,node3:6379/0
```

---

## 🔐 Secrets Management

### Local Development

1. **Create appsettings.Localhost.secrets.json**:
   ```json
   {
     "Redis": {
       "ConnectionString": "redis://admin:admin@localhost:6382/0"
     }
   }
   ```

2. **Add to .gitignore** (already done):
   ```
   appsettings.Localhost.secrets.json
   appsettings.Development.secrets.json
   appsettings.UAT.secrets.json
   ```

3. **File is NEVER committed**

### Production

Recommended options:

1. **Environment Variables**:
   ```bash
   export Redis__ConnectionString="redis://prod-user:secure-pass@redis-prod:6380/0"
   ```

2. **Azure Key Vault** (if using Azure):
   ```
   Configuration["Redis:ConnectionString"]
   # Loaded from Key Vault
   ```

3. **AWS Secrets Manager** (if using AWS):
   ```
   Configuration["Redis:ConnectionString"]
   # Loaded from Secrets Manager
   ```

4. **Docker Secrets** (if using Docker Swarm):
   ```
   Configuration["Redis:ConnectionString"]
   # Loaded from Docker Secrets
   ```

---

## ✅ Configuration Verification

### Test Redis Connection

```bash
# Connection without auth (production)
redis-cli -h localhost -p 6382
ping
# Result: PONG

# Connection with auth (development)
redis-cli -h localhost -p 6382 -u "redis://admin:admin@localhost:6382/0"
ping
# Result: PONG

# Or with separate commands
redis-cli -h localhost -p 6382 --user admin --pass admin
AUTH admin admin
ping
# Result: PONG
```

### Verify Secrets are Loaded

During development, logs will show:
```
[Information] Loading configuration from appsettings.json
[Information] Loading configuration from appsettings.Localhost.json
[Information] Loading configuration from appsettings.Localhost.secrets.json
```

The final ConnectionString will be used by IRedisService.

---

## 📊 Configuration by Environment

| Environment | File | Enabled | With Auth |
|-------------|------|---------|-----------|
| Production | appsettings.json | false | No |
| Development | appsettings.Localhost.json + secrets | true | Yes |
| Staging | appsettings.Staging.json + secrets | true | Yes |
| UAT | appsettings.UAT.json + secrets | true | Yes |

---

## 🔧 Troubleshooting

### Error: "Connection refused"

```
Cause: Redis is not accessible
Solution:
  1. Verify Redis is listening on localhost:6382
  2. redis-cli -h localhost -p 6382 ping
  3. Check firewall rules
```

### Error: "WRONGPASS invalid username-password pair"

```
Cause: Incorrect credentials
Solution:
  1. Verify appsettings.Localhost.secrets.json
  2. Verify format is: redis://admin:admin@localhost:6382/0
  3. Verify credentials match Redis ACL
```

### Error: "IO.Timeout"

```
Cause: Connection timeout
Solution:
  1. Verify Redis responds: redis-cli -h localhost -p 6382 ping
  2. Check network latency
  3. Increase timeout in Redis options
```

### Configuration not loaded

```
Cause: secrets.json not found or misnamed
Solution:
  1. Verify filename: appsettings.Localhost.secrets.json
  2. Verify file is in correct directory
  3. Verify JSON is valid
  4. Restart application
```

---

## 📚 ConnectionString Format - Details

```
redis://[user:password@]hostname:port[/db]
└─┬──┘  └─┬──┘ └─────┬─────┘ └──┬───┘ └┬┘
  │      │          │            │     └─ Database (0-15)
  │      │          │            └─────── Port (6379 by default)
  │      │          └──────────────────── Host
  │      └──────────────────────────────── Password
  └────────────────────────────────────── Scheme (redis or rediss)
```

### Parameters

| Parameter | Required | Default | Note |
|-----------|----------|---------|------|
| scheme | Yes | redis | redis = cleartext, rediss = TLS |
| user | No | - | Redis ACL username (6.0+) |
| password | No | - | Redis ACL password or simple password |
| host | Yes | - | Hostname or IP |
| port | No | 6379 | Redis port |
| database | No | 0 | Database number (0-15) |

### Complex Examples

```
# TLS + Auth + Database 1
rediss://admin:secure@redis.example.com:6380/1

# Without auth
redis://cache.internal/0

# With auth but no database
redis://user:pass@redis.local:6379

# Local development
redis://localhost:6379/0

# Local development with auth
redis://admin:admin@localhost:6382/0
```

---

## ✨ Summary

✅ **Production**: ConnectionString without auth in appsettings.json  
✅ **Development**: ConnectionString with auth in appsettings.Localhost.secrets.json  
✅ **Secrets**: Never committed to git (.gitignore)  
✅ **Configuration**: Automatically loaded by ASP.NET Core  
✅ **Format**: `redis://[user:pass@]host:port[/db]`  
✅ **Port**: 6382 (instead of default 6379)  
✅ **Database**: 0 (default)  

---

## 📖 References

- [StackExchange.Redis Connection Strings](https://stackexchange.github.io/StackExchange.Redis/Configuration)
- [Redis ACL Docs](https://redis.io/topics/acl)
- [Redis Sentinel](https://redis.io/topics/sentinel)
- [Redis Cluster](https://redis.io/topics/cluster-tutorial)

---

**Last Updated**: December 4, 2026  
**Status**: ✅ Configuration complete and validated
