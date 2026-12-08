-- Remove only the problematic NotificationDemoJob without deleting all jobs
-- This is safer than deleting everything

USE egma_template;

-- Remove the problematic recurring job by ID
-- The job ID format for recurring jobs is typically the class name or a custom ID
-- Looking for NotificationDemoJob

DELETE FROM hangfire.[RecurringJob] 
WHERE [Id] LIKE '%NotificationDemo%' 
   OR [MethodName] LIKE '%NotificationDemo%';

-- Also clean up any orphaned job data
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

PRINT 'NotificationDemoJob removed from Hangfire database.';
PRINT 'Other jobs remain intact.';
PRINT 'Application will register NotificationPublishingJob on next startup.';
