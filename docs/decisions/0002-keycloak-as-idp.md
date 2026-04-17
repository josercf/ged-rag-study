# ADR-0002 — Keycloak como Identity Provider

- **Status:** Accepted
- **Data:** 2026-04-16
- **Tomadores de decisão:** José Romualdo
- **Fase relacionada:** FASE 2 do PLANNING.md

## Contexto

O DocMind é multi-tenant (usuário = tenant) e precisa de:

- OIDC/OAuth2 compliant para integração com SPA Angular e API .NET
- JWT com claims customizadas (propagação de `tenant_id`)
- Proteção contra força bruta, política de senha configurável
- Self-hosted alinhado com ADR-0001
- Imagem Docker oficial, mantida ativamente

## Decisão

Usar **Keycloak** (Red Hat) como único Identity Provider. Realm único `docmind`,
com clients separados para API (confidential) e SPA (public com PKCE).

## Alternativas Consideradas

| Opção                               | Prós                                | Contras                                                    | Por que não                      |
| ----------------------------------- | ----------------------------------- | ---------------------------------------------------------- | -------------------------------- |
| WSO2 Identity Server                | Enterprise-grade, federação robusta | Imagem 3× maior, config verbosa, curva íngreme             | Canhão para formiga neste escopo |
| Auth0 / Okta                        | Zero ops, UX polida                 | SaaS — dados de autenticação em terceiro; custo recorrente | Viola ADR-0001                   |
| Authentik                           | Moderno, UI agradável               | Comunidade menor que Keycloak, menos docs .NET             | Menos material de aprendizagem   |
| Identity próprio (ASP.NET Identity) | Controle total                      | Reinventar MFA, SSO, social login — tempo perdido          | Não agrega valor de produto      |

## Consequências

### Positivas

- OIDC + PKCE out-of-the-box
- Exporta config do realm como JSON versionado (`infra/keycloak/realm-export.json`)
- Integração .NET madura via `Microsoft.AspNetCore.Authentication.JwtBearer`
- Admin Console visual para debug em dev

### Negativas / Trade-offs aceitos

- Mais um container consumindo memória (~512MB em idle)
- Requer PostgreSQL dedicado (ou compartilhado) para persistência do Keycloak

### Mitigações de risco

- Import/Export do realm versionado garante reprodutibilidade
- Bruteforce protection e política de senha configuradas desde o início (ver `security-requirements.md`)

## Referências

- Keycloak docs: https://www.keycloak.org/documentation
- RFC 7636 (PKCE): https://datatracker.ietf.org/doc/html/rfc7636
