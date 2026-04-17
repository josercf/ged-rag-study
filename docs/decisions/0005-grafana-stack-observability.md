# ADR-0005 — Grafana Stack para Observabilidade

- **Status:** Accepted
- **Data:** 2026-04-16
- **Tomadores de decisão:** José Romualdo
- **Fase relacionada:** FASE 8 do PLANNING.md

## Contexto

Observabilidade precisa cobrir **três pilares**: logs, métricas e traces distribuídos.
Requisitos:

- Padrão aberto (OpenTelemetry) para instrumentação — sem lock-in do vendor
- Self-hosted (ADR-0001)
- Correlação entre os três pilares (trace_id em logs e métricas)
- Uma única UI para evitar contexto fragmentado

## Decisão

Adotar **OpenTelemetry Collector** como hub central, com exporters para o **Grafana Stack**:

- **Prometheus** → métricas
- **Tempo** → traces
- **Loki** → logs
- **Grafana** → visualização unificada

## Alternativas Consideradas

| Opção                         | Prós                                                 | Contras                                        | Por que não                                          |
| ----------------------------- | ---------------------------------------------------- | ---------------------------------------------- | ---------------------------------------------------- |
| ELK (Elastic + Kibana + APM)  | Maduro, busca poderosa em logs                       | Elasticsearch consome RAM pesada; licença SSPL | Custo de recursos alto para dev local                |
| SigNoz                        | All-in-one OSS, UI moderna                           | Projeto jovem, menos adoção enterprise         | Menos material de aprendizagem, risco de longevidade |
| Datadog / New Relic           | Zero ops, polido                                     | SaaS, caro, dados saem do ambiente             | Viola ADR-0001                                       |
| Jaeger + Prometheus + Fluentd | Stack clássico                                       | Três UIs diferentes, correlação manual         | UX fragmentada                                       |
| Grafana Stack                 | Uma UI, integração nativa entre pilares, OSS liberal | Curva de Tempo/Loki (TSDB próprios)            | **Escolhido**                                        |

## Consequências

### Positivas

- Correlação trace↔log↔métrica clicável no Grafana via `trace_id`
- Dashboards e alertas como código (`infra/grafana/`) — versionados
- Instrumentação vendor-neutral via OTEL — trocar backend é config, não código

### Negativas / Trade-offs aceitos

- 4 containers novos (collector, prometheus, tempo, loki, grafana) — footprint considerável
- Loki usa filesystem local — retenção limitada pelo volume Docker

### Mitigações de risco

- Retention policies configurados para não explodir disco
- Exporters múltiplos no collector — se trocarmos Tempo por Jaeger, muda apenas o collector.yml

## Referências

- OpenTelemetry: https://opentelemetry.io/
- Grafana LGTM stack: https://grafana.com/oss/
- W3C TraceContext: https://www.w3.org/TR/trace-context/
