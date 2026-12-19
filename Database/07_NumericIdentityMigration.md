> **Historical implementation and test specification only.** The earlier isolated database creation/reset workflow and all `Test-FreshSetup.ps1` commands are retired. Do not execute these fixture tests on the sole business database. Follow root `DATABASE_SETUP.md` for the existing database upgrade and read-only verification. Earlier runtime statements describe their original checkpoint, not current acceptance.

# Numeric Identity migration — mandatory release gate

Baseline inspected: `730e8fa109030b29e20cf35da9839b7b5d08c702`. The three committed migrations still use default string-key Identity. This document is a design and verification contract; the conversion has **not** been executed or accepted.

## Required target

Keep ASP.NET Core Identity with INT keys. Map Users.UserId and Roles.RoleId to generated INT identity columns; map role claims to RolePermissions, user role assignments to UserRoles, user claims/logins/tokens to their simple names. Keep normalized names, password hashes, security/concurrency stamps and login/token values intact. Keep composite relationship keys where appropriate. Branches, products, parties and vehicles already have integer entity IDs; review their physical column names without changing business codes.

## Dependency inventory

| Existing reference | Target rule |
| --- | --- |
| AspNetUserRoles.UserId / RoleId | Map both through distinct user and role dictionaries. |
| AspNetUserClaims, AspNetUserLogins, AspNetUserTokens | Map UserId; preserve claim/login/token payloads and composite keys. |
| AspNetRoleClaims.RoleId | Map RoleId; preserve permission claim strings. |
| UserBranches.UserId | Map UserId, retain BranchId and uniqueness. |
| ModuleChanges.UserId | Map actor when known; preserve historical legacy reference if an account no longer exists. |
| LoginAudits.UserId | Map known users; retain null/legacy historical references without inventing an account. |
| AccessAudits.ActorId / TargetId | Map actor as a user. TargetId is polymorphic: determine target kind from action and historical record before mapping; retain legacy target and original audit payload when ambiguous. |
| AccountController / AccessControl / Users / Roles / AdminSetup / DevelopmentSetup / Settings / Operations | Update Identity generic types, DTOs, identifiers, claim parsing, session and all audit writers together. |

## Safe implementation order

1. Run 06_IdentityKeyPreflight.sql on the correct local database. Inventory every additional dependency, including custom foreign keys, audit columns, triggers, indexes and stored procedures. Take a full backup and verify a restore to a separate test database. Record exact row counts and relationship checks.
2. Design a single incremental EF migration against the current snapshot. Never delete or rewrite applied migrations. Build separate staging maps for users and roles; allocate numeric IDs deterministically from stable legacy keys. Do not infer user ID from username. Use controlled staging and explicit column lists; never convert GUID text using CAST/ALTER COLUMN.
3. Recreate affected structures with correct numeric PK/FK and trusted constraints; copy password hashes, claims, roles, assignments and history without exposing secrets in reports. Preserve unresolved historic references and explain target type. Check exact row counts and relationship equivalence before removing any staging or legacy structures. Ensure generated identity values cannot collide with copied rows.
4. Update the application and migrations/snapshot/generated deployment SQL as one compatible release. Reject old session identifiers and invalidate old authentication cookies; require login again. Rehearse rollback by restoring backup with old compatible application.
5. Verify real login, role editing, active/inactive user handling, permission revocation, branch assignment, password rotation and all audit pages. Rehearse both fresh database creation and existing database conversion; do not deploy to the existing development database until the isolated conversion succeeds.
6. Report actual build/SQL/browser results and push only the verified implementation. Automatic startup must not silently execute this high-risk key conversion on a populated database.

## Acceptance

Numeric key types are checked in sys.columns, all foreign keys enabled/trusted, exact source/target row counts and relationship equivalence, known development account authenticates without resetting its password, standard permissions and branch assignments survive, and historical audits remain readable. No plaintext password or token appears in GitHub, test reports or logs.

Status: pending implementation and isolated SQL acceptance. No destructive SQL is authorized by this document.
