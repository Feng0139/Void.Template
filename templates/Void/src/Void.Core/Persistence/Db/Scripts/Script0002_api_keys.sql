-- Adds API key storage: system (service/machine) keys and per-user API keys.
-- Raw keys are never stored; only a hash of the key and a non-secret masked preview hint are persisted.

-- ---------------------------------------------------------------------------
-- SystemApiKey
-- ---------------------------------------------------------------------------
CREATE TABLE "SystemApiKey" (
    "Id"             uuid         NOT NULL,
    "Name"           text         NOT NULL,
    "KeyHash"        text         NOT NULL,
    "KeyHint"        text         NULL,
    "ExpiresAt"      timestamptz  NULL,
    "RevokedAt"      timestamptz  NULL,
    "LastUsedAt"     timestamptz  NULL,
    "CreatedAt"      timestamptz  NOT NULL,
    "CreatedBy"      uuid         NULL,
    "UpdatedAt"      timestamptz  NULL,
    "LastModifiedBy" uuid         NULL,
    CONSTRAINT "PK_SystemApiKey" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX "IX_SystemApiKey_KeyHash" ON "SystemApiKey" ("KeyHash");

-- ---------------------------------------------------------------------------
-- UserAccountApiKey
-- ---------------------------------------------------------------------------
CREATE TABLE "UserAccountApiKey" (
    "Id"             uuid         NOT NULL,
    "AccountId"      uuid         NOT NULL,
    "Name"           text         NULL,
    "KeyHash"        text         NOT NULL,
    "KeyHint"        text         NULL,
    "ExpiresAt"      timestamptz  NULL,
    "RevokedAt"      timestamptz  NULL,
    "LastUsedAt"     timestamptz  NULL,
    "CreatedAt"      timestamptz  NOT NULL,
    "CreatedBy"      uuid         NULL,
    "UpdatedAt"      timestamptz  NULL,
    "LastModifiedBy" uuid         NULL,
    CONSTRAINT "PK_UserAccountApiKey" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX "IX_UserAccountApiKey_KeyHash" ON "UserAccountApiKey" ("KeyHash");

CREATE INDEX "IX_UserAccountApiKey_AccountId" ON "UserAccountApiKey" ("AccountId");
