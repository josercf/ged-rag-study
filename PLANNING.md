# DocMind — Planejamento de Desenvolvimento

> Sistema de gestão de documentos com IA, self-hosted, multi-tenant.
> Stack: ASP.NET 10 · Angular · Keycloak · MinIO · RabbitMQ · PostgreSQL · Qdrant · Neo4j · Ollama (Gemma 4 + bge-m3) · Semantic Kernel · OpenTelemetry · Grafana Stack

---

## Legenda de Status

| Símbolo | Significado    |
| ------- | -------------- |
| ⬜      | Não iniciado   |
| 🔄      | Em andamento   |
| ✅      | Concluído      |
| 🚫      | Bloqueado      |
| ⚠️      | Requer revisão |

---

## Princípios Transversais

Aplicados em **todas** as fases — não são atividades pontuais.

- **Safety First:** nenhuma feature avança sem threat model e testes de segurança correspondentes
- **TDD/BDD:** testes escritos antes da implementação; cenários BDD documentam comportamento esperado
- **Clean Code:** naming expressivo, funções com responsabilidade única, sem comentários óbvios
- **Performance:** benchmarks definidos antes da implementação; sem otimização prematura
- **Dependency Rule:** dependências sempre apontam para dentro (domain ← application ← infrastructure)

---

## FASE 0-A — Preparação do Repositório

> Executada uma única vez antes de qualquer commit de código. Define a linha de defesa no próprio fluxo de desenvolvimento.

### Objetivos

- Garantir que credenciais, segredos e código malformado nunca cheguem ao repositório
- Padronizar mensagens de commit e qualidade mínima antes do push
- Criar base reproduzível para todos os colaboradores

### Tarefas

#### 0-A.1 — Estrutura Inicial do Repositório

- ⬜ Criar repositório com `.gitignore` abrangente:
  - `.env`, `*.env.*`, `appsettings.*.json` (exceto `appsettings.json` sem segredos)
  - Diretórios de build: `bin/`, `obj/`, `dist/`, `.angular/`
  - IDEs: `.vs/`, `.idea/`, `*.user`
  - Secrets: `*.pem`, `*.key`, `*.p12`, `*.pfx`
- ⬜ `README.md` com pré-requisitos e `make up` para rodar localmente
- ⬜ `CONTRIBUTING.md` com convenções de branch e commit
- ⬜ Branch protection em `main`: require PR + 1 review + CI verde

#### 0-A.2 — Convenção de Commits (Conventional Commits)

- ⬜ Instalar `commitlint` + config `@commitlint/config-conventional`
- ⬜ Formato obrigatório: `type(scope): description`
  - Types: `feat`, `fix`, `chore`, `docs`, `test`, `refactor`, `perf`, `ci`
  - Exemplos: `feat(api): add document upload endpoint`, `fix(worker): handle corrupted PDF`
- ⬜ Hook `commit-msg` valida formato antes de aceitar o commit

#### 0-A.3 — Hooks de Pre-Commit

Executam em **todo commit** — devem ser rápidos (< 10s):

- ⬜ **TruffleHog** (detecção de credenciais):
  - Escaneia apenas arquivos staged (`--since-commit HEAD`)
  - Bloqueia commit se encontrar: API keys, tokens, senhas, certificados, connection strings
  - Configuração: `.trufflehog.yml` com regras de exclusão de falsos positivos (ex.: arquivos de teste com dados mock)
- ⬜ **dotnet format** — formata C# staged (via `lint-staged`)
- ⬜ **prettier** — formata TypeScript/HTML/CSS staged
- ⬜ **eslint** — lint TypeScript staged
- ⬜ Checagem de arquivos grandes: bloqueia arquivos > 5MB commitados acidentalmente

#### 0-A.4 — Hooks de Pre-Push

Executam antes do push — podem ser mais lentos (< 2min):

- ⬜ **TruffleHog full scan** — escaneia todos os commits novos sendo pushados
- ⬜ **dotnet build** — garante que solução compila
- ⬜ **dotnet test --filter Category=Unit** — roda apenas testes unitários (rápidos)
- ⬜ **ng build --configuration=production** — garante que frontend builda

#### 0-A.5 — Setup com Husky

- ⬜ `package.json` na raiz do repositório com devDependencies:
  - `husky`, `lint-staged`, `commitlint`, `@commitlint/config-conventional`, `prettier`
- ⬜ Script `prepare` no `package.json`: `"prepare": "husky"`
- ⬜ `make setup` executa `npm install` + `husky install` + valida dependências (.NET SDK, Docker)
- ⬜ CI/CD replica as mesmas verificações (hooks não são suficientes — devem ser redundantes)

> **Nota sobre husky e C#:** husky gerencia hooks via Node.js (presente no frontend). Os scripts dos hooks invocam `dotnet` via shell — não há dependência de Node.js na API em produção.

#### 0-A.6 — CI/CD Pipeline Base

- ⬜ GitHub Actions / GitLab CI (definir conforme hospedagem do repo)
- ⬜ Jobs em paralelo:
  - `scan-secrets`: TruffleHog no PR inteiro
  - `build-api`: `dotnet build + test`
  - `build-frontend`: `ng build + jest`
  - `lint`: dotnet format check + eslint
- ⬜ Nenhum merge sem todos os jobs verdes

### Critérios de Conclusão

- [ ] `git commit` com credencial real é bloqueado (teste com EICAR string fake)
- [ ] `git push` com build quebrado é bloqueado
- [ ] Novo colaborador executa `make setup` e está pronto sem configuração manual
- [ ] TruffleHog rodando em CI independente dos hooks locais

---

