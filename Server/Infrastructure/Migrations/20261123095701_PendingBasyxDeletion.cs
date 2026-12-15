using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Gaeco.Aasx.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PendingBasyxDeletion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "aas_basyx_deletion",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    use_case_id = table.Column<Guid>(type: "uuid", nullable: false),
                    batch_id = table.Column<string>(type: "text", nullable: false),
                    aas_node_id = table.Column<string>(type: "text", nullable: false),
                    aas_id = table.Column<string>(type: "text", nullable: false),
                    actor = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    last_error = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_aas_basyx_deletion", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_aas_basyx_deletion_aas_node_id",
                table: "aas_basyx_deletion",
                column: "aas_node_id");

            migrationBuilder.CreateIndex(
                name: "IX_aas_basyx_deletion_use_case_id_batch_id",
                table: "aas_basyx_deletion",
                columns: new[] { "use_case_id", "batch_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "aas_basyx_deletion");
        }
    }
}
