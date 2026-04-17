# Runbook — Backup e Restauração de Volumes

**Quando usar:** snapshot diário agendado, antes de upgrade, após incidente.
**Tempo estimado:** 5-15 minutos por volume (depende do tamanho).

## Pré-requisitos

- Stack em execução (ou parada; idealmente parada para consistência)
- `./backups/` disponível com espaço suficiente
- Acesso ao host Docker

## Estratégia

Usamos **volume sidecar** com `alpine` para copiar dados de/para volumes nomeados.
Isto evita dependência das imagens específicas de cada serviço.

**Recomendação:** rodar com a stack **parada** (`make down`) para snapshot consistente,
especialmente em Postgres e Neo4j. Para Postgres ao vivo, use `pg_dump` em vez desta abordagem.

## Backup Completo

```
make down                           # opcional, recomendado
mkdir -p backups/$(date +%Y-%m-%d)
```

```bash
for vol in docmind_postgres_data \
           docmind_minio_data \
           docmind_rabbitmq_data \
           docmind_qdrant_data \
           docmind_neo4j_data \
           docmind_ollama_data; do
  echo "backing up $vol..."
  docker run --rm \
    -v "$vol:/data:ro" \
    -v "$(pwd)/backups/$(date +%Y-%m-%d):/backup" \
    alpine:3 \
    tar czf "/backup/$vol.tar.gz" -C /data .
done
```

## Backup Postgres (hot, com stack rodando)

Preferível para dados críticos com a stack ativa:

```
docker compose exec -T postgres pg_dumpall -U docmind \
  | gzip > "backups/postgres-$(date +%Y-%m-%dT%H-%M).sql.gz"
```

## Restauração

> ⚠️ Restauração sobrescreve volumes existentes. Confirme com stack **parada**.

```
make down
```

Para cada volume:

```bash
VOL=docmind_postgres_data
SRC=backups/2026-04-16/$VOL.tar.gz

# Limpa volume alvo
docker volume rm "$VOL" || true
docker volume create "$VOL"

docker run --rm \
  -v "$VOL:/data" \
  -v "$(pwd)/$SRC:/backup.tar.gz:ro" \
  alpine:3 \
  sh -c "cd /data && tar xzf /backup.tar.gz"
```

Suba a stack:

```
make up
make wait-healthy
```

## Validação

| Volume        | Como confirmar                                                                                                         |
| ------------- | ---------------------------------------------------------------------------------------------------------------------- |
| postgres_data | `make health` mostra postgres healthy; `docker compose exec postgres psql -U docmind -c '\dt'` lista tabelas esperadas |
| minio_data    | Console http://localhost:9001 mostra buckets e objetos                                                                 |
| neo4j_data    | Browser http://localhost:7474 — query `MATCH (n) RETURN count(n)`                                                      |
| qdrant_data   | `curl -H "api-key: $KEY" http://localhost:6333/collections` lista coleções                                             |
| rabbitmq_data | Mgmt http://localhost:15672 — definitions, filas, usuários presentes                                                   |
| ollama_data   | `docker compose exec ollama ollama list` lista modelos                                                                 |

## Agendamento (cron do host)

Exemplo de backup diário às 03:00:

```
0 3 * * * cd /path/to/docmind && /usr/local/bin/backup-docmind.sh >> /var/log/docmind-backup.log 2>&1
```

Onde `backup-docmind.sh` encapsula o loop de backup acima.

## Retenção

- **Diário:** últimos 7 dias
- **Semanal:** últimas 4 semanas
- **Mensal:** últimos 12 meses

Implementação da retenção fica a critério do operador (ex.: `logrotate`, `find -mtime`).
