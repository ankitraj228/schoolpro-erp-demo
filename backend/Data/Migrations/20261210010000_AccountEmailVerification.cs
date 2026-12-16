using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace SchoolPro.Api.Data.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261210010000_AccountEmailVerification")]
public sealed class AccountEmailVerification : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>("RequiresPasswordSetup", "Users", type: "boolean", nullable: false, defaultValue: false);
        migrationBuilder.AddColumn<int>("AuthVersion", "Users", type: "integer", nullable: false, defaultValue: 0);
        migrationBuilder.AddColumn<DateTime>("EmailVerifiedAt", "Users", type: "timestamp with time zone", nullable: true);
        migrationBuilder.CreateTable(
            name: "PasswordChallenges",
            columns: table => new
            {
                UserId = table.Column<int>(type: "integer", nullable: false),
                SchoolId = table.Column<int>(type: "integer", nullable: false),
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<Guid>(type: "uuid", nullable: false),
                InviteHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                InviteExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                SecretHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                LastSentAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                Attempts = table.Column<int>(type: "integer", nullable: false),
                Verified = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PasswordChallenges", item => item.UserId);
                table.ForeignKey("FK_PasswordChallenges_Users_UserId", item => item.UserId, "Users", "Id", onDelete: ReferentialAction.Cascade);
                table.ForeignKey("FK_PasswordChallenges_Schools_SchoolId", item => item.SchoolId, "Schools", "Id", onDelete: ReferentialAction.Cascade);
            });
        migrationBuilder.CreateIndex("IX_PasswordChallenges_RequestId", "PasswordChallenges", "RequestId", unique: true);
        migrationBuilder.CreateIndex("IX_PasswordChallenges_InviteHash", "PasswordChallenges", "InviteHash", unique: true);
        migrationBuilder.CreateIndex("IX_PasswordChallenges_SchoolId", "PasswordChallenges", "SchoolId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("PasswordChallenges");
        migrationBuilder.DropColumn("EmailVerifiedAt", "Users");
        migrationBuilder.DropColumn("AuthVersion", "Users");
        migrationBuilder.DropColumn("RequiresPasswordSetup", "Users");
    }
}
