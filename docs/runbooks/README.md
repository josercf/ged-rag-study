# Runbooks — Procedimentos Operacionais

Procedimentos passo-a-passo para tarefas que aparecem fora do ciclo de desenvolvimento:
operação, recuperação, manutenção.

| Runbook                                  | Quando usar                                                                       |
| ---------------------------------------- | --------------------------------------------------------------------------------- |
| [backup-restore.md](backup-restore.md)   | Backup e restauração de volumes Docker (Postgres, MinIO, Keycloak, Neo4j, Qdrant) |
| [rotate-secrets.md](rotate-secrets.md)   | Rotação de senhas e API keys da stack (TBD na FASE 2)                             |
| [bootstrap-stack.md](bootstrap-stack.md) | Subir stack do zero em máquina nova                                               |

## Convenções

- Cada runbook começa com **pré-requisitos** e **tempo estimado**
- Comandos copiáveis (sem `$` no início)
- Seção "**Validação**" ao final — como confirmar que o procedimento funcionou
- Seção "**Rollback**" quando o procedimento é reversível
