# ADR-0004 — Semantic Kernel para Busca Semântica e RAG

- **Status:** Superseded by [ADR-0008](0008-ollamasharp-over-semantic-kernel.md)
- **Data:** 2026-04-16
- **Tomadores de decisão:** José Romualdo
- **Fase relacionada:** FASE 4-B do PLANNING.md

## Contexto

A API do DocMind é escrita em **C#** (ASP.NET Core 10). Precisamos de uma camada de
orquestração de IA que conecte:

- Embeddings (Ollama bge-m3)
- Vector store (Qdrant) com filtros por tenant
- Chat completion (Ollama Gemma 4) para RAG

## Decisão

Usar **Microsoft Semantic Kernel** como framework de orquestração de IA no ecossistema .NET.
Conectores: `OllamaTextEmbeddingGeneration`, `OllamaChatCompletion`, `QdrantVectorStore`.

## Alternativas Consideradas

| Opção                            | Linguagem   | Prós                                                    | Contras                                          | Por que não                                                         |
| -------------------------------- | ----------- | ------------------------------------------------------- | ------------------------------------------------ | ------------------------------------------------------------------- |
| LlamaIndex                       | Python / TS | Maduro, muitos exemplos RAG                             | Sem SDK C#                                       | Exigiria microsserviço Python separado — complexidade desnecessária |
| LangChain.NET                    | C#          | Porta direta do LangChain                               | Comunidade menor, menos mantido                  | Risco de abandono                                                   |
| Cliente Qdrant + prompts manuais | C#          | Zero dependência extra                                  | Reinventa chunking, retrieval strategies, memory | Perde-se em detalhes que SK já resolve                              |
| Semantic Kernel                  | C#          | Microsoft, conectores nativos p/ Ollama + Qdrant, ativo | API ainda evolui                                 | **Escolhido**                                                       |

## Consequências

### Positivas

- Stack 100% .NET — sem microsserviço auxiliar
- Abstração `IChatCompletionService` / `ITextEmbeddingGenerationService` facilita trocar backend de IA
- Suporte a plugins / function calling útil para features futuras (ex.: agente que classifica docs em batch)
- Prompt templates versionáveis

### Negativas / Trade-offs aceitos

- API do SK teve breaking changes recentes — precisamos fixar versão e acompanhar releases
- Overhead de abstração para casos simples (aceitável dado que o domínio cresce)

### Mitigações de risco

- `ISemanticSearchService` (nosso contrato) abstrai o SK — se SK for abandonado, trocamos implementação sem impactar features
- Lock de versão no `Directory.Packages.props`

## Referências

- Semantic Kernel docs: https://learn.microsoft.com/semantic-kernel/
- Conector Ollama: https://learn.microsoft.com/semantic-kernel/concepts/ai-services/chat-completion/?tabs=csharp-Ollama
- Por que não LlamaIndex em C#: https://github.com/run-llama/llama_index/issues (sem SDK oficial)