## FASE 0 — Threat Modeling & Arquitetura de Segurança

> Pré-requisito para todas as outras fases. Nada é implementado sem esta fase concluída.

### Objetivos

- Mapear superfícies de ataque antes de escrever qualquer código
- Definir controles de segurança por camada
- Estabelecer requisitos não-funcionais de segurança

### Tarefas

#### 0.1 — STRIDE Analysis

- ⬜ Mapear todos os fluxos de dados (DFD nível 0 e nível 1)
- ⬜ Aplicar STRIDE em cada fluxo:
  - **S**poofing → autenticação e validação de tokens
  - **T**ampering → integridade de arquivos (hash SHA-256 no upload)
  - **R**epudiation → audit log imutável de todas as operações
  - **I**nformation Disclosure → isolamento de tenant, dados em repouso cifrados
  - **D**enial of Service → rate limiting, limites de tamanho de arquivo, circuit breaker
  - **E**levation of Privilege → RBAC estrito, princípio do menor privilégio

#### 0.2 — Requisitos de Segurança

- ⬜ Definir política de senhas e sessão no Keycloak
- ⬜ Definir tamanho máximo de arquivo (ex.: 50MB)
- ⬜ Definir tipos MIME permitidos (application/pdf apenas nesta fase)
- ⬜ Definir TTL de tokens JWT (access: 15min, refresh: 24h)
- ⬜ Definir política de retenção de logs de auditoria
- ⬜ Definir política de chaves de criptografia (rotação, armazenamento)

#### 0.3 — Arquitetura de Rede (Docker)

- ⬜ Definir segmentos de rede isolados:
  - `net-public`: frontend ↔ API
  - `net-internal`: API ↔ workers ↔ brokers
  - `net-data`: workers ↔ bancos de dados
  - `net-ai`: workers ↔ Ollama
- ⬜ Nenhum serviço de dados exposto fora de `net-data`
- ⬜ Ollama acessível apenas por workers

#### 0.4 — Checklist de Compliance OWASP Top 10

- ⬜ A01 Broken Access Control → RLS PostgreSQL + claims JWT
- ⬜ A02 Cryptographic Failures → TLS 1.3 + AES-256 repouso
- ⬜ A03 Injection → parameterized queries, sem concatenação SQL
- ⬜ A04 Insecure Design → revisão de cada endpoint antes de implementar
- ⬜ A05 Security Misconfiguration → variáveis de ambiente, sem defaults inseguros
- ⬜ A06 Vulnerable Components → Dependabot / Renovate ativo
- ⬜ A07 Auth Failures → Keycloak gerencia, API valida
- ⬜ A08 Data Integrity → hash de arquivo, assinatura de mensagens RabbitMQ
- ⬜ A09 Logging Failures → structured logging, sem dados sensíveis em logs
- ⬜ A10 SSRF → validação de destinos em qualquer requisição HTTP de saída

### Critérios de Conclusão

- [ ] DFD aprovado e documentado
- [ ] Todos os riscos STRIDE com controle mapeado
- [ ] Requisitos de segurança formalizados como testes (BDD scenarios)

---

## FASE 1 — Infraestrutura (Docker Compose)

### Objetivos

- Ambiente reproduzível, seguro e com isolamento de rede
- Todos os serviços com health checks e limites de recurso
- Secrets gerenciados via variáveis de ambiente (sem hardcode)

### Tarefas

#### 1.1 — Estrutura de Diretórios

- ⬜ Definir estrutura do repositório:
  ```
  /
  ├── src/
  │   ├── DocMind.Api/
  │   ├── DocMind.Worker/
  │   ├── DocMind.Domain/
  │   ├── DocMind.Application/
  │   ├── DocMind.Infrastructure/
  │   └── DocMind.Tests/
  ├── frontend/
  ├── infra/
  │   ├── docker/
  │   ├── keycloak/
  │   ├── postgres/
  │   └── nginx/
  ├── docker-compose.yml
  ├── docker-compose.override.yml   ← dev overrides
  └── .env.example
  ```

#### 1.2 — Docker Compose Base

- ⬜ Serviço: `postgres` (postgres:17-alpine)
  - Volume nomeado com permissões restritas
  - Healthcheck: `pg_isready`
  - Usuário não-root
- ⬜ Serviço: `minio`
  - Credenciais via env vars
  - Volume persistente
  - Console na porta interna apenas
- ⬜ Serviço: `rabbitmq` (rabbitmq:4-management-alpine)
  - Usuário/senha via env vars (sem `guest/guest`)
  - Plugins: management, shovel (DLQ)
  - Healthcheck: `rabbitmq-diagnostics ping`
- ⬜ Serviço: `qdrant`
  - API key habilitada
  - Volume persistente
- ⬜ Serviço: `neo4j` (community)
  - Auth habilitado
  - Volume persistente
- ⬜ Serviço: `keycloak`
  - Modo production (sem `-dev`)
  - Realm exportado como arquivo de configuração versionado
  - Healthcheck: endpoint `/health`
- ⬜ Serviço: `ollama`
  - GPU passthrough configurado (nvidia/cpu fallback)
  - Restrito à rede `net-ai`

#### 1.3 — Segurança da Infraestrutura

- ⬜ Arquivo `.env.example` com todas as variáveis (sem valores reais)
- ⬜ `.env` no `.gitignore`
- ⬜ Nenhuma porta de banco exposta para `0.0.0.0` em produção
- ⬜ `read_only: true` onde aplicável nos containers
- ⬜ `no-new-privileges: true` em todos os containers
- ⬜ Limites de memória e CPU definidos por serviço

#### 1.4 — Makefile / Scripts de Operação

