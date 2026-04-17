# ADR-0003 — bge-m3 para Embeddings

- **Status:** Accepted
- **Data:** 2026-04-16
- **Tomadores de decisão:** José Romualdo
- **Fase relacionada:** FASE 5 do PLANNING.md

## Contexto

Documentos no DocMind são majoritariamente em **português brasileiro**. A qualidade dos
embeddings impacta diretamente:

- Qualidade da busca semântica (FASE 4-B)
- Cálculo de similaridade para relacionar documentos (FASE 6)
- Chunks agrupados semanticamente dentro do mesmo doc

Modelo deve rodar **self-hosted via Ollama** (ADR-0001).

## Decisão

Usar **bge-m3** (BAAI General Embedding M3) servido pelo Ollama, dimensão 1024,
multilíngue com forte performance em português.

## Alternativas Consideradas

| Opção                           | Dims     | Multilíngue            | Self-hosted                | Por que não                                                         |
| ------------------------------- | -------- | ---------------------- | -------------------------- | ------------------------------------------------------------------- |
| Gemma 4 (gerativo p/ embedding) | variável | Sim                    | Sim                        | LLM generativo não é otimizado p/ embeddings — lento e memória alta |
| `gemma-embedding-exp-03-07`     | 3072     | Sim                    | **Não** (só Google AI API) | Viola ADR-0001                                                      |
| `nomic-embed-text`              | 768      | **Não** (só inglês)    | Sim                        | Corpus é PT-BR                                                      |
| `mxbai-embed-large`             | 1024     | Parcial                | Sim                        | Performance inferior ao bge-m3 em PT-BR                             |
| `bge-m3`                        | 1024     | **Sim (100+ idiomas)** | Sim                        | **Escolhido**                                                       |

## Consequências

### Positivas

- Top tier no MTEB benchmark para PT-BR
- 1024 dimensões — bom trade-off entre qualidade e custo de armazenamento no Qdrant
- Mesmo modelo serve busca cross-lingual (útil se futuramente houver docs em EN)
- Comunidade forte, modelo estável há mais de 1 ano

### Negativas / Trade-offs aceitos

- ~2GB de VRAM (aceitável em CPU também, com latência maior)
- Dimensão 1024 cresce o índice Qdrant ~33% comparado a 768

### Mitigações de risco

- `IEmbeddingService` abstrai o modelo — troca futura não afeta domínio
- Se modelo novo superar, migração implica reindexar o corpus (aceita periodicamente)

## Referências

- BGE M3 paper: https://arxiv.org/abs/2402.03216
- MTEB leaderboard: https://huggingface.co/spaces/mteb/leaderboard
- Ollama library: https://ollama.com/library/bge-m3
