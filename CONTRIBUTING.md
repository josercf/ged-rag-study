# Contribuindo com o DocMind

## Convenções de Branch

Formato: `<tipo>/<fase>-<descricao-curta>`

Exemplos:

- `feat/fase4-upload-endpoint`
- `fix/fase5-worker-retry-backoff`
- `chore/fase0a-husky-setup`
- `docs/fase9-adr-keycloak`

Tipos permitidos: `feat`, `fix`, `chore`, `docs`, `test`, `refactor`, `perf`, `ci`.

`main` é protegida: exige PR com revisão e CI verde.

## Conventional Commits

Todo commit obrigatoriamente segue [Conventional Commits](https://www.conventionalcommits.org/):

```
<type>(<scope>): <descrição curta no imperativo>

[corpo opcional explicando o "por quê"]

[rodapé opcional: BREAKING CHANGE, refs, etc.]
```

### Tipos Aceitos

| Tipo       | Uso                                          |
| ---------- | -------------------------------------------- |
| `feat`     | Nova funcionalidade                          |
| `fix`      | Correção de bug                              |
| `chore`    | Tarefa de manutenção (sem mudança funcional) |
| `docs`     | Apenas documentação                          |
| `test`     | Apenas testes                                |
| `refactor` | Refatoração sem mudança funcional            |
| `perf`     | Melhoria de performance                      |
| `ci`       | Mudança em pipeline de CI                    |

### Exemplos

```
feat(api): add document upload endpoint

- Integra MinIO com server-side encryption
- Valida magic bytes do PDF antes de persistir
- Publica DocumentUploaded no RabbitMQ
```

```
fix(worker): handle corrupted PDF gracefully

Antes, PDF corrompido travava o consumer. Agora vai para DLQ
após 3 tentativas com exponential backoff.
```

## Pull Requests

1. Abra PR contra `main`
2. Vincule à fase correspondente no `PLANNING.md`
3. Descreva o threat model caso a mudança toque segurança
4. Aguarde todos os checks do CI passarem (secrets scan, build, testes, lint)
5. Requer 1 aprovação para merge

## Testes (TDD Obrigatório)

- Testes escritos **antes** da implementação
- Cobertura mínima: 75% na área modificada
- Testes unitários: `Category=Unit` — rápidos, rodam no pre-push
- Testes de integração: `Category=Integration` — podem requerer Docker

## Code Review

Foco nos 7 princípios:

1. **Safety** — não introduz vulnerabilidade
2. **Threat Model** — mudança revisada sob STRIDE quando aplicável
3. **TDD/BDD** — testes acompanham a mudança
4. **Performance** — sem regressão em benchmarks existentes
5. **Software Engineering** — respeita a Dependency Rule
6. **Clean Code** — nomes claros, funções pequenas, sem comentários óbvios
7. **Best Practices** — segue padrões do stack (ASP.NET, Angular)

## Hooks Locais

Instalados automaticamente por `make setup`. Se um hook falhar:

- **Não use `--no-verify`** para contornar
- Entenda a causa e corrija
- Se um hook estiver errado, abra PR para corrigi-lo

## Segredos

Qualquer suspeita de vazamento de segredo:

1. **Revogue o segredo imediatamente** no sistema de origem
2. Abra issue privada (não commite detalhes do segredo)
3. Remova do histórico git com `git filter-repo` ou BFG
4. Force push apenas com aprovação da equipe

TruffleHog roda em pre-commit, pre-push e CI — três camadas.