- ⬜ `make up` — sobe ambiente completo
- ⬜ `make down` — derruba preservando volumes
- ⬜ `make reset` — derruba e apaga volumes (dev only)
- ⬜ `make pull-models` — baixa modelos Ollama (gemma4, bge-m3)
- ⬜ `make logs` — tail de todos os serviços

### Critérios de Conclusão

- [ ] `docker compose up` sobe todos os serviços sem erro
- [ ] Todos os healthchecks passando
- [ ] Nenhuma credencial hardcoded
- [ ] Redes isoladas validadas (`docker network inspect`)

---

## FASE 2 — Autenticação (Keycloak + ASP.NET + Angular)

### Objetivos

- OIDC/OAuth2 com JWT
- `tenant_id` = `sub` do usuário propagado em todas as requisições
- Angular gerencia tokens de forma segura (sem localStorage para access token)

### Tarefas

#### 2.1 — Configuração do Keycloak

- ⬜ Criar Realm `docmind`
- ⬜ Criar Client `docmind-api` (confidential, client credentials)
- ⬜ Criar Client `docmind-spa` (public, PKCE obrigatório)
- ⬜ Configurar custom claim: `tenant_id` = `${user.id}`
- ⬜ Configurar roles: `user`, `admin`
- ⬜ Habilitar brute force protection
- ⬜ Configurar política de senha (mínimo 12 chars, complexidade)
- ⬜ Exportar realm como `infra/keycloak/realm-export.json` (versionado)
- ⬜ Desabilitar endpoints desnecessários

#### 2.2 — Validação de Token na API (ASP.NET)

- ⬜ Middleware de validação JWT (`Microsoft.AspNetCore.Authentication.JwtBearer`)
- ⬜ Validação: issuer, audience, assinatura, expiração
- ⬜ Extração de `tenant_id` do claim → `ICurrentTenant` service
- ⬜ `ICurrentTenant` injetado no contexto do PostgreSQL (RLS)
- ⬜ Endpoint público: `GET /health`
- ⬜ Todos os outros endpoints requerem JWT válido

**Testes (TDD):**

- ⬜ Token válido → 200
- ⬜ Token expirado → 401
- ⬜ Token de outro issuer → 401
- ⬜ Token sem claim `tenant_id` → 403
- ⬜ Token com role errada → 403

#### 2.3 — Integração Angular

- ⬜ `angular-oauth2-oidc` com PKCE
- ⬜ Access token em memória (não em localStorage)
- ⬜ Refresh token em HttpOnly cookie
- ⬜ `AuthGuard` para rotas protegidas
- ⬜ Interceptor HTTP que injeta Bearer token
- ⬜ Tratamento de 401 → redirect para login
- ⬜ Silent refresh automático

### Critérios de Conclusão

- [ ] Login/logout funcionando no Angular
- [ ] API rejeita requisições sem token válido
- [ ] `tenant_id` disponível em toda a cadeia de processamento
- [ ] Testes de autenticação passando (unitários + integração)

---

## FASE 3 — Domínio e Persistência (PostgreSQL)

### Objetivos

- Modelagem de domínio rica (DDD lite)
- Schema com Row Level Security habilitado
- Migrações versionadas com EF Core

### Tarefas

#### 3.1 — Modelagem de Domínio

- ⬜ Entidades principais:
  - `Document` (id, tenant_id, filename, mime_type, size_bytes, storage_key, hash_sha256, status, created_at, updated_at)
  - `DocumentStatus` (enum: Received, Extracting, Embedding, Classifying, Processed, Failed)
  - `Label` (id, tenant_id, name, color, created_at)
  - `DocumentLabel` (document_id, label_id, confidence_score, assigned_by: AI/Human)
  - `ProcessingJob` (id, document_id, status, attempts, error_message, created_at, completed_at)
  - `AuditLog` (id, tenant_id, actor_id, action, resource_type, resource_id, metadata jsonb, created_at)
- ⬜ Value Objects: `FileHash`, `StorageKey`, `TenantId`
- ⬜ Domain Events: `DocumentUploaded`, `DocumentProcessed`, `DocumentFailed`

#### 3.2 — Schema PostgreSQL

- ⬜ Criar migrations com EF Core
- ⬜ Habilitar RLS em todas as tabelas com `tenant_id`
- ⬜ Políticas de RLS baseadas em `app.tenant_id` (session variable)
- ⬜ Índices:
  - `documents(tenant_id, status)` — listagem por tenant
  - `documents(hash_sha256)` — deduplicação
  - `audit_log(tenant_id, created_at DESC)` — queries de auditoria
- ⬜ Partition por range em `audit_log` (por mês) — preparação para volume futuro

#### 3.3 — Repositórios e Infraestrutura de Dados

- ⬜ `IDocumentRepository` com métodos:
  - `AddAsync`, `GetByIdAsync`, `ListByTenantAsync`, `UpdateStatusAsync`
- ⬜ `ILabelRepository`
- ⬜ `IAuditLogRepository`
- ⬜ Implementações com EF Core
- ⬜ `UnitOfWork` para transações
- ⬜ Configuração de `tenant_id` no interceptor do EF Core (antes de cada query)

**Testes (TDD):**

- ⬜ RLS bloqueia acesso cross-tenant (teste de integração com 2 tenants)
- ⬜ `GetByIdAsync` com id de outro tenant → retorna null (não erro)
- ⬜ Deduplicação por hash SHA-256
- ⬜ Domain events são disparados ao mudar status

### Critérios de Conclusão

- [ ] Migrations rodam sem erro em banco limpo
- [ ] RLS validado com testes de integração
- [ ] Todos os repositórios com cobertura de testes > 80%
- [ ] Nenhuma query com concatenação de string SQL

