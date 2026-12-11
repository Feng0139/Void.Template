-- Adds OAuth 2.1 / OIDC Authorization Server tables:
-- OAuthClient, OAuthUserConsent, and OAuthRefreshToken.

-- ---------------------------------------------------------------------------
-- OAuthClient
-- ---------------------------------------------------------------------------
CREATE TABLE "OAuthClient" (
    "Id"                uuid         NOT NULL,
    "ClientId"          text         NOT NULL,
    "ClientSecretHash"  text         NULL,
    "Name"              text         NOT NULL,
    "Description"       text         NULL,
    "ClientType"        integer      NOT NULL,
    "RedirectUris"      text[]       NOT NULL,
    "AllowedGrantTypes" text[]       NOT NULL,
    "AllowedScopes"     text[]       NOT NULL,
    "RequirePkce"       boolean      NOT NULL,
    "RequireConsent"    boolean      NOT NULL,
    "IsActive"          boolean      NOT NULL,
    "IsDynamic"         boolean      NOT NULL DEFAULT false,
    "LastUsedAt"        timestamptz  NULL,
    "ExpiresAt"         timestamptz  NULL,
    "CreatedAt"         timestamptz  NOT NULL,
    "CreatedBy"         uuid         NULL,
    "UpdatedAt"         timestamptz  NULL,
    "LastModifiedBy"    uuid         NULL,
    CONSTRAINT "PK_OAuthClient" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX "IX_OAuthClient_ClientId" ON "OAuthClient" ("ClientId");

CREATE INDEX "IX_OAuthClient_CreatedBy" ON "OAuthClient" ("CreatedBy");

CREATE INDEX "IX_OAuthClient_DynamicCleanup"
    ON "OAuthClient" ("IsDynamic", "ExpiresAt", "LastUsedAt")
    WHERE "IsDynamic" = true;

-- ---------------------------------------------------------------------------
-- OAuthUserConsent
-- ---------------------------------------------------------------------------
CREATE TABLE "OAuthUserConsent" (
    "Id"             uuid         NOT NULL,
    "AccountId"      uuid         NOT NULL,
    "ClientId"       text         NOT NULL,
    "Scopes"         text[]       NOT NULL,
    "ExpiresAt"      timestamptz  NULL,
    "CreatedAt"      timestamptz  NOT NULL,
    "CreatedBy"      uuid         NULL,
    "UpdatedAt"      timestamptz  NULL,
    "LastModifiedBy" uuid         NULL,
    CONSTRAINT "PK_OAuthUserConsent" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX "IX_OAuthUserConsent_AccountId_ClientId"
    ON "OAuthUserConsent" ("AccountId", "ClientId");

-- ---------------------------------------------------------------------------
-- OAuthRefreshToken
-- ---------------------------------------------------------------------------
CREATE TABLE "OAuthRefreshToken" (
    "Id"        uuid         NOT NULL,
    "ClientId"  text         NOT NULL,
    "AccountId" uuid         NOT NULL,
    "TokenHash" text         NOT NULL,
    "Scopes"    text[]       NOT NULL,
    "Resource"  text         NULL,
    "ExpiresAt" timestamptz  NOT NULL,
    "RevokedAt" timestamptz  NULL,
    CONSTRAINT "PK_OAuthRefreshToken" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX "IX_OAuthRefreshToken_TokenHash"
    ON "OAuthRefreshToken" ("TokenHash");

CREATE INDEX "IX_OAuthRefreshToken_AccountId_ClientId"
    ON "OAuthRefreshToken" ("AccountId", "ClientId");
