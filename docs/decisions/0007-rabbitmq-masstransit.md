# ADR-0007 — RabbitMQ + MassTransit para Mensageria

- **Status:** Accepted
- **Data:** 2026-04-16
- **Tomadores de decisão:** José Romualdo
- **Fase relacionada:** FASE 5 do PLANNING.md

## Contexto

Pipeline de processamento (extração de texto → embedding → classificação) é assíncrono.
Precisamos de um broker para desacoplar API e Worker, com:

- Retry com backoff exponencial
- Dead Letter Queue (DLQ) para falhas persistentes
- Propagação de trace context (W3C) para observabilidade
- Volume baixo-médio (< 100 docs/dia inicialmente)

## Decisão

Usar **RabbitMQ** como broker e **MassTransit** como biblioteca de mensageria em .NET.

## Alternativas Consideradas

| Opção Broker      | Prós                                  | Contras                                                           | Por que não                          |
| ----------------- | ------------------------------------- | ----------------------------------------------------------------- | ------------------------------------ |
| Apache Kafka      | Altíssimo throughput, retenção de log | Overkill para < 100 docs/dia; operação complexa (Zookeeper/KRaft) | Volume não justifica                 |
| Azure Service Bus | Gerenciado, integração .NET           | SaaS (viola ADR-0001)                                             | Contraria self-hosted                |
| Redis Streams     | Leve, já presente como cache          | Menos features de fila clássica (retry, DLQ exigem código)        | Reinventar o que RabbitMQ já oferece |
| RabbitMQ          | Maduro, AMQP 0.9.1, UI de management  | Throughput menor que Kafka                                        | **Escolhido**                        |

| Opção Client .NET      | Prós                                          | Contras                                                         | Por que não     |
| ---------------------- | --------------------------------------------- | --------------------------------------------------------------- | --------------- |
| `RabbitMQ.Client` puro | Controle total, sem dependência extra         | Retry, DLQ, consumidores concorrentes, correlação — tudo manual | Reinventar roda |
| NServiceBus            | Robusto, enterprise                           | Licença paga em produção                                        | Custo           |
| MassTransit            | Abstração sã, retry/DLQ/sagas out-of-box, OSS | Overhead de abstração                                           | **Escolhido**   |

## Consequências

### Positivas

- Contratos de mensagem tipados (`record DocumentUploaded(...)`)
- Retry com backoff e DLQ configurados declarativamente
- Middleware do MassTransit propaga trace context automaticamente (integra com OTEL)
- Testabilidade: `TestHarness` do MassTransit permite testar consumers sem broker real

### Negativas / Trade-offs aceitos

- Abstração do MassTransit esconde alguns detalhes do RabbitMQ — debug exige entender ambos
- Migrar para outro broker (Azure SB, SQS) é possível mas não trivial

### Mitigações de risco

- Nomes de filas documentados e mapeados em `PLANNING.md` (FASE 5)
- Dashboard Grafana mostra profundidade de DLQ — alerta dispara se > 0 por > 5min

## Referências

- RabbitMQ: https://www.rabbitmq.com/
- MassTransit: https://masstransit.io/
- Por que não Kafka para pouco volume: https://masstransit.io/documentation/transports/rabbitmq
