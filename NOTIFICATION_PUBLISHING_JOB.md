# Notification Publishing Job - Observability

## Overview

A Hangfire recurring job that publishes test notifications every 10 minutes to RabbitMQ **without consuming them**. This job is specifically designed for observability testing and monitoring message flows through the messaging system.

**Key Feature**: Messages are published but NOT consumed, allowing you to monitor:
- Message publication traces in Zipkin/OpenTelemetry
- RabbitMQ queue buildup
- MassTransit → RabbitMQ communication
- End-to-end message flow visualization

## Configuration

### Enable/Disable the Job

The job is controlled by the configuration setting `Messaging:EnableNotificationPublishing`.

**In `appsettings.Localhost.secrets.json`:**
```json
{
  "Messaging": {
    "EnableNotificationPublishing": true
  }
}
```

- `true` - Job runs every 10 minutes
- `false` - Job is removed from scheduler

### Schedule

- **Interval**: Every 10 minutes
- **TimeZone**: UTC
- **Job ID**: `notification-publishing-job`

## What the Job Does

Publishes **3 test notifications** in a single execution:

1. **Notification #1** → RabbitMQ (Internal)
2. **Notification #2** → RabbitMQ (Internal)
3. **Notification #3** → RabbitMQ (Internal)

Each notification:
- Has a unique `CorrelationId` (GUID)
- Is timestamped with creation time
- Destination: `NotificationDestination.Internal` (RabbitMQ)
- **NOT consumed** - remains in queue for observation

### Execution Logs

When the job runs, you'll see logs like:

```
Starting scheduled notification publishing job (RabbitMQ only)
Publishing notification #1 to RabbitMQ
Publishing notification #2 to RabbitMQ
Publishing notification #3 to RabbitMQ
Scheduled notification publishing completed successfully - 3 messages published to RabbitMQ
```

## Monitoring in Zipkin

### Trace Structure

Each job execution creates traces like:

```
Trace: NotificationPublishingJob.ExecuteAsync
├─ Span: MassTransit.Publish (service=Masstransit)
│  ├─ peer.service=RabbitMq ✓
│  ├─ messaging.system=RabbitMq
│  └─ messaging.transport=RabbitMQ
└─ [3x for each notification]
```

### Filter Published Notifications

**View all messages from the publishing job:**
1. Open Zipkin: http://localhost:9411
2. **Search** → Find traces
3. **Service Name** → Select `Masstransit`
4. **Tags** → Add: `peer.service=RabbitMq`
5. **Search**

You should see **~3 traces every 10 minutes**.

### View in Hangfire Dashboard

**At**: http://localhost:5000/hangfire

**Find the job:**
1. Navigate to **Recurring Jobs**
2. Find: `notification-publishing-job`
3. Status should show: **Enqueued** or **Succeeded**
4. Click to view execution history and logs

## Use Cases

### 1. Observability Testing
Verify that MassTransit → RabbitMQ traces appear correctly in Zipkin with all tags.

### 2. Message Flow Monitoring
Watch messages flow through RabbitMQ without side effects of consumption.

### 3. Performance Baselines
Establish baseline latencies for message publication.

### 4. Infrastructure Testing
Test RabbitMQ connectivity and queue management under steady load.

### 5. Learning Tool
See how messages move through the system without complicating consumption logic.

## RabbitMQ Queue Buildup

**Note**: Since messages are NOT consumed, they will accumulate in RabbitMQ queues:
- **Queue Name**: Likely matches notification consumer queue names
- **Growth Rate**: +3 messages every 10 minutes
- **Management**: Monitor via RabbitMQ Management UI (http://localhost:15672)

**To purge accumulated messages:**
1. Open RabbitMQ Management: http://localhost:15672
2. Go to **Queues**
3. Find notification-related queues
4. Click **Purge** to clear

## Code Location

**Job Implementation**: 
- [`NotificationPublishingJob.cs`](/src/Egma.Technical/Messaging/Jobs/NotificationPublishingJob.cs)
- Main method: `ExecuteAsync()`

**Job Registration & Scheduling**:
- [`NotificationPublishingJobExtensions.cs`](/src/Egma.Technical/Messaging/Jobs/NotificationPublishingJobExtensions.cs)
- Called from: [`RecurringJobsExtensions.cs`](/src/Egma.Template.Api/Extensions/RecurringJobsExtensions.cs)

**Configuration**:
- [`appsettings.Localhost.secrets.json`](/src/Egma.Template.Api/appsettings.Localhost.secrets.json)
- Key: `Messaging:EnableNotificationPublishing`

## Troubleshooting

### Job Not Running

1. **Check configuration** - Verify `EnableNotificationPublishing = true`
2. **Check Hangfire Dashboard** - Navigate to http://localhost:5000/hangfire → Recurring Jobs
3. **Check logs** - Search for "notification-publishing" in application logs
4. **Check MassTransit** - Ensure MassTransit is configured and RabbitMQ is reachable

### No Messages Appearing in Zipkin

1. Verify OpenTelemetry is exporting to Zipkin collector
2. Check network connectivity to Zipkin: `curl http://localhost:9411`
3. Verify MassTransit source is registered in `WebApplicationObservability.cs`
4. Check Zipkin UI for `Masstransit` service in services list

### RabbitMQ Queues Growing Too Large

1. Disable the job: Set `EnableNotificationPublishing = false`
2. Purge queues via RabbitMQ Management UI
3. Restart the application to clear Hangfire scheduler

### Job Throws Exception

Check Hangfire dashboard for error details:
1. Go to http://localhost:5000/hangfire
2. Click **Failed Jobs**
3. Find `notification-publishing-job`
4. View exception details and logs

## Comparison with Other Jobs

| Job | Frequency | Purpose | Consumes |
|-----|-----------|---------|----------|
| **NotificationPublishingJob** | 10 min | Publish only - observability | ❌ No |
| **NotificationDemoJob** | 10 min | Publish + consume | ✅ Yes |
| **MemoryCleanupJob** | 10 min | Force garbage collection | N/A |
| **PurgeDeletedItemsJob** | Daily | Archive old data | N/A |

## Performance Impact

- **Negligible** - Only publishes 3 small messages every 10 minutes
- **CPU**: < 1% spike during execution
- **Memory**: Temporary spike for notification creation
- **Network**: 3 small AMQP messages to RabbitMQ

## Related Documentation

- [MASSTRANSIT_RABBITMQ_OBSERVABILITY.md](../MASSTRANSIT_RABBITMQ_OBSERVABILITY.md) - Full observability setup
- [NOTIFICATION_DEMO_JOB.md](../NOTIFICATION_DEMO_JOB.md) - Demo job that consumes messages
- [NotificationPublisher.cs](/src/Egma.Technical/Messaging/Notifications/NotificationPublisher.cs) - Publishing implementation
