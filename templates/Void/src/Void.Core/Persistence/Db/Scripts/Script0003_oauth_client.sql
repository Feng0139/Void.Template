-- Adds external OAuth login/bind mapping table (UserAccountOAuthBinding) for OAuth Client (--IncludeOAuthClient).
-- Maps external provider accounts (e.g. GitHub, Google) to local UserAccount records.

-- ---------------------------------------------------------------------------
-- UserAccountOAuthBinding
-- ---------------------------------------------------------------------------
CREATE TABLE "UserAccountOAuthBinding" (
    "Id"                    uuid         NOT NULL,
    "AccountId"             uuid         NOT NULL,
    "Provider"              text         NOT NULL,
    "ProviderUserId"        text         NOT NULL,
    "DisplayName"           text         NULL,
    "Email"                 text         NULL,
    "AccessToken"           text         NULL,
    "AccessTokenExpiresAt"  timestamptz  NULL,
    "RefreshToken"          text         NULL,
    "RefreshTokenExpiresAt" timestamptz  NULL,
    "Scope"                 text         NULL,
    "ExtraData"             text         NULL,
    "CreatedAt"             timestamptz  NOT NULL,
    "CreatedBy"             uuid         NULL,
    "UpdatedAt"             timestamptz  NULL,
    "LastModifiedBy"        uuid         NULL,
    CONSTRAINT "PK_UserAccountOAuthBinding" PRIMARY KEY ("Id")
);

-- One binding per (provider, provider user) so an external identity maps to one account.
CREATE UNIQUE INDEX "IX_UserAccountOAuthBinding_Provider_ProviderUserId"
    ON "UserAccountOAuthBinding" (LOWER("Provider"), "ProviderUserId");

-- One binding per (account, provider); leading AccountId also serves account lookups.
CREATE UNIQUE INDEX "IX_UserAccountOAuthBinding_AccountId_Provider"
    ON "UserAccountOAuthBinding" ("AccountId", LOWER("Provider"));
