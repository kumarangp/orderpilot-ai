#!/bin/bash
# One-shot database setup for Docker. Runs every "docker compose up", but each step skips
# itself when already done, so it is safe to run again.
set -euo pipefail

SQLCMD=/opt/mssql-tools18/bin/sqlcmd
CONN=(-S sqlserver -U sa -P "$MSSQL_SA_PASSWORD" -C -b)

echo "== Waiting for SQL Server =="
for i in $(seq 1 60); do
  if "$SQLCMD" "${CONN[@]}" -Q "SELECT 1" > /dev/null 2>&1; then break; fi
  sleep 3
done

echo "== 1. WideWorldImporters =="
"$SQLCMD" "${CONN[@]}" -i /scripts/docker/01_restore_linux.sql

echo "== 2. OrderPilot database =="
exists=$("$SQLCMD" "${CONN[@]}" -h -1 -W -Q "SET NOCOUNT ON; SELECT CASE WHEN DB_ID('OrderPilot') IS NULL THEN 0 ELSE 1 END")
if [ "$(echo "$exists" | tr -d '[:space:]')" = "0" ]; then
  "$SQLCMD" "${CONN[@]}" -i /scripts/shared/02_create_orderpilot_db.sql
else
  echo "OrderPilot already exists - skipping."
fi

echo "== 3. Logins =="
"$SQLCMD" "${CONN[@]}" -v READER_PASSWORD="$READER_PASSWORD" APP_PASSWORD="$APP_PASSWORD" -i /scripts/docker/03_logins_docker.sql

echo "== 4. Day 6: master data permissions + order effort columns =="
"$SQLCMD" "${CONN[@]}" -i /scripts/shared/04_day6_master_data.sql

echo "== 5. Day 8: order change tracking (rowversion) =="
"$SQLCMD" "${CONN[@]}" -i /scripts/shared/05_day8_order_updates.sql

echo "== 6. Day 9: AI evaluation tables =="
"$SQLCMD" "${CONN[@]}" -i /scripts/shared/06_day9_evaluation.sql

echo "== Database setup complete =="
