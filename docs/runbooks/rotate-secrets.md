# Runbook — Rotação de Segredos

**Quando usar:** suspeita de vazamento, rotação periódica agendada, after-hires/after-leavers.
**Tempo estimado:** 30-60 minutos (downtime parcial esperado).

## Pré-requisitos

- Acesso ao host Docker com `make`
- `openssl` disponível (`brew install openssl`)
- Stack em execução (`make ps` mostra todos healthy)
- Janela de manutenção comunicada — API e Worker ficam indisponíveis durante os reinícios

## Segredos em escopo

| Segredo                   | Fonte                            | Consumidor                              |
| ------------------------- | -------------------------------- | --------------------------------------- |
| `POSTGRES_PASSWORD`       | `.env`                           | `postgres`, `api`, `worker`, `keycloak` |
| `KC_DB_PASSWORD`          | `.env`                           | `postgres`, `keycloak`                  |
| `MINIO_ROOT_PASSWORD`     | `.env`                           | `minio`, `api`, `worker`                |
| `RABBITMQ_DEFAULT_PASS`   | `.env`                           | `rabbitmq`, `api`, `worker`             |
| `QDRANT_API_KEY`          | `.env`                           | `qdrant`, `worker`                      |
| `NEO4J_AUTH`              | `.env` (formato `neo4j/<senha>`) | `neo4j`, `api`, `worker`                |
| `KEYCLOAK_ADMIN_PASSWORD` | `.env`                           | `keycloak`                              |
| `GRAFANA_ADMIN_PASSWORD`  | `.env`                           | `grafana`                               |

## Rotação completa

### 1. Gere novas senhas

```
openssl rand -base64 32
```

Rode por cima para cada variável. Documente em gerenciador de senhas antes
de editar o `.env` — senhas antigas são perdidas.

### 2. Edite `.env`

Substitua **todas** as linhas acima. `.env.example` não muda.

### 3. Reinicie serviços que leem do `.env`

Todos os containers consomem as vars via env. Como **senhas armazenadas em
volumes persistem**, o Postgres e o Keycloak não aceitarão login com a
nova senha até que sejam atualizados internamente também:

```
make down
# ⚠ Para Postgres e Keycloak, é necessário atualizar via SQL/CLI com
# a senha antiga ANTES de derrubar, OU recriar volumes (perde dados).
```

Procedimento com ALTER USER (sem perda):

```
# Antes de derrubar, com senha antiga ainda válida:
docker compose exec postgres psql -U docmind -d docmind \
  -c "ALTER USER docmind WITH PASSWORD '<nova-senha>';"
docker compose exec postgres psql -U docmind -d keycloak \
  -c "ALTER USER keycloak WITH PASSWORD '<nova-kc-db-senha>';"

# MinIO: use mc alias para rotacionar
docker compose exec minio mc alias set docmind \
  http://localhost:9000 docmind-admin <senha-antiga>
docker compose exec minio mc admin user password docmind \
  docmind-admin <nova-senha>

# RabbitMQ:
docker compose exec rabbitmq rabbitmqctl change_password \
  docmind <nova-senha>

# Neo4j:
docker compose exec neo4j cypher-shell -u neo4j -p <senha-antiga> \
  "ALTER CURRENT USER SET PASSWORD FROM '<senha-antiga>' TO '<nova-senha>';"

# Qdrant: API key está no startup — precisa reiniciar com nova var
# Keycloak admin: via admin UI ou kcadm.sh
```

### 4. Aplica `.env` novo

```
make down
make up
make wait-healthy
```

### 5. Valida

```
make health
# Todos devem estar healthy
```

Teste login no Keycloak admin, Grafana, MinIO Console e RabbitMQ Mgmt com
as novas senhas.

## Validação

- ✅ `make wait-healthy` retorna sem timeout
- ✅ `POST /api/v1/documents` com JWT válido continua 202
- ✅ Grafana mostra métricas chegando (via OTel Collector)
- ✅ Audit log do Keycloak registra a sessão de admin que executou a rotação

## Rollback

A melhor proteção contra falha é registrar as novas senhas antes de tudo.
Se um serviço não subir após a rotação:

1. Verifique logs: `docker compose logs <servico> | tail -50`
2. Se for falha de autenticação, reverta no `.env` para a senha anterior
   (se ainda guardada) e rode `docker compose restart <servico>`
3. Como último recurso, `make reset` apaga volumes e reinicia do zero —
   **perde dados de dev**, mas restaura o ambiente

## Frequência recomendada

- **Trimestralmente** em desenvolvimento
- **Mensalmente** em produção
- **Imediatamente** se houver suspeita de vazamento — use também
  `make scan-secrets` para confirmar que nada vazou no git