---

## FASE 4 — API de Upload (ASP.NET Core)

### Objetivos

- Upload seguro com validação rigorosa
- Integração com MinIO (criptografia server-side)
- Publicação de evento no RabbitMQ após armazenamento confirmado
- Rate limiting e proteção contra abuso

### Tarefas

#### 4.1 — Estrutura da API

- ⬜ Arquitetura: Vertical Slice (feature folders) ou Clean Architecture — decidir antes
- ⬜ Minimal APIs com endpoint groups
- ⬜ Global exception handler (sem stack trace em produção)
- ⬜ Problem Details (RFC 7807) para todos os erros
- ⬜ Structured logging com Serilog → JSON
- ⬜ Correlation ID em todas as requisições

#### 4.2 — Endpoint de Upload

- ⬜ `POST /api/v1/documents`
  - Aceita `multipart/form-data`
  - Validações (antes de qualquer I/O):
    - Tamanho ≤ 50MB
    - MIME type = `application/pdf`
    - Magic bytes do PDF (não confiar só no Content-Type)
    - Filename sanitizado (sem path traversal)
  - Fluxo:
    1. Calcular SHA-256 do stream → checar duplicata no banco
    2. Stream direto para MinIO (sem salvar em disco temporário)
    3. MinIO: server-side encryption (SSE-S3), bucket por tenant
    4. Salvar metadados no PostgreSQL (status: Received)
    5. Publicar `DocumentUploaded` no RabbitMQ
    6. Retornar `202 Accepted` com `{ jobId, documentId }`

- ⬜ `GET /api/v1/documents` — listar documentos do tenant
- ⬜ `GET /api/v1/documents/{id}` — detalhes + status
- ⬜ `GET /api/v1/documents/{id}/download` — URL pré-assinada MinIO (TTL: 15min)
- ⬜ `DELETE /api/v1/documents/{id}` — soft delete + remover do MinIO

#### 4.3 — Segurança do Upload

- ⬜ Rate limiting: 10 uploads/minuto por tenant (`RateLimiter` do ASP.NET)
- ⬜ Antivirus hook: integração com ClamAV (container separado) antes de persistir
- ⬜ Logging de auditoria: cada upload registrado em `AuditLog`
- ⬜ URLs pré-assinadas com escopo de tenant (não podem baixar arquivo de outro tenant)

#### 4.4 — Integração MinIO

- ⬜ `IStorageService` abstrai MinIO
- ⬜ Bucket naming: `tenant-{tenantId}` (criado automaticamente no primeiro upload)
- ⬜ Políticas de bucket: sem acesso público
- ⬜ Ciclo de vida: arquivos soft-deleted → expiram em 30 dias

**Testes (TDD):**

- ⬜ Upload de PDF válido → 202
- ⬜ Upload de arquivo > 50MB → 400
- ⬜ Upload de arquivo não-PDF (por magic bytes) → 400 mesmo com Content-Type falsificado
- ⬜ Upload duplicado (mesmo SHA-256) → 409 Conflict com link para original
- ⬜ Download com URL expirada → 410 Gone
- ⬜ Tenant A não consegue baixar arquivo do Tenant B (mesmo com ID correto)
- ⬜ Rate limit excedido → 429

### Critérios de Conclusão

- [ ] Todos os cenários BDD passando
- [ ] Nenhum arquivo salvo em disco temporário durante upload
- [ ] ClamAV integrado e testado com EICAR test file
- [ ] Performance: upload de 10MB em < 3s (benchmark documentado)

---

## FASE 5 — Worker de Processamento (Pipeline de IA)

### Objetivos

- Pipeline assíncrono resiliente com retry e dead letter queue
- Extração de texto de PDFs
- Geração de embeddings com bge-m3
- Classificação e geração de labels com Gemma 4
- Persistência em Qdrant e Neo4j

### Tarefas

#### 5.1 — Infraestrutura do Worker

- ⬜ `BackgroundService` com consumidor RabbitMQ (`MassTransit` ou `RabbitMQ.Client`)
- ⬜ Configuração de retry: 3 tentativas com exponential backoff
- ⬜ Dead Letter Queue: `document.failed` após 3 falhas
- ⬜ Idempotência: checar status do documento antes de processar
- ⬜ Graceful shutdown: terminar a mensagem em curso antes de parar
- ⬜ Health check: reporta se consumidor está ativo

#### 5.2 — Extração de Texto (PDF)

- ⬜ Biblioteca: `PdfPig` (open source, sem dependências nativas)
- ⬜ Estratégia:
  1. Tentar extração de texto nativo
  2. Se resultado vazio ou < 100 chars → fallback para LVM (Gemma 4 multimodal)
  3. Gemma 4 processa cada página como imagem para OCR
- ⬜ Sanitização do texto extraído (remover caracteres de controle, normalizar espaços)
- ⬜ Chunking: dividir texto em chunks de 512 tokens com overlap de 50 tokens

**Testes:**

- ⬜ PDF com texto nativo → extração correta
- ⬜ PDF escaneado (imagem) → fallback para LVM → texto extraído
- ⬜ PDF corrompido → erro capturado, status = Failed, mensagem na DLQ
- ⬜ Chunking: chunks com overlap correto, sem perda de conteúdo

#### 5.3 — Geração de Embeddings (bge-m3 via Ollama)

- ⬜ `IEmbeddingService` abstrai chamada ao Ollama
- ⬜ Processar cada chunk → vetor 1024 dimensões
- ⬜ Retry com backoff para falhas do Ollama
- ⬜ Persistir vetores no Qdrant:
  - Collection: `documents`
  - Payload: `{ tenant_id, document_id, chunk_index, chunk_text }`
  - Filtro por `tenant_id` obrigatório em todas as queries

