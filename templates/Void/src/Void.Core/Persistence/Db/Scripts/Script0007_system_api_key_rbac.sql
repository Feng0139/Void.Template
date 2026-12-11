-- Adds RBAC role assignment table for SystemApiKey principals.

CREATE TABLE "SystemApiKeyRole" (
    "Id"             uuid         NOT NULL,
    "SystemApiKeyId" uuid         NOT NULL,
    "RoleId"         uuid         NOT NULL,
    "Deadline"       timestamptz  NULL,
    "CreatedAt"      timestamptz  NOT NULL,
    "CreatedBy"      uuid         NULL,
    "UpdatedAt"      timestamptz  NULL,
    "LastModifiedBy" uuid         NULL,
    CONSTRAINT "PK_SystemApiKeyRole" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX "IX_SystemApiKeyRole_SystemApiKeyId_RoleId"
    ON "SystemApiKeyRole" ("SystemApiKeyId", "RoleId");
CREATE INDEX "IX_SystemApiKeyRole_RoleId"
    ON "SystemApiKeyRole" ("RoleId");
CREATE INDEX "IX_SystemApiKeyRole_Deadline"
    ON "SystemApiKeyRole" ("Deadline");
