# Runbook — Bootstrap da Stack em Máquina Nova

**Quando usar:** primeira vez subindo o DocMind em uma máquina (dev ou server).
**Tempo estimado:** 15-30 minutos (depende do download de imagens e modelos Ollama).

## Pré-requisitos

- macOS, Linux ou WSL2
- Docker Desktop ou Docker Engine + Compose v2
- Homebrew (macOS) ou gerenciador equivalente
- 16GB RAM livres, 30GB de disco livre
- GPU NVIDIA (opcional — Ollama usa CPU como fallback)

## 1. Instalar toolchain

```
brew install git node dotnet trufflehog make
```

Versões esperadas:

- Node 20+
- .NET SDK 9+
- TruffleHog 3.90+

## 2. Clonar e entrar no repositório

```
git clone <repo-url> docmind
cd docmind
```

## 3. Instalar hooks e validar dependências

```
make setup
```

Isto executa `make doctor` (checa tools) + `npm install` + `husky install`.

## 4. Configurar variáveis de ambiente

```
cp .env.example .env
```

Edite o `.env` e troque **todos** os valores `change-me-*` por senhas/keys fortes:

- `POSTGRES_PASSWORD`
- `MINIO_ROOT_PASSWORD`
- `RABBITMQ_DEFAULT_PASS`
- `QDRANT_API_KEY`
- `NEO4J_AUTH` (formato `neo4j/SUA_SENHA`)
- `KEYCLOAK_ADMIN_PASSWORD`
- `KC_DB_PASSWORD`

> Gere senhas com `openssl rand -base64 32`.

## 5. Subir a stack

```
make up
make wait-healthy
```

`wait-healthy` bloqueia até que todos os containers reportem `healthy`
(timeout de 3min). Se algum não ficar saudável, veja logs:

```
make logs
# ou específico:
docker compose logs -f postgres
```

## 6. Baixar modelos de IA

```
make pull-models
```

Isto baixa:

- `bge-m3` (~2.2GB) — embeddings
- `gemma3` (~3-8GB, conforme variante) — classificação e RAG

Primeira execução demora. Subsequentes são instantâneas (modelos em volume persistente).

## Validação

| Serviço       | Teste                 | URL/Comando                                          |
| ------------- | --------------------- | ---------------------------------------------------- |
| PostgreSQL    | `pg_isready`          | `docker compose exec postgres pg_isready -U docmind` |
| MinIO Console | UI carrega            | http://localhost:9001                                |
| RabbitMQ Mgmt | UI carrega            | http://localhost:15672                               |
| Qdrant        | `/healthz` retorna OK | `curl http://localhost:6333/healthz`                 |
| Neo4j Browser | UI carrega            | http://localhost:7474                                |
| Keycloak      | tela de login         | http://localhost:8080                                |
| Ollama        | `ollama list`         | `docker compose exec ollama ollama list`             |

Todos verdes? Stack pronta. Próxima fase (FASE 2) configura o realm Keycloak.

## Rollback

Derrubar a stack e **apagar todos os dados**:

```
make reset
```

Apenas derrubar (preserva volumes):

```
make down
```
