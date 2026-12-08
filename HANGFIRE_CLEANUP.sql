-- Clean up invalid Hangfire jobs that cannot be deserialized
-- This script removes all recurring jobs and job state data to allow fresh job registration

-- WARNING: This will delete ALL Hangfire jobs. Only run if you want to clear all scheduled jobs.

USE egma_template;

-- Delete all recurring jobs
DELETE FROM hangfire.[RecurringJob];

-- Delete all job state data
DELETE FROM hangfire.JobParameter;
DELETE FROM hangfire.JobState;
DELETE FROM hangfire.Job;

-- Delete all queue data
DELETE FROM hangfire.JobQueue;

-- Delete all counters
DELETE FROM hangfire.Counter;

-- Delete all hashes
DELETE FROM hangfire.Hash;

-- Delete all sets
DELETE FROM hangfire.[Set];

-- Delete all lists
DELETE FROM hangfire.List;

PRINT 'Hangfire database cleaned successfully!';
PRINT 'All recurring jobs have been deleted.';
PRINT 'The application will re-register jobs on next startup.';
