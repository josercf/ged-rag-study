# ADR-0001 — Self-hosted com Docker Compose

- **Status:** Accepted
- **Data:** 2026-04-16
- **Tomadores de decisão:** José Romualdo
- **Fase relacionada:** FASE 1 do PLANNING.md

## Contexto

O DocMind processa documentos potencialmente sensíveis (contratos, relatórios, dados pessoais).
Requisitos de privacidade e custo de inferência em modelos de linguagem (Gemma 4, bge-m3)
fazem da hospedagem gerenciada uma opção problemática:

- Enviar documentos a APIs externas (OpenAI, Gemini) contraria a premissa de privacidade
- Custos de embedding/inferência em cloud crescem rapidamente com volume
- Treinamento do desenvolvedor em Docker/orquestração é objetivo secundário

## Decisão

Toda a stack roda **self-hosted via Docker Compose**, sem dependência de serviços gerenciados
externos, sem vendor lock-in, e com todos os dados (inclusive inferência) permanecendo no
ambiente controlado.

## Alternativas Consideradas

| Opção                  | Prós                              | Contras                                                | Por que não                             |
| ---------------------- | --------------------------------- | ------------------------------------------------------ | --------------------------------------- |
| Azure / AWS PaaS       | Menor carga operacional           | Dados saem do ambiente; custos de IA elevados; lock-in | Viola premissa de privacidade           |
| Kubernetes self-hosted | Mais produção-ready, auto-scaling | Complexidade alta para poucos documentos/dia           | Overkill para o volume (< 100 docs/dia) |
| Docker Compose         | Simples, reproduzível, familiar   | Sem auto-scaling nativo, ops manual                    | **Escolhido**                           |

## Consequências

### Positivas

- Controle total sobre dados e custo
- Ambiente local idêntico ao de produção (mesmo `docker-compose.yml`)
- Facilita contribuição — `make up` e tudo funciona

### Negativas / Trade-offs aceitos

- Operador humano responsável por backups, updates de imagens, rotação de chaves
- Escalonamento horizontal requer migração para Kubernetes no futuro (tolerável neste estágio)
- GPU passthrough para Ollama depende de configuração manual do host

### Mitigações de risco

- Runbooks operacionais em `docs/runbooks/` (backup, rotação de chaves, upgrade de serviços)
- Migração para Kubernetes não é tarefa trivial mas é incremental — estrutura de containers é compatível

## Referências

- PLANNING.md — FASE 1
- Docker Compose v2 spec: https://docs.docker.com/compose/compose-file/
