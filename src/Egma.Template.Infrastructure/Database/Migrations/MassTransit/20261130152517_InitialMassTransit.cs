using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Egma.Template.Infrastructure.Database.Migrations.MassTransit
{
    /// <inheritdoc />
    public partial class InitialMassTransit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "massTransit");

            migrationBuilder.CreateTable(
                name: "InboxState",
                schema: "massTransit",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConsumerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LockId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
                    Received = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReceiveCount = table.Column<int>(type: "int", nullable: false),
                    ExpirationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Consumed = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Delivered = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastSequenceNumber = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InboxState", x => x.Id);
                    table.UniqueConstraint("AK_InboxState_MessageId_ConsumerId", x => new { x.MessageId, x.ConsumerId });
                });

            migrationBuilder.CreateTable(
                name: "OutboxMessageArchive",
                schema: "massTransit",
                columns: table => new
                {
                    ArchiveId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SequenceNumber = table.Column<long>(type: "bigint", nullable: false),
                    EnqueueTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SentTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Headers = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Properties = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    InboxMessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InboxConsumerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OutboxId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    MessageType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Body = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConversationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InitiatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SourceAddress = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    DestinationAddress = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ResponseAddress = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    FaultAddress = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ExpirationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ArchivedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReplayCount = table.Column<int>(type: "int", nullable: false),
                    LastReplayedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxMessageArchive", x => x.ArchiveId);
                });

            migrationBuilder.CreateTable(
                name: "OutboxState",
                schema: "massTransit",
                columns: table => new
                {
                    OutboxId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LockId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
                    Created = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Delivered = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastSequenceNumber = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxState", x => x.OutboxId);
                });

            migrationBuilder.CreateTable(
                name: "OutboxMessage",
                schema: "massTransit",
                columns: table => new
                {
                    SequenceNumber = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EnqueueTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SentTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Headers = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Properties = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    InboxMessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InboxConsumerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OutboxId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    MessageType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Body = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConversationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InitiatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SourceAddress = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    DestinationAddress = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ResponseAddress = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    FaultAddress = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ExpirationTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxMessage", x => x.SequenceNumber);
                    table.ForeignKey(
                        name: "FK_OutboxMessage_InboxState_InboxMessageId_InboxConsumerId",
                        columns: x => new { x.InboxMessageId, x.InboxConsumerId },
                        principalSchema: "massTransit",
                        principalTable: "InboxState",
                        principalColumns: new[] { "MessageId", "ConsumerId" });
                    table.ForeignKey(
                        name: "FK_OutboxMessage_OutboxState_OutboxId",
                        column: x => x.OutboxId,
                        principalSchema: "massTransit",
                        principalTable: "OutboxState",
                        principalColumn: "OutboxId");
                });

            migrationBuilder.CreateIndex(
                name: "IX_InboxState_Delivered",
                schema: "massTransit",
                table: "InboxState",
                column: "Delivered");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessage_EnqueueTime",
                schema: "massTransit",
                table: "OutboxMessage",
                column: "EnqueueTime");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessage_ExpirationTime",
                schema: "massTransit",
                table: "OutboxMessage",
                column: "ExpirationTime");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessage_InboxMessageId_InboxConsumerId_SequenceNumber",
                schema: "massTransit",
                table: "OutboxMessage",
                columns: new[] { "InboxMessageId", "InboxConsumerId", "SequenceNumber" },
                unique: true,
                filter: "[InboxMessageId] IS NOT NULL AND [InboxConsumerId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessage_OutboxId_SequenceNumber",
                schema: "massTransit",
                table: "OutboxMessage",
                columns: new[] { "OutboxId", "SequenceNumber" },
                unique: true,
                filter: "[OutboxId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessageArchive_ArchivedAtUtc",
                schema: "massTransit",
                table: "OutboxMessageArchive",
                column: "ArchivedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessageArchive_CorrelationId",
                schema: "massTransit",
                table: "OutboxMessageArchive",
                column: "CorrelationId");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessageArchive_MessageId",
                schema: "massTransit",
                table: "OutboxMessageArchive",
                column: "MessageId");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessageArchive_SequenceNumber",
                schema: "massTransit",
                table: "OutboxMessageArchive",
                column: "SequenceNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OutboxState_Created",
                schema: "massTransit",
                table: "OutboxState",
                column: "Created");

            // Archive of every message written to the outbox (see OutboxMessageArchiveTrigger / OutboxArchiveGuard).
            // EXEC: CREATE TRIGGER must be alone in its batch, also in generated deployment scripts.
            migrationBuilder.Sql("""
                EXEC(N'CREATE OR ALTER TRIGGER [massTransit].[TR_OutboxMessage_Archive]
                ON [massTransit].[OutboxMessage]
                AFTER INSERT
                AS
                BEGIN
                    SET NOCOUNT ON;

                    INSERT INTO [massTransit].[OutboxMessageArchive]
                    (
                        [SequenceNumber], [EnqueueTime], [SentTime], [Headers], [Properties], [InboxMessageId], [InboxConsumerId], [OutboxId], [MessageId], [ContentType], [MessageType], [Body], [ConversationId], [CorrelationId], [InitiatorId], [RequestId], [SourceAddress], [DestinationAddress], [ResponseAddress], [FaultAddress], [ExpirationTime], [ArchivedAtUtc], [ReplayCount]
                    )
                    SELECT
                        [SequenceNumber], [EnqueueTime], [SentTime], [Headers], [Properties], [InboxMessageId], [InboxConsumerId], [OutboxId], [MessageId], [ContentType], [MessageType], [Body], [ConversationId], [CorrelationId], [InitiatorId], [RequestId], [SourceAddress], [DestinationAddress], [ResponseAddress], [FaultAddress], [ExpirationTime], SYSUTCDATETIME(), 0
                    FROM inserted;
                END');
                """);

            // Messages still waiting in the outbox when the trigger is created.
            migrationBuilder.Sql("""
                INSERT INTO [massTransit].[OutboxMessageArchive]
                (
                    [SequenceNumber], [EnqueueTime], [SentTime], [Headers], [Properties], [InboxMessageId], [InboxConsumerId], [OutboxId], [MessageId], [ContentType], [MessageType], [Body], [ConversationId], [CorrelationId], [InitiatorId], [RequestId], [SourceAddress], [DestinationAddress], [ResponseAddress], [FaultAddress], [ExpirationTime], [ArchivedAtUtc], [ReplayCount]
                )
                SELECT
                    [SequenceNumber], [EnqueueTime], [SentTime], [Headers], [Properties], [InboxMessageId], [InboxConsumerId], [OutboxId], [MessageId], [ContentType], [MessageType], [Body], [ConversationId], [CorrelationId], [InitiatorId], [RequestId], [SourceAddress], [DestinationAddress], [ResponseAddress], [FaultAddress], [ExpirationTime], SYSUTCDATETIME(), 0
                FROM [massTransit].[OutboxMessage] AS [outbox]
                WHERE NOT EXISTS
                (
                    SELECT 1
                    FROM [massTransit].[OutboxMessageArchive] AS [archive]
                    WHERE [archive].[SequenceNumber] = [outbox].[SequenceNumber]
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [massTransit].[TR_OutboxMessage_Archive];");

            migrationBuilder.DropTable(
                name: "OutboxMessage",
                schema: "massTransit");

            migrationBuilder.DropTable(
                name: "OutboxMessageArchive",
                schema: "massTransit");

            migrationBuilder.DropTable(
                name: "InboxState",
                schema: "massTransit");

            migrationBuilder.DropTable(
                name: "OutboxState",
                schema: "massTransit");
        }
    }
}