**Testes:**

- ⬜ Embedding gerado tem dimensão correta (1024)
- ⬜ Busca semântica retorna documentos do tenant correto
- ⬜ Busca não vaza documentos de outros tenants

#### 5.4 — Classificação com Gemma 4

- ⬜ Prompt estruturado para classificação:
  - Categoria principal (ex.: Contrato, Relatório, Fatura, Técnico, Jurídico)
  - Labels secundárias (até 5)
  - Resumo de 2-3 frases
  - Idioma detectado
- ⬜ Resposta em JSON estruturado (schema validation)
- ⬜ Confidence score por label
- ⬜ Persistir labels no PostgreSQL com `assigned_by = 'AI'`
- ⬜ Publicar evento `DocumentProcessed`

**Testes:**

- ⬜ Classificação retorna JSON válido conforme schema
- ⬜ Labels com confidence < 0.5 não são persistidas
- ⬜ Falha no Gemma → retry → DLQ (não perde documento)

#### 5.5 — Performance do Pipeline

- ⬜ Benchmark: tempo total por documento (meta: < 30s para PDF de 10 páginas)
- ⬜ Paralelismo: processar múltiplos documentos simultâneos (prefetch count configurável)
- ⬜ Métricas: tempo por etapa expostos via `/metrics` (Prometheus format)

### Critérios de Conclusão

- [ ] Pipeline completo: upload → labels em < 30s (PDF 10 páginas)
- [ ] Documento corrompido não trava a fila
- [ ] DLQ acessível e monitorável
- [ ] Isolamento de tenant validado no Qdrant

---

## FASE 6 — Modelagem em Grafo (Neo4j)

### Objetivos

- Representar relações entre documentos, labels e temas
- Habilitar queries de descoberta ("documentos relacionados", "temas em comum")
- Aprender Cypher progressivamente

### Tarefas

#### 6.1 — Modelagem do Grafo

- ⬜ Nós:
  - `(:Tenant {id})`
  - `(:Document {id, title, created_at})`
  - `(:Label {name})`
  - `(:Topic {name})` — entidades extraídas (ex.: "LGPD", "NDA", "João Silva")
- ⬜ Relacionamentos:
  - `(:Tenant)-[:OWNS]->(:Document)`
  - `(:Document)-[:HAS_LABEL {confidence}]->(:Label)`
  - `(:Document)-[:MENTIONS]->(:Topic)`
  - `(:Document)-[:RELATED_TO {similarity_score}]->(:Document)`
- ⬜ Índices: `Document.id`, `Label.name`, `Topic.name`
- ⬜ Constraint: unicidade de `Document.id` por tenant

#### 6.2 — Criação de Relações

- ⬜ Ao processar documento: criar nó `Document` + relacionamentos com `Label`
- ⬜ Calcular similaridade coseno entre embeddings → criar `RELATED_TO` se score > 0.8
- ⬜ Extrair entidades nomeadas com Gemma 4 → criar nós `Topic`

#### 6.3 — Queries de Descoberta

- ⬜ Documentos relacionados a um documento:
  ```cypher
  MATCH (:Tenant {id: $tenantId})-[:OWNS]->(d:Document {id: $docId})
        -[:RELATED_TO]->(related:Document)
  RETURN related ORDER BY related.similarity_score DESC LIMIT 10
  ```
- ⬜ Documentos por label:
  ```cypher
  MATCH (:Tenant {id: $tenantId})-[:OWNS]->(d:Document)-[:HAS_LABEL]->(l:Label {name: $label})
  RETURN d
  ```
- ⬜ Tópicos mais mencionados por tenant

#### 6.4 — API para o Grafo

- ⬜ `GET /api/v1/documents/{id}/related` — documentos relacionados
- ⬜ `GET /api/v1/topics` — tópicos do tenant
- ⬜ `GET /api/v1/labels/{name}/documents` — documentos por label

---

## FASE 4-B — Busca Semântica (Semantic Kernel + Qdrant)

> Estende a API com capacidade de busca por similaridade e RAG (Retrieval-Augmented Generation).
> **Por que Semantic Kernel e não LlamaIndex?** LlamaIndex é Python/TypeScript — sem SDK C#. Semantic Kernel é o framework Microsoft para orquestração de IA em .NET, com conectores nativos para Ollama e Qdrant.

### Objetivos

- Endpoint de busca semântica por similaridade de vetores
- RAG: responder perguntas sobre documentos do tenant usando Gemma 4 + contexto recuperado
- Isolamento de tenant garantido em todas as queries de vetor

### Tarefas

#### 4-B.1 — Configuração do Semantic Kernel

- ⬜ Pacotes: `Microsoft.SemanticKernel`, `Microsoft.SemanticKernel.Connectors.Ollama`, `Microsoft.SemanticKernel.Connectors.Qdrant`
- ⬜ Registrar `Kernel` no DI com:
  - `OllamaTextEmbeddingGeneration` usando `bge-m3`
  - `OllamaChatCompletion` usando `gemma4`
  - `QdrantVectorStore` apontando para collection `documents`
- ⬜ `ISemanticSearchService` abstrai o SK para manter testabilidade

#### 4-B.2 — Endpoint de Busca por Similaridade

