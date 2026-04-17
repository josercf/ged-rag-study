# Architecture Decision Records (ADRs)

ADRs capturam decisões arquiteturais relevantes, seu contexto e consequências.
Formato baseado em [MADR](https://adr.github.io/madr/) simplificado.

## Índice

| ID                                               | Título                                       | Status                 |
| ------------------------------------------------ | -------------------------------------------- | ---------------------- |
| [0001](0001-self-hosted-docker.md)               | Self-hosted com Docker Compose               | Accepted               |
| [0002](0002-keycloak-as-idp.md)                  | Keycloak como Identity Provider              | Accepted               |
| [0003](0003-bge-m3-embeddings.md)                | bge-m3 para embeddings                       | Accepted               |
| [0004](0004-semantic-kernel-rag.md)              | Semantic Kernel para RAG                     | Superseded by ADR-0008 |
| [0005](0005-grafana-stack-observability.md)      | Grafana Stack para observabilidade           | Accepted               |
| [0006](0006-neo4j-community-multi-tenant.md)     | Neo4j Community com isolamento por tenant_id | Accepted               |
| [0007](0007-rabbitmq-masstransit.md)             | RabbitMQ + MassTransit                       | Accepted               |
| [0008](0008-ollamasharp-over-semantic-kernel.md) | OllamaSharp direto para RAG                  | Accepted               |
| [0009](0009-angular-minimal-stack.md)            | Stack mínimo para a SPA Angular              | Accepted               |
| [0010](0010-otel-collector-hub.md)               | OpenTelemetry Collector como hub único       | Accepted               |

## Como criar uma nova ADR

1. Copie [`template.md`](template.md) para `NNNN-titulo-curto.md` (próximo número disponível)
2. Preencha todas as seções
3. Adicione linha no índice acima
4. Abra PR — discussão acontece no PR, não na ADR

## Estados

- **Proposed** — em discussão, ainda não decidida
- **Accepted** — decidida e em uso
- **Deprecated** — não é mais a abordagem atual, mas ainda presente no código
- **Superseded by ADR-XXXX** — substituída por decisão mais nova
