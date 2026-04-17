# ADR-0006 — Neo4j Community com Isolamento Multi-Tenant via Propriedade

- **Status:** Accepted
- **Data:** 2026-04-16
- **Tomadores de decisão:** José Romualdo
- **Fase relacionada:** FASE 6 do PLANNING.md

## Contexto

O DocMind usa um grafo para representar relações entre documentos, labels e tópicos.
Sistema é multi-tenant (usuário = tenant) — **isolamento entre tenants é requisito de segurança**.

Restrições relevantes:

- Neo4j **Enterprise** suporta múltiplos databases (um por tenant) — mas é pago
- Neo4j **Community** suporta apenas 1 database (+ `system`)
- Volume inicial baixo (< 100 docs/dia) — performance não é gargalo imediato

## Decisão

Usar **Neo4j Community Edition** com um único database.
Isolamento de tenant via **nó âncora** `(:Tenant {id})` de onde partem todos os relacionamentos,
e **todas as queries são filtradas obrigatoriamente** por `tenant_id`.

## Alternativas Consideradas

| Opção                            | Prós                                  | Contras                                       | Por que não                                          |
| -------------------------------- | ------------------------------------- | --------------------------------------------- | ---------------------------------------------------- |
| Neo4j Enterprise (DB por tenant) | Isolamento nativo forte               | Custo de licença                              | Não cabe em projeto self-hosted de aprendizagem      |
| ArangoDB multi-model             | Graph + Doc + Vector em um só produto | Menos maduro em cada dimensão individualmente | Preferência por ferramentas especializadas e maduras |
| PostgreSQL recursivo (CTE)       | Zero infra extra                      | Performance cai em profundidade > 3 hops      | Casos de uso do grafo incluem hops de 4-5            |
| Neo4j Community + tenant filter  | Zero custo, DSL rica (Cypher)         | Isolamento depende de disciplina nas queries  | **Escolhido**                                        |

## Consequências

### Positivas

- Aprendizado de Cypher — objetivo explícito do projeto
- Zero custo
- Modelagem expressiva para "documentos relacionados", "tópicos compartilhados"

### Negativas / Trade-offs aceitos

- **Risco crítico:** query sem filtro de tenant vaza dados entre tenants
- Scaling limitado — Community tem limites de cores e RAM

### Mitigações de risco

- **Todas as queries passam por `IGraphRepository`** — camada única onde filtro de tenant é aplicado
- **Teste de integração obrigatório** por query: tenta acessar grafo de outro tenant e espera vazio
- Constraint única: `CREATE CONSTRAINT FOR (t:Tenant) REQUIRE t.id IS UNIQUE`
- Todos os paths de leitura começam com `MATCH (:Tenant {id: $tenantId})` — convenção documentada
- Code review requer verificação explícita do filtro em qualquer Cypher novo

## Referências

- Neo4j Community vs Enterprise: https://neo4j.com/pricing/
- Multi-tenancy patterns in Neo4j: https://neo4j.com/developer/multi-tenancy/
- Cypher: https://neo4j.com/docs/cypher-manual/current/
