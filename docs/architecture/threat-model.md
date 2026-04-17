# Threat Model — DocMind

Análise **STRIDE** aplicada aos fluxos de dados críticos do DocMind.
Derivada dos diagramas Container e Deployment em [`workspace.dsl`](workspace.dsl).

## Ativos Protegidos

| Ativo                                | Sensibilidade                                    | Impacto se comprometido                |
| ------------------------------------ | ------------------------------------------------ | -------------------------------------- |
| Documentos (PDFs)                    | **Alta** — podem conter PII, segredos comerciais | Vazamento de dados do cliente          |
| Embeddings                           | Média — derivados dos documentos                 | Inferência reversa parcial de conteúdo |
| Labels e metadados                   | Média — revelam natureza do conteúdo             | Perfilamento                           |
| Audit log                            | Alta — integridade forense                       | Negação de operações, compliance       |
| Credenciais (tokens, chaves, senhas) | **Crítica**                                      | Comprometimento total da stack         |
| Isolamento entre tenants             | **Crítica**                                      | Multi-tenant collapse                  |

## Fluxos de Dados Analisados

### DF1 — Upload de Documento

**Caminho:** `Usuário → SPA → API → MinIO → RabbitMQ → Worker`

| Categoria STRIDE           | Ameaça                                   | Controle                                                                                      |
| -------------------------- | ---------------------------------------- | --------------------------------------------------------------------------------------------- |
| **S**poofing               | Atacante se passa por usuário legítimo   | JWT emitido pelo Keycloak com assinatura RS256; validação de issuer/audience na API           |
| **T**ampering              | Arquivo alterado em trânsito             | TLS 1.3 entre SPA→API e API→MinIO; SHA-256 calculado no upload e validado no worker           |
| **R**epudiation            | Usuário nega ter feito upload            | Audit log imutável em `audit_log` com `actor_id`, `timestamp`, `resource_id`, hash do arquivo |
| **I**nformation Disclosure | Arquivo interceptado                     | TLS + SSE-S3 (AES-256) em repouso no MinIO                                                    |
| **D**enial of Service      | Upload massivo satura storage            | Rate limiting 10 uploads/min/tenant; tamanho máx 50MB; cota por tenant                        |
| **E**levation of Privilege | Tenant A salva com tenant_id do Tenant B | `tenant_id` extraído do JWT (nunca do corpo da requisição); RLS bloqueia no banco             |

### DF2 — Processamento no Worker

**Caminho:** `RabbitMQ → Worker → Ollama → Qdrant / Neo4j / PostgreSQL`

| Categoria STRIDE           | Ameaça                                              | Controle                                                                             |
| -------------------------- | --------------------------------------------------- | ------------------------------------------------------------------------------------ |
| **S**poofing               | Mensagem AMQP forjada por atacante na rede interna  | Rede Docker `net-internal` isolada; credenciais AMQP via env vars; usuários não-root |
| **T**ampering              | Alteração de mensagem (ex.: trocar document_id)     | Conteúdo da mensagem mínimo (apenas `documentId`); worker revalida dados via DB      |
| **R**epudiation            | Worker processa e some sem registro                 | Cada etapa emite span OTEL; falhas vão para DLQ; status persistido no PostgreSQL     |
| **I**nformation Disclosure | Texto extraído vazado em logs                       | Logs estruturados proíbem `document.content`; apenas IDs e counters                  |
| **D**enial of Service      | Mensagem maliciosa trava consumer                   | Timeout por etapa; 3 retries; DLQ após falhas; prefetch count limitado               |
| **E**levation of Privilege | Worker escreve em Qdrant sem `tenant_id` no payload | Contrato `DocumentUploaded` carrega `tenantId` **obrigatório**; rejeita mensagem sem |

### DF3 — Busca Semântica (Search / RAG)

**Caminho:** `SPA → API → Qdrant (+ Ollama para RAG)`

