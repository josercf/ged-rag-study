/*
 * DocMind — C4 Model Workspace (Structurizr DSL)
 *
 * Renderize localmente:
 *   docker run -it --rm -p 8080:8080 -v "$(pwd)/docs/architecture":/usr/local/structurizr structurizr/lite
 *   open http://localhost:8080
 *
 * Níveis C4 representados:
 *   1. System Context  — ator, sistema e dependências externas
 *   2. Container       — processos que compõem o sistema
 *   3. Deployment      — segmentação de rede Docker
 *
 * Component (nível 3 detalhado) será adicionado à medida que cada fase é implementada.
 */

workspace "DocMind" "Sistema self-hosted de gestão de documentos com IA" {

    !identifiers hierarchical

    model {
        # ----- People -----
        user  = person "Usuário" "Faz upload, busca e consulta documentos"
        admin = person "Administrador" "Opera a plataforma (Keycloak, volumes, modelos)"

        # ----- External Systems -----
        ollama   = softwareSystem "Ollama Runtime" "Servidor local de modelos (Gemma 4, bge-m3)" "External"

        # ----- Main System -----
        docmind = softwareSystem "DocMind" "Gestão de documentos com classificação e busca semântica" {

            spa      = container "Angular SPA"          "UI de upload, listagem e busca"                 "Angular 19"     "WebApp"
            api      = container "ASP.NET API"          "REST API de upload, documentos, busca e RAG"    "ASP.NET Core 10" "Api"
            worker   = container "Processing Worker"     "Pipeline de extração, embedding e classificação" ".NET Worker"    "Worker"

            keycloak = container "Keycloak"              "Identity Provider (OIDC/OAuth2 + PKCE)"         "Keycloak 26"    "Auth"
            postgres = container "PostgreSQL"            "Metadados, labels, audit log (RLS)"             "Postgres 17"    "Database"
            minio    = container "MinIO"                 "Object storage (arquivos cifrados)"             "MinIO"          "Storage"
            rabbit   = container "RabbitMQ"              "Broker de eventos assíncronos"                  "RabbitMQ 4"     "Broker"
            qdrant   = container "Qdrant"                "Vector DB (embeddings bge-m3)"                  "Qdrant"         "VectorDB"
            neo4j    = container "Neo4j"                 "Graph DB (relações documento/label/tópico)"    "Neo4j Community" "GraphDB"

            otel     = container "OTel Collector"        "Hub de telemetria (OTLP → backends)"            "otel-collector" "Observability"
            grafana  = container "Grafana Stack"         "Prometheus + Tempo + Loki + Grafana UI"         "Grafana LGTM"   "Observability"
        }

        # ----- Relationships: User-facing -----
        user  -> docmind.spa      "Usa" "HTTPS"
        admin -> docmind.keycloak "Administra usuários" "HTTPS"
        admin -> docmind.grafana  "Consulta dashboards" "HTTPS"

        # ----- Relationships: SPA / API / Auth -----
        docmind.spa      -> docmind.keycloak "Autentica (OIDC + PKCE)"             "HTTPS"
        docmind.spa      -> docmind.api      "Chama endpoints com Bearer JWT"      "HTTPS/JSON"
        docmind.api      -> docmind.keycloak "Valida tokens (JWKS)"                "HTTPS"

        # ----- API internal dependencies -----
        docmind.api -> docmind.postgres "Lê/escreve metadados (RLS)"       "TCP 5432"
        docmind.api -> docmind.minio    "Upload/download (SSE-S3)"          "S3 API"
        docmind.api -> docmind.rabbit   "Publica DocumentUploaded"          "AMQP"
        docmind.api -> docmind.qdrant   "Consulta vetorial (search/RAG)"    "gRPC"
        docmind.api -> docmind.neo4j    "Consulta grafo"                    "Bolt"
        docmind.api -> ollama           "Embedding de queries + chat (RAG)" "HTTP"

        # ----- Worker pipeline -----
        docmind.rabbit -> docmind.worker  "Entrega mensagens"                 "AMQP"
        docmind.worker -> docmind.minio   "Lê arquivo bruto"                  "S3 API"
        docmind.worker -> ollama          "Extração LVM + embedding + classify" "HTTP"
        docmind.worker -> docmind.qdrant  "Indexa embeddings"                 "gRPC"
        docmind.worker -> docmind.neo4j   "Atualiza grafo"                    "Bolt"
        docmind.worker -> docmind.postgres "Atualiza status e labels"         "TCP 5432"

        # ----- Observability: everyone emits OTLP -----
        docmind.spa     -> docmind.otel "OTLP/HTTP (browser)" "HTTPS"
        docmind.api     -> docmind.otel "OTLP/gRPC"           "gRPC"
        docmind.worker  -> docmind.otel "OTLP/gRPC"           "gRPC"
        docmind.otel    -> docmind.grafana "Exporta métricas, traces, logs" "multi"

        # ----- Deployment: Docker networks -----
        deploymentEnvironment "Docker Host" {
            deploymentNode "net-public" "Rede pública (exposta via reverse proxy)" {
                containerInstance docmind.spa
            }
            deploymentNode "net-auth" "Rede de autenticação" {
                containerInstance docmind.keycloak
            }
            deploymentNode "net-internal" "Rede interna de aplicação" {
                containerInstance docmind.api
                containerInstance docmind.worker
                containerInstance docmind.rabbit
                containerInstance docmind.otel
            }
            deploymentNode "net-data" "Rede de dados (sem exposição externa)" {
                containerInstance docmind.postgres
                containerInstance docmind.minio
                containerInstance docmind.qdrant
                containerInstance docmind.neo4j
            }
            deploymentNode "net-ai" "Rede de inferência (apenas workers/api)" {
                softwareSystemInstance ollama
            }
            deploymentNode "net-obs" "Rede de observabilidade" {
                containerInstance docmind.grafana
            }
        }
    }

    views {
        systemContext docmind "Context" {
            include *
            autoLayout
            description "Nível 1: atores e sistemas externos."
        }

        container docmind "Containers" {
            include *
            autoLayout
            description "Nível 2: processos e armazenamentos que compõem o DocMind."
        }

        deployment docmind "Docker Host" "Deployment" {
            include *
            autoLayout
            description "Segmentação de rede Docker por sensibilidade."
        }

        styles {
            element "Person" {
                shape person
                background #08427b
                color #ffffff
            }
            element "External" {
                background #999999
                color #ffffff
            }
            element "WebApp" {
                background #2e7d32
                color #ffffff
                shape WebBrowser
            }
            element "Api" {
                background #1565c0
                color #ffffff
            }
            element "Worker" {
                background #ef6c00
                color #ffffff
            }
            element "Auth" {
                background #6a1b9a
                color #ffffff
            }
            element "Database" {
                shape Cylinder
                background #37474f
                color #ffffff
            }
            element "Storage" {
                shape Folder
                background #455a64
                color #ffffff
            }
            element "Broker" {
                shape Pipe
                background #d84315
                color #ffffff
            }
            element "VectorDB" {
                shape Cylinder
                background #00838f
                color #ffffff
            }
            element "GraphDB" {
                shape Cylinder
                background #4527a0
                color #ffffff
            }
            element "Observability" {
                background #616161
                color #ffffff
            }
        }
    }
}
