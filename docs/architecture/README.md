# Arquitetura — Documentação como Código (C4 Model)

Modelagem de arquitetura do DocMind seguindo [C4 Model](https://c4model.com/),
versionada como código via [Structurizr DSL](https://docs.structurizr.com/dsl).

## Arquivos

| Arquivo                                                | Função                                       |
| ------------------------------------------------------ | -------------------------------------------- |
| [`workspace.dsl`](workspace.dsl)                       | Modelo C4 (Context + Container + Deployment) |
| [`threat-model.md`](threat-model.md)                   | Análise STRIDE por fluxo de dados            |
| [`security-requirements.md`](security-requirements.md) | Requisitos não-funcionais de segurança       |
| [`owasp-checklist.md`](owasp-checklist.md)             | Mapeamento OWASP Top 10 → controles          |

## Como Visualizar os Diagramas

### Opção 1 — Structurizr Lite (interativo)

```bash
docker run -it --rm -p 8080:8080 \
  -v "$(pwd)/docs/architecture":/usr/local/structurizr \
  structurizr/lite
```

Abra http://localhost:8080 e navegue pelos níveis.

### Opção 2 — Exportar PNG/SVG via CLI

```bash
docker run --rm -v "$(pwd)/docs/architecture":/usr/local/structurizr \
  structurizr/cli export -workspace workspace.dsl -format mermaid -output /usr/local/structurizr/generated
```

Os artefatos vão para `docs/generated/` (ignorado pelo git — regenerar sob demanda).

## Convenções

- **Um único workspace.dsl** — todos os níveis e views ficam no mesmo arquivo
- **Identificadores hierárquicos** (`docmind.api`) para clareza
- **Estilos por tag** — não por ID — facilita reutilização
- **Nenhum ator, nenhum container sem descrição** — docs não são só caixinhas

## Evolução

- Component views (nível 3) serão adicionados em `workspace.dsl` quando cada fase
  entregar seus componentes principais (ex.: Upload Feature, Embedding Service)
- Código-nível (nível 4) **não** é gerado via C4 — diagramas UML de classe envelhecem rápido;
  preferimos que o código seja a documentação
