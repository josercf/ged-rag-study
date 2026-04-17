# Requisitos de Segurança — DocMind

Requisitos **não-funcionais** de segurança. Tratados como requisitos de produto:
cada um vira cenário BDD e/ou teste automatizado em alguma fase.

## 1. Autenticação e Sessão

| #       | Requisito                                                                 | Implementação                                                       | Fase  |
| ------- | ------------------------------------------------------------------------- | ------------------------------------------------------------------- | ----- |
| AUTH-01 | Toda requisição (exceto `/health`) exige JWT válido emitido pelo Keycloak | Middleware `JwtBearer` com validação de issuer/audience/signature   | 2     |
| AUTH-02 | Access token TTL = 15 minutos                                             | Configuração do client Keycloak                                     | 2     |
| AUTH-03 | Refresh token TTL = 24 horas                                              | Configuração do client Keycloak                                     | 2     |
| AUTH-04 | SPA usa OAuth2 Authorization Code com **PKCE obrigatório**                | `angular-oauth2-oidc` configurado, client `docmind-spa` como public | 2 / 7 |
| AUTH-05 | Access token **nunca** em `localStorage`                                  | Armazenado em memória do Angular                                    | 7     |
| AUTH-06 | Refresh token em cookie `HttpOnly`, `Secure`, `SameSite=Strict`           | Keycloak + proxy reverso                                            | 2 / 7 |
| AUTH-07 | Brute force protection: lock após 5 falhas em 5 min                       | Configuração nativa do Keycloak                                     | 2     |
| AUTH-08 | Senha mínima 12 caracteres, complexidade (upper+lower+digit+symbol)       | Policy do Keycloak                                                  | 2     |
| AUTH-09 | MFA obrigatória para role `realm-admin`                                   | Configurado no Keycloak                                             | 2     |

## 2. Autorização e Multi-Tenant

| #       | Requisito                                                                 | Implementação                                                   | Fase    |
| ------- | ------------------------------------------------------------------------- | --------------------------------------------------------------- | ------- |
| AUTZ-01 | `tenant_id` é extraído **apenas do JWT** — nunca do corpo ou query string | Service `ICurrentTenant`                                        | 2 / 3   |
| AUTZ-02 | Todas as tabelas com dados de tenant têm RLS habilitado no PostgreSQL     | Migration EF Core cria policies                                 | 3       |
| AUTZ-03 | Sessão de banco define `SET app.tenant_id` antes de qualquer query        | Interceptor EF Core                                             | 3       |
| AUTZ-04 | Todas as collections Qdrant filtram por `tenant_id` no payload            | Filtro obrigatório em `IVectorStore` wrapper                    | 5 / 4-B |
| AUTZ-05 | Todas as queries Cypher começam com `MATCH (:Tenant {id: $tenantId})`     | Convenção + code review                                         | 6       |
| AUTZ-06 | URLs pré-assinadas do MinIO escopadas ao bucket do tenant                 | `IStorageService` assina apenas para `tenant-{currentTenantId}` | 4       |

## 3. Upload e Armazenamento

| #     | Requisito                                                            | Implementação                                           | Fase  |
| ----- | -------------------------------------------------------------------- | ------------------------------------------------------- | ----- |
| UP-01 | Tamanho máximo de arquivo: **50 MB**                                 | Validação na API + limite nginx/reverse proxy           | 4     |
| UP-02 | MIME type permitido: **apenas `application/pdf`**                    | Validação por Content-Type **e** magic bytes (`%PDF-`)  | 4     |
| UP-03 | Filename sanitizado — sem path traversal, sem caracteres de controle | Função `SanitizeFilename` com whitelist                 | 4     |
| UP-04 | SHA-256 calculado no upload; duplicatas rejeitadas                   | 409 Conflict com link para original                     | 4     |
| UP-05 | SSE-S3 obrigatório no MinIO (AES-256 em repouso)                     | Config MinIO + `PutObject` com header apropriado        | 1 / 4 |
| UP-06 | TLS 1.3 em todo tráfego externo                                      | Reverse proxy nginx com certificado válido              | 1     |
| UP-07 | Streaming do upload direto para MinIO (sem disco temporário)         | `Stream.CopyToAsync` sem buffer completo                | 4     |
| UP-08 | Scan antivírus antes de persistir (ClamAV)                           | Container ClamAV, integração opcional (flag de feature) | 4     |

## 4. Rate Limiting e DoS

| #     | Requisito                                                   | Implementação                                         | Fase |
| ----- | ----------------------------------------------------------- | ----------------------------------------------------- | ---- |
| RL-01 | Upload: 10 requisições/min/tenant                           | `RateLimiter` do ASP.NET, partition key = `tenant_id` | 4    |
| RL-02 | Busca semântica: 30 requisições/min/tenant                  | Mesmo mecanismo                                       | 4-B  |
| RL-03 | RAG (`/search/ask`): timeout 30s                            | Cancellation token + `HttpClient.Timeout`             | 4-B  |
| RL-04 | `top_k` em search limitado a 50                             | Validação no DTO                                      | 4-B  |
| RL-05 | Prefetch count do worker limitado (evita consumer engasgar) | Config MassTransit                                    | 5    |

