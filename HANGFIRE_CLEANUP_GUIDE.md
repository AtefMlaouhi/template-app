# Hangfire Job Cleanup - NotificationDemoJob Fix

## Problem

**Error Message:**
```
Hangfire.Common.JobLoadException: Could not load the job 'Egma.Technical.Messaging.Notifications.NotificationDemoJob'
System.TypeLoadException: Could not resolve type 'Egma.Technical.Messaging.Notifications.NotificationDemoJob' 
in assembly 'Egma.Technical, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null'.
```

## Root Cause

An older version of the application registered a recurring job called `NotificationDemoJob` in the Hangfire database (SQL Server, schema `hangfire`).

When the application starts:
1. Hangfire tries to load all recurring jobs from the database
2. It attempts to instantiate `NotificationDemoJob` type
3. The type no longer exists (it was replaced by `NotificationPublishingJob`)
4. The deserialization fails and the application crashes

## Solution

The application now automatically cleans up obsolete jobs on startup via `RecurringJobsExtensions.cs`.

### Automatic Cleanup (Already Implemented)

**File:** `src/Egma.Template.Api/Extensions/RecurringJobsExtensions.cs`

```csharp
/// <summary>Remove obsolete jobs that may no longer exist or have been renamed.</summary>
private static void CleanupObsoleteJobs(IRecurringJobManager recurringJobManager)
{
    // Jobs that were removed or renamed
    var obsoleteJobIds = new[]
    {
        "notification-demo-job",
        "notification-demo",
        "NotificationDemoJob"
    };

    foreach (var jobId in obsoleteJobIds)
    {
        try
        {
            recurringJobManager.RemoveIfExists(jobId);
        }
        catch (Exception ex)
        {
            // Log but don't fail - job may not exist
            System.Diagnostics.Debug.WriteLine($"Could not remove job '{jobId}': {ex.Message}");
        }
    }
}
```

**When:**
- Automatically called at application startup in `UseRecurringJobs()`
- Runs before attempting to load any other jobs
- Safe: only removes jobs by ID, doesn't affect other jobs

## Manual Cleanup (If Needed)

### Option 1: Via Hangfire Dashboard

1. Access: http://localhost:5000/hangfire
2. Navigate to "Recurring Jobs" tab
3. Look for "notification-demo" or "NotificationDemoJob"
4. Click "Delete"
5. Restart the application

### Option 2: Via SQL Server

**Safe approach** - Remove only the problematic job:

```sql
USE egma_template;

DELETE FROM hangfire.[RecurringJob] 
WHERE [Id] LIKE '%NotificationDemo%' 
   OR [MethodName] LIKE '%NotificationDemo%';

DELETE FROM hangfire.JobParameter 
WHERE JobId IN (
    SELECT Id FROM hangfire.Job 
    WHERE InvocationData LIKE '%NotificationDemoJob%'
);

DELETE FROM hangfire.JobState 
WHERE JobId IN (
    SELECT Id FROM hangfire.Job 
    WHERE InvocationData LIKE '%NotificationDemoJob%'
);

DELETE FROM hangfire.Job 
WHERE InvocationData LIKE '%NotificationDemoJob%';
```

**Files provided:**
- `HANGFIRE_CLEANUP_SPECIFIC.sql` - Remove only problematic jobs (RECOMMENDED)
- `HANGFIRE_CLEANUP.sql` - Remove ALL Hangfire jobs (destructive)

### Option 3: Clear All Hangfire State

If the problem persists, completely clear Hangfire:

```sql
USE egma_template;

DELETE FROM hangfire.[RecurringJob];
DELETE FROM hangfire.JobParameter;
DELETE FROM hangfire.JobState;
DELETE FROM hangfire.Job;
DELETE FROM hangfire.JobQueue;
DELETE FROM hangfire.Counter;
DELETE FROM hangfire.Hash;
DELETE FROM hangfire.[Set];
DELETE FROM hangfire.List;
```

Then restart the application - all jobs will be re-registered.

## Prevention

To prevent similar issues in the future:

1. **Always clean up obsolete jobs** when removing job types
2. **Test job removal** in development before deploying
3. **Document job IDs** that are being removed
4. **Use RemoveIfExists()** when transitioning between jobs:
   ```csharp
   recurringJobManager.RemoveIfExists("old-job-id");
   recurringJobManager.AddOrUpdate<NewJob>("new-job-id", ...);
   ```

## Current Job Configuration

**Active Jobs:**
- `PurgeDeletedItemsJob` - Daily at 2 AM
- `memory-cleanup` - Every 10 minutes
- `notification-publishing-job` - Every 10 minutes (if enabled)

**Removed/Obsolete Jobs** (auto-cleaned):
- `notification-demo-job`
- `notification-demo`
- `NotificationDemoJob`

## Verification

After cleanup, the application should start without errors and show:

```
[INF] Hangfire Server started successfully
[INF] Recurring jobs registered:
  - PurgeDeletedItemsJob
  - memory-cleanup
  - notification-publishing-job (if enabled)
```

## Related Documentation

- [Hangfire Dashboard](http://localhost:5000/hangfire)
- [Notification Publishing Job](./NOTIFICATION_PUBLISHING_JOB.md)
- [RabbitMQ Zipkin Spans](./RABBITMQ_ZIPKIN_SPANS.md)
