# ADR-0009 — Stack mínimo para a SPA Angular

- **Status:** Accepted
- **Data:** 2026-04-17
- **Tomadores de decisão:** José Romualdo
- **Fase relacionada:** FASE 7 do PLANNING.md

## Contexto

FASE 7 entrega uma SPA Angular com 4 telas (lista, upload, detalhes, busca+RAG)
e autenticação Keycloak. O planejamento inicial listou PrimeNG como biblioteca
de UI e mencionou Jest como alternativa ao Karma. Na execução, questionamos:

- PrimeNG adiciona ~150KB gzip + complexidade de theming; temos poucos
  componentes e o design visual ainda não é requisito
- Jest exigiria migração do setup padrão do Angular 19 (Karma+Jasmine), que
  já funciona fora-da-caixa

## Decisão

1. **Sem PrimeNG no MVP** — HTML + CSS nativos com @if/@for blocks do Angular 19
2. **Karma + Jasmine** (default do `ng new`) — sem migrar para Jest
3. **angular-oauth2-oidc** para Keycloak (única dependência não-padrão do Angular)
4. **sessionStorage** para access token (default do OAuthService) em vez de
   HttpOnly cookie — com plano documentado para migrar quando tivermos BFF/proxy

## Alternativas Consideradas

| Área          | Escolha                  | Alternativas descartadas      | Motivo                                                   |
| ------------- | ------------------------ | ----------------------------- | -------------------------------------------------------- |
| UI lib        | Nenhuma                  | PrimeNG, Angular Material     | Poucas telas; design pode evoluir                        |
| Test runner   | Karma+Jasmine            | Jest (@analogjs/vitest)       | Default do scaffold; migrar é custo sem ganho agora      |
| OIDC client   | angular-oauth2-oidc      | oidc-client-ts puro, MSAL     | Maior ecossistema Angular, mantido                       |
| Token storage | sessionStorage (default) | HttpOnly cookie, memória pura | BFF/proxy ainda não existe; documentado para FASE futura |

## Consequências

### Positivas

- Bundle inicial < 100KB (lazy chunks < 10KB por feature, exceto search com 226KB devido a FormsModule)
- Zero config de theme/tokens de design — telas simples em CSS nativo
- Build/test rodam sem setup extra em `make frontend-build`/`frontend-test`

### Negativas / Trade-offs aceitos

- Se a demanda de componentes crescer (tabelas complexas, drag-and-drop rico,
  date pickers), vamos querer uma UI lib — **PrimeNG continua sendo primeiro
  candidato** pela cobertura
- sessionStorage é vulnerável a XSS; Angular sanitiza templates por padrão
  e CSP restritiva (HDR-01) mitiga; o ideal ainda é HttpOnly cookie

### Mitigações de risco

- `AuthService.accessToken()` é o único ponto que lê o token — substituir
  storage é mudança de 5 linhas
- CSP meta tag no `index.html` será adicionada junto com nginx reverse proxy
  (fase futura) — hoje falta esse ajuste

## Referências

- PLANNING.md — FASE 7
- angular-oauth2-oidc: https://github.com/manfredsteyer/angular-oauth2-oidc
- Angular 19 control flow: https://angular.dev/guide/templates/control-flow
