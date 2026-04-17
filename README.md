# DocMind

Sistema self-hosted de gestão de documentos com IA.
Multi-tenant, orientado a privacidade, com pipeline de classificação, embeddings e busca semântica.

## Stack

| Camada           | Tecnologia                                          |
| ---------------- | --------------------------------------------------- |
| Frontend         | Angular 19 (SPA)                                    |
| API              | ASP.NET Core 10                                     |
| Worker           | .NET Worker Service                                 |
| Auth             | Keycloak                                            |
| Storage          | MinIO (S3-compatible)                               |
| Broker           | RabbitMQ                                            |
| Banco relacional | PostgreSQL 17                                       |
| Vector DB        | Qdrant                                              |
| Graph DB         | Neo4j Community                                     |
| IA               | Ollama (Gemma 4 generativo + bge-m3 embeddings)     |
| RAG / Search     | Semantic Kernel                                     |
| Observabilidade  | OpenTelemetry + Prometheus + Tempo + Loki + Grafana |
| Docs como código | Structurizr (C4 Model) + ADRs Markdown              |

## Pré-requisitos

- Docker Desktop ou equivalente (compatível com Compose v2)
- .NET SDK 10.0+
- Node.js 20 LTS+
- Make
- [TruffleHog](https://github.com/trufflesecurity/trufflehog) instalado localmente (`brew install trufflehog` ou equivalente)
- GPU NVIDIA com 16GB+ VRAM (opcional; Ollama cai em CPU automaticamente)

## Setup Inicial

```bash
make setup        # instala hooks, valida dependências
cp .env.example .env
# edite .env com valores reais (nunca commite)
make up           # sobe toda a stack Docker
make pull-models  # baixa modelos Ollama (gemma3 + bge-m3)
```

## Comandos

| Comando             | Descrição                                           |
| ------------------- | --------------------------------------------------- |
| `make setup`        | Instala hooks do husky e valida dependências        |
| `make up`           | Sobe toda a stack em background                     |
| `make down`         | Derruba a stack preservando volumes                 |
| `make reset`        | Derruba e apaga volumes (**destructivo**, dev only) |
| `make logs`         | Tail de logs de todos os serviços                   |
| `make pull-models`  | Baixa modelos Ollama necessários                    |
| `make test`         | Roda testes unitários e de integração               |
| `make scan-secrets` | TruffleHog full scan no histórico                   |

## Estrutura do Repositório

```
docmind/
├── src/                       # Código .NET (API + Worker + Domínio)
├── frontend/                  # Angular SPA
├── infra/                     # Docker, Keycloak, Grafana, etc.
├── docs/
│   ├── architecture/          # C4 Model (Structurizr DSL)
│   ├── decisions/             # ADRs
│   └── runbooks/              # Procedimentos operacionais
├── .husky/                    # Git hooks
├── docker-compose.yml
├── Makefile
├── PLANNING.md                # Planejamento de execução
└── README.md
```

## Segurança

Este projeto trata segurança como requisito, não feature:

- Credenciais **nunca** em código ou logs
- TLS obrigatório em trânsito, AES-256 em repouso
- Multi-tenant com isolamento a nível de banco (RLS PostgreSQL)
- Hooks de pre-commit com TruffleHog bloqueiam vazamento de segredos
- Threat modeling STRIDE executado antes de cada fase (ver `PLANNING.md`)
- Conformidade com OWASP Top 10 rastreada

## Contribuindo

Ver [CONTRIBUTING.md](CONTRIBUTING.md) para convenções de commit, branches e processo de PR.

## Licença

Privado — todos os direitos reservados.
