using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TranslationManagement.Api.Migrations;

/// <inheritdoc />
public partial class _20261221104149_AddJobTranslatorAssignment : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "AssignedTranslatorId",
            table: "TranslationJobs",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_TranslationJobs_AssignedTranslatorId",
            table: "TranslationJobs",
            column: "AssignedTranslatorId");

        migrationBuilder.AddForeignKey(
            name: "FK_TranslationJobs_Translators_AssignedTranslatorId",
            table: "TranslationJobs",
            column: "AssignedTranslatorId",
            principalTable: "Translators",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_TranslationJobs_Translators_AssignedTranslatorId",
            table: "TranslationJobs");

        migrationBuilder.DropIndex(
            name: "IX_TranslationJobs_AssignedTranslatorId",
            table: "TranslationJobs");

        migrationBuilder.DropColumn(
            name: "AssignedTranslatorId",
            table: "TranslationJobs");
    }
}