- ⬜ `POST /api/v1/search`
  - Body: `{ "query": "string", "top_k": 10, "min_score": 0.7, "labels": ["string"] }`
  - Fluxo:
    1. Gerar embedding da query com bge-m3
    2. Buscar no Qdrant com filtro `tenant_id = currentTenant` (obrigatório)
    3. Filtro adicional por labels (opcional)
    4. Retornar documentos com score de similaridade e trecho relevante
  - Response: `{ results: [{ documentId, title, score, excerpt, labels }] }`

#### 4-B.3 — Endpoint de RAG (Perguntas sobre documentos)

- ⬜ `POST /api/v1/search/ask`
  - Body: `{ "question": "string", "document_ids": ["string"] }` (document_ids opcional = escopo)
  - Fluxo:
    1. Busca semântica para recuperar chunks relevantes
    2. Monta prompt: `[contexto dos chunks] + [pergunta]`
    3. Gemma 4 gera resposta fundamentada no contexto
    4. Retorna resposta + referências (documentId, trecho usado)
  - Proteção: contexto limitado a documentos do tenant
  - Sem alucinação: se contexto vazio → "Não encontrei informações relevantes nos seus documentos"

#### 4-B.4 — Segurança e Performance

- ⬜ Rate limiting específico para search/ask: 30 req/min (custo de inferência)
- ⬜ Cache de embeddings de query (Redis ou in-memory com TTL de 5min) — mesma query não regera embedding
- ⬜ Timeout: 30s para RAG, 5s para busca pura
- ⬜ Audit log de todas as queries (sem logar o conteúdo da resposta do Gemma)

**Testes (TDD):**

- ⬜ Busca retorna apenas documentos do tenant correto
- ⬜ Query sem resultados relevantes (score < min_score) → lista vazia, não erro
- ⬜ RAG com contexto vazio → mensagem clara, não alucinação
- ⬜ Tenant A não consegue fazer RAG sobre documentos do Tenant B

### Critérios de Conclusão

- [ ] Busca semântica funcionando com isolamento de tenant
- [ ] RAG retorna respostas com referências rastreáveis
- [ ] Performance: busca < 500ms, RAG < 15s (sem cache)

---

## FASE 6 (continuação) — Queries de Grafo

- [ ] Isolamento de tenant validado (queries com `$tenantId` obrigatório)
- [ ] Documentos relacionados funcionando

---

## FASE 7 — Frontend (Angular)

### Objetivos

- SPA segura, acessível e responsiva
- Upload com progress bar e feedback em tempo real
- Exploração de documentos e grafo

### Tarefas

#### 7.1 — Setup e Estrutura

- ⬜ Angular 19+ com standalone components
- ⬜ PrimeNG ou Angular Material — decidir antes
- ⬜ `angular-oauth2-oidc` configurado com PKCE
- ⬜ Estrutura de módulos/features:
  - `auth/` — login, guards, interceptors
  - `documents/` — upload, listagem, detalhes
  - `explore/` — busca semântica, grafo visual
  - `shared/` — componentes reutilizáveis
- ⬜ Linting: ESLint + Prettier
- ⬜ Testes: Jest + Angular Testing Library

#### 7.2 — Autenticação

- ⬜ Tela de login (redirect para Keycloak)
- ⬜ Callback handler (PKCE)
- ⬜ `AuthGuard` em todas as rotas protegidas
- ⬜ Refresh silencioso automático
- ⬜ Logout com revogação de token

#### 7.3 — Upload de Documentos

- ⬜ Componente de upload com drag-and-drop
- ⬜ Validação client-side (tipo, tamanho) antes do envio
- ⬜ Progress bar com percentual real
- ⬜ Polling de status do job (`GET /documents/{id}/status`) até `Processed`
- ⬜ Exibição de labels geradas pela IA ao concluir
- ⬜ Tratamento de erros com mensagens claras (sem stack trace)

#### 7.4 — Listagem e Busca

- ⬜ Lista de documentos com filtro por label, data, status
- ⬜ Busca semântica (full-text + vetorial)
- ⬜ Visualização de detalhes: metadados, labels, documentos relacionados
- ⬜ Download via URL pré-assinada

#### 7.5 — Exploração do Grafo

- ⬜ Visualização do grafo com `vis.js` ou `cytoscape.js`
- ⬜ Nós clicáveis → abre documento
- ⬜ Filtro por label/tópico

#### 7.6 — Segurança do Frontend

- ⬜ Content Security Policy configurada (sem `unsafe-inline`)
- ⬜ Sem dados sensíveis em localStorage
- ⬜ Sanitização de inputs (Angular já faz por padrão, validar)
- ⬜ HTTPS apenas (redirect de HTTP)

### Critérios de Conclusão

- [ ] Upload completo com feedback visual
- [ ] Login/logout funcionando
- [ ] Busca semântica retornando resultados relevantes
- [ ] Lighthouse score > 80 (performance, acessibilidade, segurança)
- [ ] Testes unitários de componentes críticos passando

---

## FASE 8 — Observabilidade (OpenTelemetry)

> Pode ser desenvolvida em paralelo com as outras fases, começando na Fase 3.
> Filosofia: **um único pipeline de telemetria** (OTEL Collector) que alimenta todas as ferramentas de visualização.

### Arquitetura de Observabilidade

```
[API / Worker / Angular]
        │ OTLP (gRPC/HTTP)
        ▼
[OpenTelemetry Collector]
        │
        ├──► Prometheus ──► Grafana (métricas)
        ├──► Tempo       ──► Grafana (traces)
        └──► Loki        ──► Grafana (logs)
```

> Um único Grafana unifica métricas, traces e logs com correlação por Trace ID.

### Tarefas

#### 8.1 — OpenTelemetry Collector (Docker)

