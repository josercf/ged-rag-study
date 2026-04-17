# ADR-0008 — OllamaSharp direto para RAG (supersede ADR-0004)

- **Status:** Accepted
- **Data:** 2026-04-17
- **Tomadores de decisão:** José Romualdo
- **Fase relacionada:** FASE 4-B do PLANNING.md
- **Supersede:** [ADR-0004](0004-semantic-kernel-rag.md) — Semantic Kernel para RAG

## Contexto

Na implementação da FASE 4-B, tentamos adotar Microsoft Semantic Kernel como
framework de orquestração conforme ADR-0004. Descobrimos que:

- O conector oficial Ollama do SK (`Microsoft.SemanticKernel.Connectors.Ollama`)
  só está disponível em versões **alpha** marcadas com `SKEXP0070`
- Nosso `Directory.Build.props` ativa `TreatWarningsAsErrors=true`, então cada
  uso de API experimental vira erro de build
- `#pragma warning disable SKEXP0070` para cada call site polui o código e
  fica difícil de manter
- As features do SK que usaríamos (plugins, function calling, prompt templates
  com handlebars) **não são necessárias** para nosso MVP de busca semântica +
  RAG — bastam embeddings + chat completion

## Decisão

Usar **OllamaSharp** diretamente — mesmo cliente que já adotamos para
`IEmbeddingService` (bge-m3) — também para chat completion. O contrato de
aplicação permanece abstrato (`ISemanticSearchService`, `IChatCompletionService`);
se no futuro precisarmos de plugins ou function calling, podemos plugar SK
como implementação da porta sem mudar a API.

## Alternativas Consideradas

| Opção                                  | Prós                                          | Contras                                                               | Por que não             |
| -------------------------------------- | --------------------------------------------- | --------------------------------------------------------------------- | ----------------------- |
| Semantic Kernel com SKEXP suprimido    | Honra ADR-0004 original                       | Warnings como erro viram código sujo; SK traz features que não usamos | Complexidade sem payoff |
| SK estável (sem connector Ollama)      | API madura                                    | Exige connector HTTP manual — perdemos a única vantagem que SK traria | Inverte o ganho         |
| LangChain.NET                          | Alternativa de orquestração                   | Ainda menos maduro que SK; comunidade pequena                         | Pior dos mundos         |
| OllamaSharp direto + abstração própria | Simples, estável, zero warnings experimentais | Perdemos features que ainda não usamos                                | **Escolhido**           |

## Consequências

### Positivas

- Build 100% estável em `warnings-as-errors`
- Código do `SemanticSearchService` mais legível — fluxo é explicitamente:
  embed → Qdrant.SearchAsync → (se necessário) chat completion
- Uma única dependência para tocar Ollama (embeddings + chat)
- Cache de embeddings de query feito em `IMemoryCache` nosso, não dentro do SK

### Negativas / Trade-offs aceitos

- Se precisarmos de function calling / plugins no futuro, teremos que adicionar
  SK como implementação de `IChatCompletionService` ou criar nova abstração
  de "agente"
- Prompt templates ficam como strings em `SemanticSearchService` — aceitável
  enquanto são poucos; se crescerem, migrar para arquivos `.sk` ou templates
  Handlebars próprios

### Mitigações de risco

- `ISemanticSearchService` e `IChatCompletionService` são portas — troca de
  implementação não afeta API pública
- Se uma feature exigir SK, criamos `SemanticKernelChatCompletionService` e
  trocamos o binding no DI — sem tocar em nenhum handler/controller

## Referências

- PLANNING.md — FASE 4-B
- [ADR-0004](0004-semantic-kernel-rag.md) — decisão original (superseded)
- [ADR-0003](0003-bge-m3-embeddings.md) — OllamaSharp já em uso para embeddings
- Issue sobre SKEXP0070: https://github.com/microsoft/semantic-kernel/issues (filter by Ollama)
