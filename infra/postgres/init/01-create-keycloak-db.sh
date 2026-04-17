#!/usr/bin/env bash
# ============================================================
# Cria banco e usuário dedicados para o Keycloak no mesmo
# cluster Postgres. Executado uma única vez no bootstrap do
# volume (diretório docker-entrypoint-initdb.d).
#
# Separação lógica (não de cluster):
#   - docmind : dados da aplicação
#   - keycloak : metadados de autenticação
# ============================================================
set -euo pipefail

: "${KC_DB_USER:?KC_DB_USER must be set}"
: "${KC_DB_PASSWORD:?KC_DB_PASSWORD must be set}"

psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" <<EOSQL
  CREATE USER ${KC_DB_USER} WITH ENCRYPTED PASSWORD '${KC_DB_PASSWORD}';
  CREATE DATABASE keycloak OWNER ${KC_DB_USER};
  REVOKE ALL ON DATABASE keycloak FROM PUBLIC;
EOSQL

echo "[init] Keycloak database provisioned."
