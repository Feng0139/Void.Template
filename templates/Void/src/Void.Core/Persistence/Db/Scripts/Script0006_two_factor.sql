-- Adds Two-Factor Authentication (TOTP + single-use recovery codes) support (--IncludeTwoFactor).
-- Uses dedicated tables to avoid altering UserAccount, and extends UserAccountRefreshToken
-- to preserve two-factor authentication state across token refreshes.

-- ---------------------------------------------------------------------------
-- UserAccountRefreshToken extension
-- ---------------------------------------------------------------------------
ALTER TABLE "UserAccountRefreshToken"
    ADD COLUMN IF NOT EXISTS "IsTwoFactorAuthenticated" boolean NOT NULL DEFAULT FALSE;

-- ---------------------------------------------------------------------------
-- UserAccountTwoFactor
-- ---------------------------------------------------------------------------
CREATE TABLE "UserAccountTwoFactor" (
    "AccountId"        uuid         NOT NULL,
    "Secret"           text         NOT NULL,
    "SetupAt"          timestamptz  NOT NULL,
    "EnabledAt"        timestamptz  NULL,
    "LastUsedTimeStep" bigint       NULL,
    "CreatedAt"        timestamptz  NOT NULL,
    "CreatedBy"        uuid         NULL,
    "UpdatedAt"        timestamptz  NULL,
    "LastModifiedBy"   uuid         NULL,
    CONSTRAINT "PK_UserAccountTwoFactor" PRIMARY KEY ("AccountId")
);

-- ---------------------------------------------------------------------------
-- UserAccountTwoFactorRecoveryCode
-- ---------------------------------------------------------------------------
CREATE TABLE "UserAccountTwoFactorRecoveryCode" (
    "Id"        uuid         NOT NULL,
    "AccountId" uuid         NOT NULL,
    "CodeHash"  text         NOT NULL,
    "UsedAt"    timestamptz  NULL,
    "CreatedAt" timestamptz  NOT NULL,
    CONSTRAINT "PK_UserAccountTwoFactorRecoveryCode" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX "IX_UserAccountTwoFactorRecoveryCode_AccountId_CodeHash"
    ON "UserAccountTwoFactorRecoveryCode" ("AccountId", "CodeHash");

CREATE INDEX "IX_UserAccountTwoFactorRecoveryCode_AccountId"
    ON "UserAccountTwoFactorRecoveryCode" ("AccountId");
