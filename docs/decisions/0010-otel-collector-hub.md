# ADR-0010 — OpenTelemetry Collector como hub único de telemetria

- **Status:** Accepted
- **Data:** 2026-04-17
- **Tomadores de decisão:** José Romualdo
- **Fase relacionada:** FASE 8 do PLANNING.md

## Contexto

ADR-0005 já estabeleceu Grafana Stack (Prometheus/Tempo/Loki/Grafana) como
backend de observabilidade. Na FASE 8 a questão era: como a API e o Worker
enviam telemetria para esses backends?

Opções que consideramos:

- Cada app exporta diretamente para cada backend
- Cada app exporta para um único coletor; coletor distribui
- Mix: métricas scraped (Prometheus), traces/logs push

## Decisão

Um **OpenTelemetry Collector** por ambiente recebe OTLP (gRPC 4317 + HTTP 4318)
da API e do Worker, e distribui:

- **Métricas** → Prometheus (remote-write receiver)
- **Traces** → Tempo (OTLP)
- **Logs** → Loki (OTLP HTTP)

API e Worker conhecem **apenas o Collector**. Mudança de backend vira edição
de `infra/otel/otel-collector.yml` — nenhum código muda.

## Alternativas Consideradas

| Opção                                    | Prós                                              | Contras                                                                                                     | Por que não                                  |
| ---------------------------------------- | ------------------------------------------------- | ----------------------------------------------------------------------------------------------------------- | -------------------------------------------- |
| App exporta direto para cada backend     | Menos um salto de rede                            | 3 exporters por app, 3 configs, 3× carga em runtime; trocar backend exige mudar código                      | Acoplamento forte                            |
| Prometheus scrape + push para Tempo/Loki | Modelo Prometheus idiomático                      | Precisa expor `/metrics` na app e abrir porta; descoberta de endpoints é dor quando app está fora do Docker | Operação mais complexa                       |
| Collector centralizado                   | Uma config, um ponto de mudança, buffering, retry | Um salto de rede extra; single point of congestion se não dimensionado                                      | **Escolhido** — complexidade operacional cai |

## Consequências

### Positivas

- **Vendor-neutral no código**: app fala só OTLP. Trocar Prometheus por
  Victoria, ou Tempo por Jaeger, é uma linha no collector yaml
- **Buffering e retry gratuitos**: o Collector é resiliente se um backend
  cair — traces e logs não são perdidos (até o limite de memória)
- **Propagação de contexto trace→log→métrica**: enricher `resource` garante
  `service.name`/`deployment.environment` consistentes em todos os sinais
- **Menos rede expostada** por serviço de aplicação

### Negativas / Trade-offs aceitos

- Um salto a mais de rede (app → collector → backend)
- Collector é ponto único de falha para telemetria (não para a aplicação —
  instrumentação desativa em caso de falha, não quebra a request)
- Configuração YAML do collector tem sintaxe própria — curva de aprendizado

### Mitigações de risco

- Collector tem `memory_limiter` — não consome host sem limite
- Em prod real, um segundo collector com load-balance elimina o SPOF
- Health do collector monitorado (próprio Prometheus)

## Referências

- PLANNING.md — FASE 8
- [ADR-0005](0005-grafana-stack-observability.md) — backends Grafana
- OTel Collector: https://opentelemetry.io/docs/collector/
- W3C TraceContext propagation: https://www.w3.org/TR/trace-context/