- ⬜ Serviço `otel-collector` com imagem `otel/opentelemetry-collector-contrib`
- ⬜ Configuração `otel-collector.yml`:
  - **Receivers:** OTLP gRPC (4317) + HTTP (4318)
  - **Processors:** `batch`, `memory_limiter`, `resource` (adicionar env/service tags)
  - **Exporters:** `prometheusremotewrite`, `otlp/tempo`, `loki`
- ⬜ Sem exposição de porta do Collector para fora da rede `net-internal`

#### 8.2 — Stack de Visualização (Docker)

- ⬜ `prometheus` — scrape de métricas
- ⬜ `tempo` — armazenamento de traces distribuídos
- ⬜ `loki` — agregação de logs
- ⬜ `grafana` — visualização unificada:
  - Datasources pré-configurados via provisioning (não configuração manual)
  - Dashboards como código em `infra/grafana/dashboards/*.json`
  - Dashboard: visão geral da API (latência, erros, throughput)
  - Dashboard: pipeline de processamento (fila, tempo por etapa)
  - Dashboard: busca semântica (latência, cache hit rate)

#### 8.3 — Instrumentação da API (ASP.NET)

- ⬜ Pacotes: `OpenTelemetry.Extensions.Hosting`, `OpenTelemetry.Instrumentation.AspNetCore`, `OpenTelemetry.Instrumentation.Http`, `OpenTelemetry.Instrumentation.EntityFrameworkCore`
- ⬜ Exportador OTLP apontando para o Collector
- ⬜ **Traces** automáticos:
  - Todas as requisições HTTP com `trace_id` e `span_id`
  - Queries EF Core instrumentadas
  - Chamadas HTTP para Ollama e MinIO
- ⬜ **Métricas** customizadas:
  - `docmind.documents.uploaded` (counter por tenant)
  - `docmind.processing.duration` (histogram: extração, embedding, classificação)
  - `docmind.search.latency` (histogram: busca pura vs RAG)
  - `docmind.queue.depth` (gauge: mensagens pendentes no RabbitMQ)
- ⬜ **Logs** estruturados com Serilog + sink OpenTelemetry:
  - Correlation automática: `trace_id` + `span_id` em cada log entry
  - Sem dados sensíveis: PII, tokens, connection strings
  - Log level: `Debug` em dev, `Warning` em prod
- ⬜ Correlation ID de entrada propagado como trace context (W3C TraceContext)

#### 8.4 — Instrumentação do Worker (.NET Worker Service)

- ⬜ Mesmos pacotes da API
- ⬜ `ActivitySource` customizado: `DocMind.Worker`
- ⬜ Spans por etapa do pipeline:
  - `document.extract-text` (com atributo: `document.id`, `pdf.pages`)
  - `document.embed` (com atributo: `chunk.count`, `model.name`)
  - `document.classify` (com atributo: `labels.count`, `model.name`)
- ⬜ Propagação de trace da mensagem RabbitMQ → Worker (W3C TraceContext em headers AMQP)

#### 8.5 — Instrumentação do Frontend (Angular)

- ⬜ Pacote: `@opentelemetry/sdk-web`, `@opentelemetry/instrumentation-fetch`, `@opentelemetry/instrumentation-xml-http-request`
- ⬜ Exportador OTLP/HTTP para o Collector (via endpoint público — separado do internal)
- ⬜ Traces automáticos de navegação e chamadas HTTP
- ⬜ Sem dados sensíveis exportados do browser (tokens, conteúdo de arquivo)

#### 8.6 — Health Checks

- ⬜ `GET /health` — liveness (API está viva)
- ⬜ `GET /health/ready` — readiness (PostgreSQL, RabbitMQ, MinIO, Qdrant acessíveis)
- ⬜ Health checks expostos no Grafana (endpoint scraping)

#### 8.7 — Alertas

- ⬜ Alertas configurados em Grafana (arquivo `infra/grafana/alerts/*.yml`):
  - DLQ com > 0 mensagens por > 5min
  - Tempo de processamento médio > 60s
  - Taxa de erro da API > 5% em 5min
  - Memória do Ollama > 90%

#### 8.8 — Qualidade de Código

- ⬜ SonarQube (self-hosted, Docker) integrado ao CI
- ⬜ Cobertura mínima de testes: 75%
- ⬜ Sem code smells bloqueantes antes de cada fase concluída
- ⬜ Quality gate bloqueia merge se cobertura cair

### Critérios de Conclusão

- [ ] Trace completo visível no Grafana: request Angular → API → Worker → Ollama
- [ ] Dashboards funcionando sem configuração manual
- [ ] Log de erro correlacionado com trace (clicar no trace_id abre o log)
- [ ] Alertas disparando corretamente em cenários de teste

---

## FASE 9 — Documentação como Código (C4 Model)

> Documentação vive no repositório, evolui com o código e é gerada automaticamente.
> Filosofia: **diagramas como código** — nunca screenshots, nunca ferramentas com lock-in, sempre versionados.

### Por que C4 Model?

- 4 níveis de abstração progressiva: Context → Container → Component → Code
- Ferramentas open source: `Structurizr DSL` (gratuito, self-hosted) ou `PlantUML` com extensão C4
- Renderização automática em CI → HTML/SVG versionados
- Alinhado com a abordagem "Documentation as Code" (docs junto ao código, nunca separados)

### Tarefas

#### 9.1 — Tooling de Documentação

- ⬜ Escolha de ferramenta (uma das duas):
  - **Opção A:** `Structurizr Lite` (Docker, self-hosted, DSL própria, UI interativa)
  - **Opção B:** `PlantUML` + extensão C4 (mais simples, sem servidor, renderiza em CI)
  - **Recomendação:** Structurizr Lite — DSL expressiva, UI navegável, exporta SVG/PNG
