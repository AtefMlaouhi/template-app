#!/bin/bash

# Clean Hangfire database - Remove problematic NotificationDemoJob

echo "════════════════════════════════════════════════════════════════"
echo "  Hangfire Database Cleanup"
echo "════════════════════════════════════════════════════════════════"
echo ""
echo "This script will remove the problematic NotificationDemoJob"
echo "from the Hangfire database in SQL Server."
echo ""
echo "Options:"
echo "  1. Remove ONLY NotificationDemoJob (safe)"
echo "  2. Clear ALL Hangfire jobs (destructive)"
echo "  3. Exit"
echo ""
read -p "Choose option (1-3): " choice

case $choice in
  1)
    echo ""
    echo "Executing: Remove NotificationDemoJob only..."
    sqlcmd -S localhost,1435 \
      -U sa \
      -P 'Passw@ord!' \
      -d egma_template \
      -i HANGFIRE_CLEANUP_SPECIFIC.sql
    ;;
  2)
    echo ""
    read -p "⚠️  WARNING: This will delete ALL Hangfire jobs. Continue? (yes/no): " confirm
    if [ "$confirm" = "yes" ]; then
      echo "Executing: Clear all Hangfire jobs..."
      sqlcmd -S localhost,1435 \
        -U sa \
        -P 'Passw@ord!' \
        -d egma_template \
        -i HANGFIRE_CLEANUP.sql
    else
      echo "Operation cancelled."
    fi
    ;;
  3)
    echo "Exiting."
    ;;
  *)
    echo "Invalid option."
    ;;
esac

echo ""
echo "Done! Start the application to re-register jobs."
