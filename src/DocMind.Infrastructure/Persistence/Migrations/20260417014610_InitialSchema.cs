using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DocMind.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "docmind");

            migrationBuilder.CreateTable(
                name: "audit_log",
                schema: "docmind",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    resource_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    resource_id = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    metadata = table.Column<string>(type: "jsonb", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_audit_log", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "document_labels",
                schema: "docmind",
                columns: table => new
                {
                    document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    label_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    confidence = table.Column<double>(type: "double precision", nullable: false),
                    source = table.Column<int>(type: "integer", nullable: false),
                    assigned_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_document_labels", x => new { x.document_id, x.label_id });
                });

            migrationBuilder.CreateTable(
                name: "documents",
                schema: "docmind",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    filename = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    mime_type = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    hash_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    storage_key = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    failure_reason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_documents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "labels",
                schema: "docmind",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    color = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_labels", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_audit_log_tenant_created",
                schema: "docmind",
                table: "audit_log",
                columns: new[] { "tenant_id", "created_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_document_labels_tenant",
                schema: "docmind",
                table: "document_labels",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_documents_tenant_status",
                schema: "docmind",
                table: "documents",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ux_documents_tenant_hash",
                schema: "docmind",
                table: "documents",
                columns: new[] { "tenant_id", "hash_sha256" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_labels_tenant_name",
                schema: "docmind",
                table: "labels",
                columns: new[] { "tenant_id", "name" },
                unique: true);

            // ================================================================
            // Row Level Security — filtragem obrigatória por tenant_id.
            //
            // A conexão define `app.tenant_id` a cada comando via
            // TenantSessionInterceptor. current_setting(..., true) retorna
            // string vazia quando a variável não foi definida ou está vazia
            // (conexão sem tenant), caso em que a policy recusa todas as
            // linhas — nenhum dado vaza em requisições não-autenticadas.
            //
            // FORCE aplica as policies mesmo ao dono da tabela — importante
            // pois as aplicações conectam com o usuário que criou o schema.
            // ================================================================
            const string EnableRls =
                """
                ALTER TABLE docmind.documents       ENABLE ROW LEVEL SECURITY;
                ALTER TABLE docmind.documents       FORCE  ROW LEVEL SECURITY;
                ALTER TABLE docmind.labels          ENABLE ROW LEVEL SECURITY;
                ALTER TABLE docmind.labels          FORCE  ROW LEVEL SECURITY;
                ALTER TABLE docmind.document_labels ENABLE ROW LEVEL SECURITY;
                ALTER TABLE docmind.document_labels FORCE  ROW LEVEL SECURITY;
                ALTER TABLE docmind.audit_log       ENABLE ROW LEVEL SECURITY;
                ALTER TABLE docmind.audit_log       FORCE  ROW LEVEL SECURITY;

                CREATE POLICY tenant_isolation ON docmind.documents
                    USING      (tenant_id::text = current_setting('app.tenant_id', true))
                    WITH CHECK (tenant_id::text = current_setting('app.tenant_id', true));

                CREATE POLICY tenant_isolation ON docmind.labels
                    USING      (tenant_id::text = current_setting('app.tenant_id', true))
                    WITH CHECK (tenant_id::text = current_setting('app.tenant_id', true));

                CREATE POLICY tenant_isolation ON docmind.document_labels
                    USING      (tenant_id::text = current_setting('app.tenant_id', true))
                    WITH CHECK (tenant_id::text = current_setting('app.tenant_id', true));

                CREATE POLICY tenant_isolation ON docmind.audit_log
                    USING      (tenant_id::text = current_setting('app.tenant_id', true))
                    WITH CHECK (tenant_id::text = current_setting('app.tenant_id', true));
                """;
            migrationBuilder.Sql(EnableRls);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audit_log",
                schema: "docmind");

            migrationBuilder.DropTable(
                name: "document_labels",
                schema: "docmind");

            migrationBuilder.DropTable(
                name: "documents",
                schema: "docmind");

            migrationBuilder.DropTable(
                name: "labels",
                schema: "docmind");
        }
    }
}