## 5. Audit e Logging

| #      | Requisito                                                                      | Implementação                                    | Fase |
| ------ | ------------------------------------------------------------------------------ | ------------------------------------------------ | ---- |
| AUD-01 | Toda ação que muda estado gera entrada em `audit_log`                          | Interceptor EF Core + eventos de domínio         | 3    |
| AUD-02 | `audit_log` retido por 365 dias (particionado por mês)                         | Partição declarativa PostgreSQL                  | 3    |
| AUD-03 | Logs estruturados JSON; proibido logar: token, senha, content de documento     | Serilog com enricher que filtra campos sensíveis | 8    |
| AUD-04 | Correlation ID (`trace_id`) em todo log e resposta HTTP (`traceparent` header) | W3C TraceContext via OTEL                        | 8    |

## 6. Criptografia

| #      | Requisito                                                                        | Implementação                                         | Fase    |
| ------ | -------------------------------------------------------------------------------- | ----------------------------------------------------- | ------- |
| CRY-01 | **Em trânsito:** TLS 1.3 externo; TLS ou mTLS em `net-internal` quando suportado | nginx + configurações por container                   | 1       |
| CRY-02 | **Em repouso (MinIO):** SSE-S3 com AES-256                                       | Config do MinIO                                       | 1       |
| CRY-03 | **Em repouso (Postgres):** volume em disco cifrado do host                       | Responsabilidade do admin (documentado em runbook)    | 1       |
| CRY-04 | Segredos **nunca** em código ou logs                                             | TruffleHog em 3 camadas (local/CI); Serilog filtering | 0-A / 8 |
| CRY-05 | Credenciais de serviço via env vars, rotação documentada                         | `.env` + runbook de rotação                           | 1       |

## 7. Headers e CORS

| #      | Requisito                                                                     | Implementação                           | Fase  |
| ------ | ----------------------------------------------------------------------------- | --------------------------------------- | ----- |
| HDR-01 | `Content-Security-Policy` restritivo (sem `unsafe-inline`, sem `unsafe-eval`) | Middleware na API + meta tag no Angular | 4 / 7 |
| HDR-02 | `Strict-Transport-Security: max-age=31536000; includeSubDomains`              | nginx / middleware                      | 1     |
| HDR-03 | `X-Content-Type-Options: nosniff`                                             | Middleware                              | 4     |
| HDR-04 | `X-Frame-Options: DENY`                                                       | Middleware                              | 4     |
| HDR-05 | CORS: origem única do SPA                                                     | Config ASP.NET                          | 4     |

## 8. Dependências e Build

| #      | Requisito                                                        | Implementação                                    | Fase     |
| ------ | ---------------------------------------------------------------- | ------------------------------------------------ | -------- |
| DEP-01 | Lockfiles commitados (`package-lock.json`, `packages.lock.json`) | Flag `--locked-mode` no restore                  | 0-A      |
| DEP-02 | Dependabot / Renovate ativo                                      | `.github/dependabot.yml` (criado em fase futura) | 0-A ext. |
| DEP-03 | CVEs `high`/`critical` bloqueiam build                           | `dotnet list package --vulnerable` no CI         | 0-A ext. |
| DEP-04 | Imagens Docker com tag específica (sem `latest` em produção)     | Revisão em PR                                    | 1        |

## 9. Operacional

| #      | Requisito                                                     | Implementação                             | Fase        |
| ------ | ------------------------------------------------------------- | ----------------------------------------- | ----------- |
| OPS-01 | Containers rodam como usuário não-root                        | `user: 1000:1000` ou imagem configurada   | 1           |
| OPS-02 | `read_only: true` em containers stateless                     | Config compose                            | 1           |
| OPS-03 | `no-new-privileges: true` em todos containers                 | Config compose                            | 1           |
| OPS-04 | Nenhuma porta de banco exposta a `0.0.0.0`                    | Bind em `127.0.0.1` ou só em rede interna | 1           |
| OPS-05 | Backup diário de volumes críticos (Postgres, MinIO, Keycloak) | Runbook + cron no host                    | 1 / runbook |
| OPS-06 | Rotação de logs (prevenir enchimento de disco)                | Loki retention + compose `logging` driver | 8           |

## Verificação

Cada requisito vira:

- **Um cenário BDD** (para comportamento observável)
- **Um teste automatizado** (unit ou integration)
- **Um item na checklist de PR** (para requisitos estáticos como CSP headers)

Requisitos sem cobertura automatizada **devem** aparecer na auditoria manual semestral.
