-- Core identity tables: UserAccount and UserAccountRefreshToken.

-- ---------------------------------------------------------------------------
-- UserAccount
-- ---------------------------------------------------------------------------
CREATE TABLE "UserAccount" (
    "Id"              uuid                     NOT NULL,
    "UserName"        text                     NOT NULL,
    "Email"           text                     NULL,
    "PasswordHash"    text                     NOT NULL,
    "Status"          integer                  NOT NULL,
    "EmailVerifiedAt" timestamptz              NULL,
    "CreatedAt"       timestamptz              NOT NULL,
    "CreatedBy"       uuid                     NULL,
    "UpdatedAt"       timestamptz              NULL,
    "LastModifiedBy"  uuid                     NULL,
    CONSTRAINT "PK_UserAccount" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX "IX_UserAccount_UserName" ON "UserAccount" (LOWER("UserName"));

CREATE UNIQUE INDEX "IX_UserAccount_Email" ON "UserAccount" (LOWER("Email")) WHERE "Email" IS NOT NULL;

-- ---------------------------------------------------------------------------
-- UserAccountRefreshToken
-- ---------------------------------------------------------------------------
CREATE TABLE "UserAccountRefreshToken" (
    "Id"        uuid         NOT NULL,
    "AccountId" uuid         NOT NULL,
    "TokenHash" text         NOT NULL,
    "ExpiresAt" timestamptz  NOT NULL,
    "RevokedAt" timestamptz  NULL,
    CONSTRAINT "PK_UserAccountRefreshToken" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX "IX_UserAccountRefreshToken_TokenHash"
    ON "UserAccountRefreshToken" ("TokenHash");

CREATE INDEX "IX_UserAccountRefreshToken_AccountId"
    ON "UserAccountRefreshToken" ("AccountId");