| Categoria STRIDE           | Ameaça                                            | Controle                                                                                       |
| -------------------------- | ------------------------------------------------- | ---------------------------------------------------------------------------------------------- |
| **S**poofing               | JWT de outro tenant reaproveitado                 | Assinatura validada; expiração curta (15min); revogação verificada contra Keycloak             |
| **T**ampering              | Query modificada para vazar dados cross-tenant    | `tenant_id` injetado no filtro Qdrant **pelo servidor**, nunca do cliente                      |
| **R**epudiation            | Negação de que consultou documento                | Audit log de todas as queries (sem logar resposta para evitar vazamento em logs)               |
| **I**nformation Disclosure | RAG retorna conteúdo de documento de outro tenant | Contexto recuperado **já filtrado por tenant**; prompt do Gemma inclui apenas chunks do tenant |
| **D**enial of Service      | Query custosa (top_k enorme) satura Ollama        | `top_k` limitado a 50; rate limit 30 req/min em `/search/ask`                                  |
| **E**levation of Privilege | Usuário tenta acessar `admin` endpoints           | Role-based check em cada endpoint; claim `realm_access.roles` validado                         |

### DF4 — Autenticação

**Caminho:** `SPA ↔ Keycloak (OIDC PKCE)`

| Categoria STRIDE           | Ameaça                                      | Controle                                                                                   |
| -------------------------- | ------------------------------------------- | ------------------------------------------------------------------------------------------ |
| **S**poofing               | Phishing / redirect malicioso               | Whitelist de `redirect_uri` no Keycloak; HTTPS obrigatório                                 |
| **T**ampering              | Token adulterado                            | Assinatura RS256 com chave pública validada                                                |
| **R**epudiation            | Usuário nega login                          | Audit log do Keycloak habilitado                                                           |
| **I**nformation Disclosure | Access token em localStorage é lido por XSS | Access token em memória; refresh token em `HttpOnly` + `Secure` + `SameSite=Strict` cookie |
| **D**enial of Service      | Força bruta em senha                        | Brute force protection do Keycloak habilitada (lock após 5 falhas)                         |
| **E**levation of Privilege | Escalação via role hijack                   | Mapper customizado no Keycloak apenas; roles checadas no token, não no corpo               |

### DF5 — Administração da Plataforma

**Caminho:** `Admin → Keycloak Admin Console / Grafana`

| Categoria STRIDE           | Ameaça                                        | Controle                                                                           |
| -------------------------- | --------------------------------------------- | ---------------------------------------------------------------------------------- |
| **S**poofing               | Acesso de atacante ao Keycloak admin          | MFA obrigatória para role `realm-admin`; usuário admin único com senha forte       |
| **T**ampering              | Alteração indevida de realm                   | Realm exportado como código (`infra/keycloak/realm-export.json`); drift detectável |
| **R**epudiation            | Admin altera config sem rastro                | Audit log do Keycloak; logs exportados para Loki                                   |
| **I**nformation Disclosure | Grafana expõe dashboards a não-autorizado     | Grafana atrás de auth; datasources apenas em rede interna                          |
| **D**enial of Service      | Derrubar Keycloak derruba autenticação global | Health check + restart policy; backup diário do DB Keycloak                        |
| **E**levation of Privilege | Role admin concedida por engano               | Segregação de realm vs system users; revisão manual trimestral                     |

## Riscos Residuais Aceitos

| Risco                                                     | Severidade | Justificativa                                                                                                    |
| --------------------------------------------------------- | ---------- | ---------------------------------------------------------------------------------------------------------------- |
| Inferência reversa de conteúdo a partir de embeddings     | Baixa      | bge-m3 com 1024 dims não é trivialmente reversível; documentos raros têm baixa exposição                         |
| Comprometimento de host Docker derruba isolamento de rede | Média      | Fora do escopo de um projeto self-hosted; mitigado por práticas de hardening do host (responsabilidade do admin) |
| Ollama local não tem autenticação                         | Média      | Rede `net-ai` isolada; apenas workers/api acessam                                                                |

## Revisão

- **Todo novo endpoint** passa por revisão STRIDE antes de merge (checklist em CONTRIBUTING.md)
- **Toda nova dependência externa** adiciona linha em algum fluxo aqui
- **Este documento é parte do "Definition of Done"** de cada fase
