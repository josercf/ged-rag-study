# OWASP Top 10 (2021) — Mapeamento de Controles

Rastreamento de como o DocMind endereça cada categoria do [OWASP Top 10](https://owasp.org/Top10/).
Cada linha referencia o ID de [`security-requirements.md`](security-requirements.md) e a ADR/fase relevante.

## A01:2021 — Broken Access Control

**Ameaça:** acesso a recursos ou operações além do permitido.

| Controle                                                                | Referência        |
| ----------------------------------------------------------------------- | ----------------- |
| JWT validado em toda requisição (exceto `/health`)                      | AUTH-01           |
| `tenant_id` extraído do token, nunca do cliente                         | AUTZ-01           |
| RLS no PostgreSQL para todas as tabelas com `tenant_id`                 | AUTZ-02, AUTZ-03  |
| Filtro de `tenant_id` obrigatório no Qdrant                             | AUTZ-04           |
| Queries Cypher começam por `MATCH (:Tenant {id: $tenantId})`            | AUTZ-05, ADR-0006 |
| URLs pré-assinadas MinIO restritas ao bucket do tenant                  | AUTZ-06           |
| Roles validadas em endpoints `admin`                                    | DF4               |
| **Testes de integração** tentam acesso cross-tenant e esperam 404/vazio | FASE 3/5/6        |

## A02:2021 — Cryptographic Failures

**Ameaça:** dados sensíveis expostos por criptografia ausente ou fraca.

| Controle                                                   | Referência    |
| ---------------------------------------------------------- | ------------- |
| TLS 1.3 obrigatório em trânsito externo                    | CRY-01, UP-06 |
| SSE-S3 (AES-256) em repouso no MinIO                       | CRY-02, UP-05 |
| Volume PostgreSQL em disco cifrado do host                 | CRY-03        |
| Segredos em env vars (não em código)                       | CRY-05        |
| Senhas no Keycloak armazenadas com PBKDF2/Argon2 (default) | AUTH-08       |
| Assinatura JWT com RS256 (chave assimétrica)               | DF4           |

## A03:2021 — Injection

**Ameaça:** SQL/NoSQL/LDAP/OS command injection.

| Controle                                                       | Referência |
| -------------------------------------------------------------- | ---------- |
| EF Core com queries parametrizadas; zero concatenação SQL      | FASE 3     |
| Cypher com parâmetros (`$tenantId`, `$docId`)                  | FASE 6     |
| Filtros Qdrant via builder tipado (sem string interpolation)   | FASE 4-B   |
| Input validation em DTOs (FluentValidation ou DataAnnotations) | FASE 4     |
| CSP restritivo no frontend (previne XSS)                       | HDR-01     |
| Sanitização de filename no upload                              | UP-03      |

## A04:2021 — Insecure Design

**Ameaça:** falhas arquiteturais que mitigação técnica não corrige.

| Controle                                                              | Referência                                             |
| --------------------------------------------------------------------- | ------------------------------------------------------ |
| Threat modeling STRIDE antes de cada fase                             | [`threat-model.md`](threat-model.md)                   |
| ADRs documentam decisões com trade-offs                               | [`../decisions/README.md`](../decisions/README.md)     |
| Requisitos de segurança precedem implementação (AUTH-_, AUTZ-_, etc.) | [`security-requirements.md`](security-requirements.md) |
| Dependency Rule do domínio (Clean Architecture)                       | PLANNING FASE 3                                        |
| TDD obrigatório: testes de segurança acompanham código                | CONTRIBUTING.md                                        |

## A05:2021 — Security Misconfiguration

**Ameaça:** defaults inseguros, headers ausentes, verbose errors.

| Controle                                                                        | Referência   |
| ------------------------------------------------------------------------------- | ------------ |
| Nenhum default inseguro em `.env.example` (todos marcados `change-me`)          | FASE 0-A     |
| Keycloak em modo `production` (sem `-dev`)                                      | FASE 2       |
| RabbitMQ sem usuário `guest`                                                    | FASE 1       |
| Containers com `no-new-privileges: true`, não-root, `read_only` quando possível | OPS-01/02/03 |
| Portas de banco não expostas a `0.0.0.0`                                        | OPS-04       |
| Segurança de headers HTTP configurada (CSP, HSTS, X-Frame-Options)              | HDR-01/02/04 |
| Exception handler global: **nunca** stack trace em produção                     | FASE 4       |

## A06:2021 — Vulnerable and Outdated Components

**Ameaça:** dependências com CVEs conhecidos.

| Controle                                                                    | Referência |
| --------------------------------------------------------------------------- | ---------- |
| Lockfiles commitados (`package-lock.json`, `packages.lock.json`)            | DEP-01     |
| Dependabot/Renovate ativos                                                  | DEP-02     |
| CI roda `dotnet list package --vulnerable` e `npm audit --audit-level=high` | DEP-03     |
| Imagens Docker com tag específica (não `latest`)                            | DEP-04     |

## A07:2021 — Identification and Authentication Failures

**Ameaça:** login fraco, sessões mal gerenciadas.

| Controle                                            | Referência |
| --------------------------------------------------- | ---------- |
| Keycloak gerencia autenticação (não código próprio) | ADR-0002   |
| Política de senha: min 12 chars + complexidade      | AUTH-08    |
| Brute force protection ativa                        | AUTH-07    |
| MFA obrigatória para admin                          | AUTH-09    |
| Access token curto (15min) + refresh                | AUTH-02/03 |
| PKCE obrigatório no fluxo da SPA                    | AUTH-04    |

## A08:2021 — Software and Data Integrity Failures

**Ameaça:** CI/CD comprometido, desserialização insegura, deps sem verificação.

| Controle                                                                 | Referência      |
| ------------------------------------------------------------------------ | --------------- |
| SHA-256 do arquivo calculado no upload e validado no worker              | UP-04, DF1      |
| Mensagens RabbitMQ: contrato mínimo (apenas IDs); worker revalida via DB | DF2             |
| CI protegido: branch protection em `main`, PR obrigatório                | CONTRIBUTING.md |
| TruffleHog em 3 camadas (pre-commit, pre-push, CI)                       | FASE 0-A        |
| Imagens Docker verificadas por digest em produção (futuro)               | DEP-04 ext.     |

## A09:2021 — Security Logging and Monitoring Failures

**Ameaça:** ataque invisível por ausência/má qualidade de logs.

| Controle                                                             | Referência |
| -------------------------------------------------------------------- | ---------- |
| Audit log em PostgreSQL para todas as ações que mudam estado         | AUD-01     |
| Audit log retido 365 dias, particionado                              | AUD-02     |
| Logs estruturados JSON com correlation ID                            | AUD-03/04  |
| Logs nunca contêm: token, senha, content de documento                | AUD-03     |
| Métricas Prometheus expostas: requests, errors, latências            | FASE 8     |
| Traces distribuídos correlacionados com logs (Grafana)               | FASE 8     |
| Alertas configurados: DLQ > 0, error rate > 5%, saturação de memória | FASE 8     |

## A10:2021 — Server-Side Request Forgery (SSRF)

**Ameaça:** servidor faz requisição a URL controlada por atacante.

| Controle                                                                                | Referência    |
| --------------------------------------------------------------------------------------- | ------------- |
| Endpoints que aceitam URL externa: **nenhum no escopo atual**                           | N/A           |
| Chamadas de saída restritas a hosts conhecidos (Ollama, Keycloak JWKS) via configuração | FASE 4        |
| Rede `net-ai` isolada: apenas API/Worker acessam Ollama                                 | FASE 1, DF2   |
| Ao adicionar integração externa futura: validação whitelist de hosts obrigatória        | Revisão em PR |

## Auditoria

- **Revisão semestral** desta checklist contra o estado real do código
- **CI bloqueia merge** se algum teste de segurança automatizado falhar
- **Cada ADR nova** revisa se toca alguma das 10 categorias