- ⬜ Serviço `structurizr` no Docker Compose (porta interna, dev only)
- ⬜ Diretório `docs/architecture/` com todos os arquivos DSL
- ⬜ CI gera SVGs e publica como artefato (GitHub Pages ou GitLab Pages)

#### 9.2 — Nível 1: Context Diagram

- ⬜ Atores: `Usuário Final`, `Administrador`
- ⬜ Sistema principal: `DocMind`
- ⬜ Sistemas externos: `Ollama` (IA), `Keycloak` (Auth)
- ⬜ Relações: quem usa o quê e para quê

#### 9.3 — Nível 2: Container Diagram

- ⬜ Containers:
  - Angular SPA
  - ASP.NET Core API
  - .NET Worker Service
  - Keycloak
  - PostgreSQL, MinIO, RabbitMQ, Qdrant, Neo4j
  - Ollama (bge-m3 + Gemma 4)
  - OpenTelemetry Collector + Grafana Stack
- ⬜ Protocolos entre containers (HTTPS, AMQP, gRPC, OTLP)

#### 9.4 — Nível 3: Component Diagram

- ⬜ Componentes da API:
  - Upload Feature, Search Feature, Documents Feature
  - Auth Middleware, Tenant Context, Storage Service
- ⬜ Componentes do Worker:
  - Text Extractor, Embedding Service, Classifier, Graph Indexer
- ⬜ Componentes do Frontend:
  - Auth Module, Documents Module, Explore Module

#### 9.5 — ADRs (Architecture Decision Records)

- ⬜ Diretório `docs/decisions/` com ADRs em Markdown
- ⬜ Template padrão: `ADR-NNNN-titulo.md` com campos:
  - Status (Proposed / Accepted / Deprecated / Superseded)
  - Contexto, Decisão, Consequências
- ⬜ ADRs a criar (um por decisão relevante já tomada):
  - `ADR-0001` — Self-hosted com Docker (vs cloud managed)
  - `ADR-0002` — Keycloak como IdP (vs WSO2)
  - `ADR-0003` — bge-m3 para embeddings (vs Gemma generativo)
  - `ADR-0004` — Semantic Kernel para RAG (vs LlamaIndex Python)
  - `ADR-0005` — Grafana Stack para observabilidade (vs SigNoz)
  - `ADR-0006` — Neo4j Community com isolamento por tenant_id (vs multi-db)
  - `ADR-0007` — RabbitMQ + MassTransit (vs Kafka)

#### 9.6 — README e Docs Operacionais

- ⬜ `README.md`: pré-requisitos, `make setup`, `make up`, acesso aos serviços
- ⬜ `docs/runbooks/` — procedimentos operacionais:
  - Como reprocessar documento na DLQ
  - Como rotacionar chaves do MinIO
  - Como fazer backup dos volumes Docker
  - Como escalar o Ollama para GPU

#### 9.7 — Integração com CI

- ⬜ Pipeline valida que DSL Structurizr é válida (sem renderizar)
- ⬜ Pipeline gera SVGs e os comita em `docs/generated/` (ou publica em Pages)
- ⬜ ADRs sem status definido bloqueiam merge (lint no CI)

### Critérios de Conclusão

- [ ] Todos os 4 níveis C4 renderizando sem erro
- [ ] ADRs criadas para todas as decisões arquiteturais já tomadas
- [ ] Diagrama de containers reflete o docker-compose atual (validação visual)
- [ ] Runbooks cobrem os cenários de falha mais prováveis

---

## Dependências entre Fases

```
FASE 0-A (Repositório + Hooks + TruffleHog)
    └── FASE 0 (Threat Model + OWASP)
            └── FASE 1 (Infraestrutura Docker)
                    ├── FASE 2 (Keycloak + Auth)
                    │       ├── FASE 3 (Domínio + PostgreSQL)
                    │       │       └── FASE 4 (API Upload + MinIO)
                    │       │               ├── FASE 4-B (Busca Semântica + SK)
                    │       │               └── FASE 5 (Worker IA + RabbitMQ)
                    │       │                       └── FASE 6 (Neo4j + Grafo)
                    │       └── FASE 7 (Angular) ← inicia após FASE 2 + FASE 4
                    ├── FASE 8 (OpenTelemetry) ← paralela a partir da FASE 3
                    └── FASE 9 (C4 + ADRs)    ← paralela desde o início
```

> **FASE 9 começa no dia 1:** os ADRs documentam decisões já tomadas. O diagrama C4 Context pode ser feito antes de qualquer código.

---

## Definição de "Pronto" (DoD Global)

Uma fase só é marcada ✅ quando:

1. Todos os itens da fase estão ✅
2. Testes escritos **antes** da implementação (TDD)
3. Cobertura de testes ≥ 75% na área modificada
4. Threat model da fase revisado e sem riscos abertos
5. Nenhum segredo hardcoded no código
6. Structured logging adicionado aos novos fluxos
7. Code review realizado (mesmo que solo: revisão após 24h)
8. Documentação de API atualizada (se aplicável)

---

## Métricas de Performance (Baseline)

| Operação                       | Meta    | Crítico (falha) |
| ------------------------------ | ------- | --------------- |
| Upload de PDF 10MB             | < 3s    | > 10s           |
| Pipeline completo (10 páginas) | < 30s   | > 120s          |
| Busca semântica                | < 500ms | > 2s            |
| Login (redirect + token)       | < 2s    | > 5s            |
| Listagem de documentos         | < 200ms | > 1s            |

---

_Documento vivo — atualizar status das tarefas conforme progresso._
_Última atualização: 2026-04-16_
