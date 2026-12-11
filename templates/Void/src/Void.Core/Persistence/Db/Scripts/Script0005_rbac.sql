-- Adds RBAC security tables:
-- Role, RoleConflictMatrix, UserRole, SecurityBootstrapClaim,
-- Permission, RolePermission, Menu, PermissionMenu, PermissionEndpoint.

-- ---------------------------------------------------------------------------
-- Role
-- ---------------------------------------------------------------------------
CREATE TABLE "Role" (
    "Id"             uuid         NOT NULL,
    "ParentId"       uuid         NOT NULL,
    "Code"           text         NOT NULL,
    "Name"           text         NOT NULL,
    "Description"    text         NOT NULL,
    "Sequence"       integer      NOT NULL,
    "Status"         integer      NOT NULL,
    "IsBuiltIn"      boolean      NOT NULL,
    "CreatedAt"      timestamptz  NOT NULL,
    "CreatedBy"      uuid         NULL,
    "UpdatedAt"      timestamptz  NULL,
    "LastModifiedBy" uuid         NULL,
    CONSTRAINT "PK_Role" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX "IX_Role_Code" ON "Role" (LOWER("Code"));
CREATE INDEX "IX_Role_ParentId" ON "Role" ("ParentId");
CREATE INDEX "IX_Role_Status" ON "Role" ("Status");

INSERT INTO "Role" ("Id", "ParentId", "Code", "Name", "Description", "Sequence", "Status", "IsBuiltIn", "CreatedAt")
VALUES (
    '10000000-0000-0000-0000-000000000000',
    '00000000-0000-0000-0000-000000000000',
    'SuperAdmin',
    'SuperAdmin',
    'Built-in system super administrator with unrestricted access',
    0,
    1,
    TRUE,
    CURRENT_TIMESTAMP
)
ON CONFLICT ("Id") DO NOTHING;

-- ---------------------------------------------------------------------------
-- RoleConflictMatrix
-- ---------------------------------------------------------------------------
CREATE TABLE "RoleConflictMatrix" (
    "Id"             uuid         NOT NULL,
    "RoleAId"        uuid         NOT NULL,
    "RoleBId"        uuid         NOT NULL,
    "CreatedAt"      timestamptz  NOT NULL,
    "CreatedBy"      uuid         NULL,
    "UpdatedAt"      timestamptz  NULL,
    "LastModifiedBy" uuid         NULL,
    CONSTRAINT "PK_RoleConflictMatrix" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX "IX_RoleConflictMatrix_RoleAId_RoleBId"
    ON "RoleConflictMatrix" ("RoleAId", "RoleBId");
CREATE INDEX "IX_RoleConflictMatrix_RoleBId"
    ON "RoleConflictMatrix" ("RoleBId");

-- ---------------------------------------------------------------------------
-- UserRole
-- ---------------------------------------------------------------------------
CREATE TABLE "UserRole" (
    "Id"             uuid         NOT NULL,
    "AccountId"      uuid         NOT NULL,
    "RoleId"         uuid         NOT NULL,
    "Deadline"       timestamptz  NULL,
    "CreatedAt"      timestamptz  NOT NULL,
    "CreatedBy"      uuid         NULL,
    "UpdatedAt"      timestamptz  NULL,
    "LastModifiedBy" uuid         NULL,
    CONSTRAINT "PK_UserRole" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX "IX_UserRole_AccountId_RoleId"
    ON "UserRole" ("AccountId", "RoleId");
CREATE INDEX "IX_UserRole_RoleId" ON "UserRole" ("RoleId");
CREATE INDEX "IX_UserRole_Deadline" ON "UserRole" ("Deadline");

-- ---------------------------------------------------------------------------
-- SecurityBootstrapClaim
-- ---------------------------------------------------------------------------
CREATE TABLE "SecurityBootstrapClaim" (
    "Id"        text         NOT NULL,
    "AccountId" uuid         NOT NULL,
    "CreatedAt" timestamptz  NOT NULL,
    CONSTRAINT "PK_SecurityBootstrapClaim" PRIMARY KEY ("Id")
);

-- ---------------------------------------------------------------------------
-- Permission
-- ---------------------------------------------------------------------------
CREATE TABLE "Permission" (
    "Id"             uuid         NOT NULL,
    "ParentId"       uuid         NOT NULL,
    "Type"           integer      NOT NULL,
    "Code"           text         NOT NULL,
    "Name"           text         NOT NULL,
    "Description"    text         NOT NULL,
    "Sequence"       integer      NOT NULL,
    "Status"         integer      NOT NULL,
    "CreatedAt"      timestamptz  NOT NULL,
    "CreatedBy"      uuid         NULL,
    "UpdatedAt"      timestamptz  NULL,
    "LastModifiedBy" uuid         NULL,
    CONSTRAINT "PK_Permission" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX "IX_Permission_Code" ON "Permission" (LOWER("Code"));
CREATE INDEX "IX_Permission_ParentId" ON "Permission" ("ParentId");
CREATE INDEX "IX_Permission_Status" ON "Permission" ("Status");

-- ---------------------------------------------------------------------------
-- RolePermission
-- ---------------------------------------------------------------------------
CREATE TABLE "RolePermission" (
    "Id"             uuid         NOT NULL,
    "RoleId"         uuid         NOT NULL,
    "PermissionId"   uuid         NOT NULL,
    "CreatedAt"      timestamptz  NOT NULL,
    "CreatedBy"      uuid         NULL,
    "UpdatedAt"      timestamptz  NULL,
    "LastModifiedBy" uuid         NULL,
    CONSTRAINT "PK_RolePermission" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX "IX_RolePermission_RoleId_PermissionId"
    ON "RolePermission" ("RoleId", "PermissionId");
CREATE INDEX "IX_RolePermission_PermissionId" ON "RolePermission" ("PermissionId");

-- ---------------------------------------------------------------------------
-- Menu
-- ---------------------------------------------------------------------------
CREATE TABLE "Menu" (
    "Id"             uuid         NOT NULL,
    "ParentId"       uuid         NOT NULL,
    "Type"           integer      NOT NULL,
    "Name"           text         NOT NULL,
    "Description"    text         NOT NULL,
    "Path"           text         NOT NULL,
    "Icon"           text         NOT NULL,
    "Sequence"       integer      NOT NULL,
    "Status"         integer      NOT NULL,
    "CreatedAt"      timestamptz  NOT NULL,
    "CreatedBy"      uuid         NULL,
    "UpdatedAt"      timestamptz  NULL,
    "LastModifiedBy" uuid         NULL,
    CONSTRAINT "PK_Menu" PRIMARY KEY ("Id")
);

CREATE INDEX "IX_Menu_ParentId" ON "Menu" ("ParentId");
CREATE INDEX "IX_Menu_Status" ON "Menu" ("Status");

-- ---------------------------------------------------------------------------
-- PermissionMenu
-- ---------------------------------------------------------------------------
CREATE TABLE "PermissionMenu" (
    "Id"             uuid         NOT NULL,
    "PermissionId"   uuid         NOT NULL,
    "MenuId"         uuid         NOT NULL,
    "CreatedAt"      timestamptz  NOT NULL,
    "CreatedBy"      uuid         NULL,
    "UpdatedAt"      timestamptz  NULL,
    "LastModifiedBy" uuid         NULL,
    CONSTRAINT "PK_PermissionMenu" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX "IX_PermissionMenu_PermissionId_MenuId"
    ON "PermissionMenu" ("PermissionId", "MenuId");
CREATE INDEX "IX_PermissionMenu_MenuId" ON "PermissionMenu" ("MenuId");

-- ---------------------------------------------------------------------------
-- PermissionEndpoint
-- ---------------------------------------------------------------------------
CREATE TABLE "PermissionEndpoint" (
    "Id"             uuid         NOT NULL,
    "PermissionId"   uuid         NOT NULL,
    "ServiceName"    text         NOT NULL DEFAULT '',
    "Endpoint"       text         NOT NULL,
    "Method"         text         NOT NULL,
    "CreatedAt"      timestamptz  NOT NULL,
    "CreatedBy"      uuid         NULL,
    "UpdatedAt"      timestamptz  NULL,
    "LastModifiedBy" uuid         NULL,
    CONSTRAINT "PK_PermissionEndpoint" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX "IX_PermissionEndpoint_PermissionId_Service_Endpoint_Method"
    ON "PermissionEndpoint" ("PermissionId", LOWER("ServiceName"), LOWER("Endpoint"), UPPER("Method"));
CREATE INDEX "IX_PermissionEndpoint_Service_Endpoint_Method"
    ON "PermissionEndpoint" (LOWER("ServiceName"), LOWER("Endpoint"), UPPER("Method"));

-- ---------------------------------------------------------------------------
-- ServiceEndpoint
-- ---------------------------------------------------------------------------
CREATE TABLE "ServiceEndpoint" (
    "Id"             uuid         NOT NULL,
    "ServiceName"    text         NOT NULL,
    "Controller"     text         NOT NULL,
    "Endpoint"       text         NOT NULL,
    "Method"         text         NOT NULL,
    "Description"    text         NULL,
    "CreatedAt"      timestamptz  NOT NULL,
    "CreatedBy"      uuid         NULL,
    "UpdatedAt"      timestamptz  NULL,
    "LastModifiedBy" uuid         NULL,
    CONSTRAINT "PK_ServiceEndpoint" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX "IX_ServiceEndpoint_ServiceName_Endpoint_Method"
    ON "ServiceEndpoint" (LOWER("ServiceName"), LOWER("Endpoint"), UPPER("Method"));
CREATE INDEX "IX_ServiceEndpoint_ServiceName"
    ON "ServiceEndpoint" (LOWER("ServiceName"));
