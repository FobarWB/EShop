#!/bin/bash
# Creates the application role of each database (#86): data rights only. The owner (01-create-service-databases.sh)
# keeps DDL and is used by the migrator alone, so a service cannot create, alter or drop the tables of its database.
# Runs once, when the data volume is empty. On a volume created before #86, run it by hand once:
#   docker compose exec postgres bash /docker-entrypoint-initdb.d/03-create-app-roles.sh
set -euo pipefail

# Database, owner role and schema share the name (#77, #78); the application role is <name>_app.
create_app_role() {
    psql -v ON_ERROR_STOP=1 -v name="$1" -v app="$1_app" -v password="$2" --username "${POSTGRES_USER:-postgres}" --dbname "$1" <<'SQL'
CREATE ROLE :"app" LOGIN PASSWORD :'password';
-- PUBLIC keeps nothing on the database: no CONNECT (#78) and no TEMP, so the application role creates no object at
-- all, not even a temporary table. The owner keeps its rights.
REVOKE ALL ON DATABASE :"name" FROM PUBLIC;
GRANT CONNECT ON DATABASE :"name" TO :"app";
-- Default privileges of this database: whatever the owner's migrations create later (the schema, its tables and
-- sequences) is granted to the application role at creation. Identity columns need no sequence right; USAGE covers
-- an explicit sequence.
ALTER DEFAULT PRIVILEGES FOR ROLE :"name" GRANT USAGE ON SCHEMAS TO :"app";
ALTER DEFAULT PRIVILEGES FOR ROLE :"name" GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO :"app";
ALTER DEFAULT PRIVILEGES FOR ROLE :"name" GRANT USAGE ON SEQUENCES TO :"app";
-- Default privileges do not reach existing objects: on a volume created before #86 the schema is already there.
SELECT EXISTS (SELECT FROM pg_namespace WHERE nspname = :'name') AS schema_exists \gset
\if :schema_exists
GRANT USAGE ON SCHEMA :"name" TO :"app";
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA :"name" TO :"app";
GRANT USAGE ON ALL SEQUENCES IN SCHEMA :"name" TO :"app";
\endif
SQL
}

create_app_role catalog "$CATALOG_APP_DB_PASSWORD"
create_app_role cart "$CART_APP_DB_PASSWORD"
create_app_role ordering "$ORDERING_APP_DB_PASSWORD"
create_app_role customer "$CUSTOMER_APP_DB_PASSWORD"
create_app_role notification "$NOTIFICATION_APP_DB_PASSWORD"
