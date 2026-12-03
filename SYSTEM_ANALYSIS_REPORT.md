# Customer Support System — System Analysis & Role-Based Test Plan

> Scope: the whole repository (`Api/` .NET 8/9 backend + `Client/` React 19/Vite SPA).
> Purpose: explain *how the logic is actually implemented*, then give a concrete,
> data-driven way to test every role and the rules that must hold.

---

## 1. Executive summary

This is an enterprise **customer-support operations platform** (branded "DAF Support")
built around two service motions:

| Motion | Meaning | Core entities |
|---|---|---|
| **Proactive** | Scheduled customer "touchpoints" (calls/visits) recorded with CSAT feedback | `WeeklySchedule` → `ScheduleItem` → `Feedback` |
| **Reactive** | Support tickets with SLA, conversation thread, warranty gating | `Ticket` → `TicketMessage` |
| **Commercial** | Campaigns → leads → conversion into a customer organization | `Campaign` → `Lead` → `Organization`/`Project` |
| **Self-service** | Client portal for tickets and expansion requests | `PortalServiceRequest` |

Nine fixed roles drive everything (`UserRole`, stored as a string column):

| Role | Module | Responsibility |
|---|---|---|
| `Admin` | Platform | Organizations, projects/modules, and all users; role/permission administration, configuration, assignments, commercial, reports |
| `Director` | Executive | Read-all across marketing, support, customers, staff, and project status; feedback/ticket edits; report export |
| `SupportHead` | Support | Team lead: project/module assignments, schedules, ticket assignment, feedback escalation |
| `SupportAgent` | Support | Executes touchpoints, records feedback, works tickets |
| `MarketingHead` | Marketing | Team lead: campaigns/leads, assigns Sales representatives, marketing team directory |
| `Sales` | Marketing | Owns commercial opportunities |
| `SocialMedia` | Marketing | Campaigns and social channels |
| `CustomerRelations` | Marketing | Customer/organization relationships (marketing-only) |
| `Customer` | Customer | Client-portal self-service for their organization |

Roles are an **enum column on the user** (not an Identity `Roles` table), and permissions are a
**JSON file** (`permissions.json`) merged with per-user "direct claims". A data migration renames
the legacy values (`TeamLead→SupportHead`, `MarketingLead→MarketingHead`,
`ClientPortalUser→Customer`).

**Architecture at a glance**

- **Api** (`Api/Api`) — controllers, dynamic-permission authorization plumbing, JWT setup, global exception middleware, a background reschedule worker.
- **Implementation** (`Api/Implementation`) — all business logic (services), EF Core `ApplicationDbContext`, DTOs, helpers (`SecurityHelper`, `JwtSettings`), exceptions.
- **Infrustructure** (`Api/Infrustructure`) — entities + enums only.
- **Client** (`Client/src`) — role-gated SPA; per-module page trees (Admin, support, marketing, director, customer portal), a thin typed API layer, `AuthContext` holding JWT + profile.

Request pipeline (in order, `Program.cs`):

```
GlobalExceptionMiddleware (security headers + JSON error envelope)
 → Swagger (dev only) → HttpsRedirection → CORS("AllowClientApp")
 → Authentication (JWT bearer) → Authorization (dynamic policy provider) → MapControllers
```

Startup also runs `Database.MigrateAsync()`, `RoleService.EnsureDefaultRolesAsync()`, and
`UserService.EnsureAdminUserAsync()` (seeds `jo` / `P@ssw0rd`).

---

## 2. Identity, authentication, and authorization — how it is implemented

### 2.1 Identity model

`ApplicationUser : IdentityUser` adds:

- `FullName`
- `Role` (`UserRole` enum, stored as **string** via `HasConversion<string>()`, indexed)
- `OrganizationId` (nullable FK → `Organization`, used for the client portal tenant)
- `CreatedAt`, `IsActive`

The Identity schema is trimmed: `AspNet` prefixes are removed (`Users`, `UserClaims`,
`UserLogins`, `UserTokens`), and several columns are **ignored** in EF:
`NormalizedEmail`, `EmailConfirmed`, `SecurityStamp`, `ConcurrencyStamp`,
`PhoneNumberConfirmed`, `TwoFactorEnabled`, **`LockoutEnd`, `LockoutEnabled`**.

A `CustomUserStore : UserOnlyStore` only overrides `FindByEmailAsync` to be
case-insensitive. Password policy: **min 6, requires digit + lowercase**
(no uppercase/symbol requirement).

### 2.2 Login flow (`AuthService.LoginAsync`)

1. Resolve identifier from `username`/`email`/`usernameOrEmail` (all aliases collapse to `Username`).
2. `FindByNameAsync` then `FindByEmailAsync`.
3. Reject if user missing **or** `IsActive == false` — same generic message
   `"Invalid username or password."` (anti-enumeration).
4. Lockout check, then `CheckPasswordAsync` on `SecurityHelper.DecryptIfEncrypted(password)`
   (payloads may be AES-encrypted *or* plain — the helper falls back gracefully).
5. On failure `AccessFailedAsync`; on success `ResetAccessFailedCountAsync`.
6. Issue JWT with claims: `NameIdentifier`, `Email`, `Name`, **`Role`**, `Jti`,
   and **`OrganizationId`** (only when set). Expiry 24 h (`JwtSettings.ExpiryInHours`).
   Issuer `CustomerSupportApi`, audience `CustomerSupportClient`, HMAC-SHA256.

> `AuthService.RegisterAsync` exists but is **not exposed** — `AuthController` only has
> `POST /api/auth/login`. All users are created through `POST /api/users` by an Admin.

### 2.3 The permission engine (the important part)

There is **no role table and no `[Authorize(Roles=...)]`-driven security** for most endpoints.
Instead:

```
[HasPermission("Tickets.Create")]
   └─ inherits [Authorize(Policy = "Permission:Tickets.Create")]
        └─ PermissionPolicyProvider builds a policy with PermissionRequirement
             └─ PermissionAuthorizationHandler (DI scope)
                  └─ IPermissionService.HasPermissionAsync(userId, permission)
```

`PermissionService` calculates **effective permissions** as:

```
effective = RoleDefaults[user.Role]  ∪  direct "Permission" claims on the user
```

- `RoleDefaults` comes from `permissions.json` (`roleDefaultPermissions`), loaded once into a
  static cache; `"*"` expands to every permission in the catalog.
- The user is re-read **from the database per request**, so `user.Role` is current and
  **permission/role changes take effect on the next call without a new token**.
- Direct claims are added/removed via `Users.ManagePermissions`.
- `PUT /api/permissions/roles` rewrites `permissions.json` on disk and refreshes the cache.
- `POST /api/permissions/reload` clears the static cache.

Consequences worth knowing:

1. **Token role is stale; DB role is live.** `[Authorize(Roles=AppRoles.InternalStaff)]`
   (`Admin,Director,MarketingHead,SupportHead`, used on the portal-review endpoint) and
   `User.IsInRole(AppRoles.Customer)` (portal tenant resolution) read the **JWT claim**. If an
   Admin demotes a user, the old token still satisfies those two checks for up to 24 h.
   Permission checks are immediate. After the role-rename migration, tokens issued before the
   upgrade carry the old claim names — re-login.
2. `permissions.json` is the single source of truth for role defaults and is copied to the
   output directory (`Api.csproj`, `PreserveNewest`). It is also **mutated at runtime**, so
   the file must be writable by the process in production.
3. The client never sees plaintext permissions: `PermissionService` returns
   `SecurityHelper.EncryptList(...)` (AES-256-CBC, IV-prefixed Base64) and `UserService`
   then encrypts *again* (double encryption on `/api/users/{id}`). The SPA never decrypts and
   only gates screens by **role**, so this is cosmetic today — but any future
   permission-driven UI will not work without a decrypt step or a plaintext DTO.

### 2.4 Role → permission matrix (from `permissions.json`)

Role columns: **Ad**=Admin, **Di**=Director, **SH**=SupportHead, **SA**=SupportAgent,
**MH**=MarketingHead, **Sa**=Sales, **SM**=SocialMedia, **CR**=CustomerRelations, **Cu**=Customer.

| Permission | Ad | Di | SH | SA | MH | Sa | SM | CR | Cu |
|---|:--:|:--:|:--:|:--:|:--:|:--:|:--:|:--:|:--:|
| Users.View | ✅ | ✅ | ✅ | – | ✅ | – | – | – | – |
| Users.Create / Edit / Delete | ✅ | – | – | – | – | – | – | – | – |
| Users.ManageRoles / ManagePermissions | ✅ | – | – | – | – | – | – | – | – |
| Roles.View | ✅ | ✅ | – | – | – | – | – | – | – |
| Roles.Manage | ✅ | – | – | – | – | – | – | – | – |
| Organizations.View | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | – | ✅ | – |
| Organizations.Create / Edit / Delete | ✅ | – | – | – | – | – | – | – | – |
| Projects.View | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | – | ✅ | – |
| Projects.Create / Edit / Delete | ✅ | – | – | – | – | – | – | – | – |
| Modules.View | ✅ | ✅ | ✅ | ✅ | – | – | – | – | – |
| Modules.Create / Edit / Delete | ✅ | – | – | – | – | – | – | – | – |
| Assignments.View | ✅ | ✅ | ✅ | ✅ | – | – | – | – | – |
| Assignments.Manage | ✅ | – | ✅ | – | – | – | – | – | – |
| Schedules.View | – | ✅ | ✅ | ✅ | – | – | – | – | – |
| Schedules.Create / Assign | – | – | ✅ | – | – | – | – | – | – |
| Schedules.Execute | – | – | ✅ | ✅ | – | – | – | – | – |
| Feedbacks.View | – | ✅ | ✅ | ✅ | – | – | – | – | – |
| Feedbacks.Create | – | – | ✅ | ✅ | – | – | – | – | – |
| Feedbacks.Edit | – | ✅ | ✅ | – | – | – | – | – | – |
| Reports.View | ✅ | ✅ | ✅ | – | ✅ | – | – | – | – |
| Reports.Export | ✅ | ✅ | – | – | – | – | – | – | – |
| Tickets.View | ✅ | ✅ | ✅ | ✅ | – | – | – | – | – |
| Tickets.Create | ✅ | – | ✅ | ✅ | – | – | – | – | – |
| Tickets.Edit | ✅ | ✅ | ✅ | ✅ | – | – | – | – | – |
| Tickets.Assign | ✅ | – | ✅ | – | – | – | – | – | – |
| Tickets.Resolve | ✅ | – | ✅ | ✅ | – | – | – | – | – |
| Commercial.View / Manage | ✅ | ✅ | – | – | ✅ | ✅ | ✅ | ✅ | – |
| Commercial.Convert | ✅ | ✅ | – | – | ✅ | ✅ | – | – | – |
| Configuration.View / Manage | ✅ | – | – | – | – | – | – | – | – |
| Portal.Access / Tickets.View / Tickets.Create / Requests.Create | – | – | – | – | – | – | – | – | ✅ |

Counts: Admin 34, Director 16, SupportHead 19, SupportAgent 12, MarketingHead 7, Sales 5,
SocialMedia 2, CustomerRelations 4, Customer 4.

> `Reports.View` / `Reports.Export` exist in the catalog but **no controller applies them**.
> Analytics are guarded by `Tickets.View` and `Feedbacks.View` instead (see §6, finding #8).

**Non-obvious consequences of this matrix (test these):**

- **Admin is a platform *and* delivery-setup admin**: it creates organizations, projects/modules,
  and team assignments, runs the ticket desk and commercial suite, and owns reports — but it has
  **no `Schedules.*` or `Feedbacks.*`**. Those stay in the support module with `SupportHead`.
- **Director is read-mostly**: can view Projects/Modules/Assignments/Schedules, edit feedback,
  edit tickets, run the whole commercial suite, and export reports — but **cannot create**
  projects, schedules, feedback, or tickets.
- **SupportHead is the support operational owner**: assigns agents, creates/generates schedules,
  executes items, records and escalates feedback, assigns/resolves tickets, and reads the user
  directory — but **cannot create projects/modules** (Admin owns that) and has no commercial.
- **Marketing roles share the commercial suite, not the support desk**:
  `MarketingHead` also reads users and reports; `Sales` and `MarketingHead` can convert won
  opportunities; `SocialMedia` and `CustomerRelations` can manage leads/campaigns but **cannot
  convert** and have no ticket access. `CustomerRelations` is a marketing-only role.
  Only Admin/Director/MarketingHead can list Sales reps (`Users.View`), which drives the
  pipeline's Account Representative dropdown.
- **Customer has zero `/api/*` operational permissions**; all its functionality lives on
  `/api/clientportal/*`, guarded only by `[Authorize]` plus tenant resolution from the
  `OrganizationId` claim.

### 2.5 Endpoint → permission map

| Resource | Route prefix | Notes |
|---|---|---|
| Auth | `/api/auth/login` | anonymous |
| Public leads | `/api/public/leads` | `[AllowAnonymous]`, 5 req / 10 min / IP |
| Users | `/api/users` | `Users.*`; `GET /me`, `PUT /profile`, `GET|PUT /{id}/permissions`, `PUT /{id}/roles`, `PUT /{id}/status?isActive=`, `PUT /{id}/password` |
| Permissions/Roles | `/api/permissions` | `GET` catalog, `GET /roles`, `PUT /roles`, `GET /me`, `POST /reload` |
| Organizations | `/api/organizations` | `Organizations.*` |
| Projects + Modules | `/api/projects`, `/api/projects/{id}/modules` | `Projects.*` / `Modules.*` mixed on one controller |
| Assignments | `/api/assignments` | `Assignments.View|Manage` |
| Schedules | `/api/schedules` | `Schedules.View|Create|Assign|Execute`; items under `/{id}/items`, `items/{itemId}` |
| Feedbacks | `/api/feedbacks` | `Feedbacks.View|Create|Edit`; escalate is `Feedbacks.Edit` |
| Tickets | `/api/tickets` | `Tickets.View|Create|Edit|Assign|Resolve`; messages require `Tickets.View` |
| Commercial | `/api/campaigns`, `/api/leads` | `Commercial.View|Manage|Convert` |
| Portal | `/api/clientportal` | `[Authorize]` + org claim; review endpoint is `[Authorize(Roles=Admin,Director,MarketingHead,SupportHead)]` |
| Notifications | `/api/notifications` | `[Authorize]` only; always scoped to the caller's `userId` |
| Configuration | `/api/configuration` | `Configuration.View|Manage` |

> Note: `GET /api/users/{id}` and `PUT /api/users/profile` have **no** permission attribute —
> any authenticated user can read *any* user's profile by id (`IDOR`), and read
> `OrganizationId`/role of others. See §6.

---

## 3. Domain model and invariants

```
Organization 1─* Project 1─* ProjectModule
     │               │             │
     └─* ContactPerson ─────────────┘   (a contact belongs to org + project [+ module])
                     │
                     └─* ScheduleItem *─1 WeeklySchedule
                                │
                                └─1 Feedback ──(optional, 1:1)──> Ticket

Ticket 1─* TicketMessage
Lead *─1 Campaign ; Lead ──> Organization (converted)
PortalServiceRequest ──> Organization, Project, User ; ──optionally──> Lead
```

Invariants enforced in `ApplicationDbContext.OnModelCreating`:

- `Users.Role` string, indexed; `Users.Email`, `Users.OrganizationId` indexed.
- `Feedback` is **strictly 1-to-1** with `ScheduleItem` (unique FK + `DeleteBehavior.Cascade`).
- Check constraint `CK_Feedback_Rating`: `Rating BETWEEN 1 AND 5`.
- `Tickets.TicketNumber` is **unique**; indexes on Status/Priority/SlaDeadline/assignee.
- Deletes are mostly `Restrict` to protect the audit chain (org/project/user references).
- `WeeklySchedule` unique-ish by `(Year, WeekNumber)` index (not unique).

---

## 4. Business logic, service by service

### 4.1 Schedule generation (`ScheduleService.GenerateScheduleItemsAsync`)

This is the platform's signature algorithm.

1. Load the target `WeeklySchedule` and **all `SupportAssignment` rows where `IsActive`**.
   If none → `400` "No active project/module team member assignments found…".
2. Build the cycle day list from `WeekStartDate.Date` → `WeekEndDate.Date` (inclusive).
3. Build `existingSlots = {(userId, contactId, day)}` from items already in the schedule,
   so **re-running the generator is idempotent per day**.
4. Read system config (`DefaultDailyTouchpointTarget`, `MaxDailyTouchpointTarget`, clamped 1–10).
5. For each assignment:
   - `perDay = min(assignment.DailyTouchpointTarget, configuration.Max, contacts.Count)`
   - Contacts = active contacts of the project; if the assignment is module-scoped, it accepts
     **module contacts + project-level contacts (`ProjectModuleId == null`)**.
     Ordered by `IsPrimary DESC, FullName`.
   - If no contacts → assignment is skipped and logged (never fails the batch).
   - Round-robin over contacts across days; for slot `s` on `day`, hour = `9 + s`
     (09:00, 10:00, … ⇒ max 10/day ⇒ 09:00–18:00).
   - `existingSlots.Add(...)` acts as the dedupe guard.
6. If anything was created: schedule status → `Active`, save, and notify **each distinct agent**
   (`ScheduleAssignment`).
7. Return the freshly hydrated schedule.

**Rescheduling** (`RescheduleOverdueTouchpointsAsync`, also run every 15 min by
`TouchpointRescheduleWorker` after a 10 s startup delay):

- Candidates: `Pending` with `ScheduledDate.Date < today`, **or** `Skipped` with
  `ScheduledDate <= now`.
- A touchpoint skipped *today* is retried from **tomorrow**.
- Searches active schedules with `WeekEndDate >= earliestDate`, preferring the source schedule,
  then earliest week. Never books the same contact twice for an agent in one day
  (`usedContactDay`), never double-books an agent slot (`usedAgentSlot`).
- Same-day slots must be **in the future** (`max(9, now.Hour + 1)` … 18:00).
- A `SemaphoreSlim(0)` guard prevents overlapping runs. Unplaceable items are counted as
  `UnplacedCount` and left untouched.
- Notifies each affected agent (`ScheduleUpdate`).

> **Known gap for testing:** there is **no HTTP endpoint to create `ContactPerson`** rows.
> Contacts are created *only* by `LeadService.ConvertLeadToClientAsync` (one primary contact).
> Generating a meaningful schedule therefore requires either converting leads or inserting
> contacts via SQL (see §7.2).

### 4.2 Feedback and escalation

- `CreateFeedbackAsync` is an **upsert on `ScheduleItemId`** (1:1 invariant). Rating is
  `Math.Clamp(1..5)`. `Resolved/Closed` stamps `ResolvedAt`, otherwise clears it.
- `FeedbacksController` hides seeded/noise feedback by filtering
  `Remarks` starting with `"Auto-generated"` or containing `"positive reception"`.
- **Escalation** (`POST /api/feedbacks/{id}/escalate` or
  `POST /api/tickets/escalate-from-feedback/{feedbackId}`):
  1. Loads feedback → schedule item → contact → project.
  2. **Idempotent**: if a ticket already has `EscalatedFromFeedbackId == feedbackId`, returns it.
  3. Priority mapping is a **direct enum cast** `(TicketPriority)(int)FeedbackPriority`
     (Low=0, Medium=1, High=2, Blocker=3 — the two enums are aligned on purpose).
  4. Auto-assigns to the touchpoint's `AssignedUserId` unless overridden.
  5. Channel = `ProactiveEscalation`; `FailureType` = `CompleteOutage` for Blocker else
     `SevereDegradation`.
  6. Writes an audit line into `Feedback.ResolutionNotes`
     (`[Auto-Escalated to Reactive Ticket DAF-TCK-… on …]`).

### 4.3 Tickets and Ethiopian SLA (`TicketService`, `EthiopianSlaCalculator`)

- **Ticket number**: `DAF-TCK-{yyMM}-{seq:D4}`, where `seq = count of tickets created this month + 1`.
  ⚠️ Count-based numbering is racy under concurrency and collides with the unique index.
- **Warranty gate**: `warrantyStart = Project.StartDate ?? Project.CreatedAt`;
  `expiry = warrantyStart + SupportWindowMonths` (default 12). Outside the window the ticket is
  flagged `IsWarrantyCovered = false` and gets a **hardcoded** `OutOfScopeQuoteETB = 1500.00`.
- **SLA**: working-hour calendar in **EAT (UTC+3)**:
  - Mon–Fri: 08:30–12:30 and 13:30–17:30
  - Sat: 08:30–12:30
  - Sun: closed
  - Blocker 4 h, High 8 h, Medium 24 h, Low 48 h of *working* time.
  - `CalculateDeadline` walks the calendar in minutes and returns UTC.
  - `SlaConsumedPercent` is **wall-clock** elapsed / total (not working hours), so a
    Fri-evening ticket can read 100% consumed while still "in SLA" in working-hour terms.
- **Lifecycle**: `New → Assigned → InProgress → PendingCustomer → Resolved → Closed`.
  Creating with an assignee sets `Assigned`. `Assign` promotes `New → Assigned`.
  Adding a message promotes `New`/`PendingCustomer → InProgress`.
  Priority change on a non-resolved ticket **recalculates** the deadline from `CreatedAt`.
  `Resolve` stamps `ResolvedAt`, summary, and recomputes `SlaBreached`.
- `SlaBreachedOnly` filter also treats *live past-deadline* tickets as breached.
- Analytics: open/in-progress/resolved, critical = High+Blocker, compliance = resolved-without-breach / resolved.

### 4.4 Client portal and multi-tenancy

`ClientPortalController.GetEffectiveOrganizationId()`:

- **Customer** → must have an `OrganizationId` claim, else `403 Forbidden`.
  The `organizationId` query parameter is **ignored** → no tenant escaping.
- **Staff** (Admin/Director/MarketingHead/SupportHead/SupportAgent — anything non-customer) →
  uses the `organizationId` query override, else their own claim, else `400`.

Portal service enforces:
- Ticket/project must belong to that organization (`400` otherwise).
- `GetClientTicketByIdAsync` **strips internal notes**.
- `AddClientTicketMessageAsync` forces `IsInternalNote = false`.
- Service-request review (`[Authorize(Roles=Admin,Director,MarketingHead,SupportHead)]`) can
  **auto-create a commercial `Lead`** (`GenerateCommercialOpportunity = true` default) and
  back-links `GeneratedLeadId`.

### 4.5 Commercial

- Leads carry `Source`, `Stage` (`New→Contacted→DemoScheduled→ProposalSent→Negotiation→Won/Lost`),
  value in ETB, and optional campaign/sales owner.
- **MarketingHead assigns Sales reps** from the pipeline's *Account Representative* column
  (`PUT /api/leads/{id}` with `assignedSalesUserId`); the create-lead modal lists only `Sales`
  users. Sales, SocialMedia, and CustomerRelations manage the same leads; only Admin, Director,
  MarketingHead, and Sales can convert.
- **Conversion** (`POST /api/leads/{id}/convert-to-client`) is a single atomic `SaveChanges` that
  creates Organization → primary ContactPerson → Project (`SupportWindowMonths`) → one
  `ProjectModule` per comma/semicolon-separated "interested module" (or a default core module)
  → optional `SupportAssignment` → marks the lead `Won` + `ConvertedOrganizationId`.
  Re-conversion returns `400`.
- Public intake (`/api/public/leads`) sanitizes input, validates email/phone, and notifies all Directors.

### 4.6 Notifications

Everything funnels through `NotificationService` (`CreateNotificationAsync` for a user,
`CreateNotificationForRoleAsync` broadcasting to all active users in a role).
Callers wrap notifications in `try/catch` so notification failures never fail the business
operation. Events seen: assignment, schedule assignment/update/reassign, skipped touchpoint →
SupportHead, ticket assigned/reassigned, new customer ticket → SupportHead, expansion request →
Director **and** MarketingHead, new inbound lead → Director.

### 4.7 Cross-cutting behavior

- **Global error envelope**: all errors become
  `{ success:false, message, statusCode, errors?, traceId, timestamp }` with security headers
  (`X-Content-Type-Options`, `X-Frame-Options: DENY`, `X-XSS-Protection`, `Referrer-Policy`).
- **Enum JSON**: `JsonStringEnumConverter` — send `"High"`, `"SoftwareBug"`, `"Active"`; numeric
  values also parse. Responses are numbers + `*Name` companion properties (e.g. `priority`, `priorityName`).
- **Response shape**: `{ success, message, statusCode, data, timestamp }`; the SPA unwraps `data`
  and camel-cases keys.
- **Encryption-in-transit fields**: `password`, `newPassword`, `permissions[]` accept either
  AES ciphertext or plaintext (`DecryptIfEncrypted` fallback), which makes plain JSON testing easy.

---

## 5. Frontend logic

- `AuthContext` bootstraps from `localStorage` (`auth_token`, `auth_user`, `auth_permissions`),
  calls `GET /users/me` to refresh, and logs out on any `401` from a non-login endpoint
  (`auth_unauthorized` window event).
- `role` is normalized by `toUserRole()` (accepts number, numeric string, or name, including the
  legacy names `TeamLead`/`MarketingLead`/`ClientPortalUser` mapped to the new enum values).
- **Authorization in the SPA is role-based, not permission-based**:
  `App.tsx` switches on `role` to pick the screen tree; `Sidebar.tsx` switches on `role` for nav.
  `hasPermission()` exists but is never used and would always be `false` (encrypted values).
  Marketing roles share the commercial pipeline; MarketingHead additionally gets a read-only
  team directory, and SupportHead gets projects (read-only), assignments, planner, and reports.
- Tab state is persisted in `localStorage.active_tab` and can survive a logout/login of a
  different role — logout clears it, but a hard refresh after a role switch can land on a
  screen that is not in the new role's `switch` (falls to the default view of that role).
- Dev wiring: SPA on `http://localhost:5173`, API on `http://localhost:5163/api`
  (`Client/src/environments/environment.ts`), Swagger at `http://localhost:5163/swagger`.

---

## 6. Findings / risks (code-level, prioritized)

| # | Severity | Finding | Where |
|---|---|---|---|
| 1 | High | **IDOR**: `GET /api/users/{id}` has no permission attribute; any authenticated user can read any profile (including role and org) | `UsersController.GetUserById` |
| 2 | High | **Portal access is not permission-gated**: `/api/clientportal/*` only requires authentication. Any staff account (e.g. a SupportAgent) can pass `?organizationId=<any>` and read that tenant's dashboard and tickets | `ClientPortalController` |
| 3 | Medium | **Account lockout is inert**: `LockoutEnabled`/`LockoutEnd` are `Ignore`d in EF and `LockoutEnabled` defaults to `false`, so `AccessFailedAsync` never locks. 5-attempt policy is configured but cannot trigger | `ApplicationDbContext`, `Program.cs` |
| 4 | Medium | **Ticket number race**: monthly `count()+1` + unique index ⇒ concurrent creates can throw a 500 instead of `409` | `TicketService.CreateTicketAsync` |
| 5 | Medium | **Stale role in token**: role changes don't invalidate JWTs; `[Authorize(Roles=…)]` and `IsInRole` trust the claim for up to 24 h (permission checks are live) | `AuthService`, `ClientPortalController` |
| 6 | Medium | **No ContactPerson API**: schedules can only be generated from contacts created by lead conversion or direct SQL | controller surface |
| 7 | Medium | **Customer users cannot be linked to an org via the API**: `CreateUserDto`/`UpdateUserDto` have no `OrganizationId`, so portal accounts need a DB update | `UserMgtDtos`, `UsersPage` |
| 8 | Low | **`Reports.View` / `Reports.Export` are catalog-only**: no controller applies them. Reporting is enforced indirectly by `Tickets.View` (ticket analytics) and `Feedbacks.View` (feedback analytics), so the two permissions grant nothing on their own | `permissions.json`, all controllers |
| 9 | Low | **Double encryption** of permission lists on `/api/users/{id}` (`GetUserPermissionsAsync` already encrypts, `UserService` encrypts again) | `UserService.GetUserByIdAsync` |
| 10 | Low | **Hardcoded out-of-scope quote** (1500 ETB) and no approval endpoint wiring for `OutOfScopeQuoteApproved` | `TicketService` |
| 11 | Low | `SlaConsumedPercent` mixes wall-clock elapsed with working-hour total | `EthiopianSlaCalculator` |
| 12 | Low | `GET /api/notifications` returns a bare object (no `ApiResponse` envelope) — inconsistent with the rest | `NotificationsController` |
| 13 | Low | SPA calls `/permissions/catalog` (404; real route is `GET /api/permissions`) in `usersApi.getRolesCatalog` | `Client/src/api/usersApi.ts` |
| 14 | Low | `AuthService.RegisterAsync` is dead code (no endpoint) | `AuthService` |
| 15 | Low | `RolePermissionsPage.tsx` renders a **hardcoded** 9-role matrix instead of the catalog from `permissions.json`, so it can drift from server state | `Client/src/pages/admin/RolePermissionsPage.tsx` |
| 16 | Info | `permissions.json` is rewritten at runtime — must be writable and shared across instances | `PermissionService` |
| 17 | Info | The `RenameUserRolesForModuleStructure` migration rewrites legacy role values, but already-issued JWTs keep the old claim names; `IsInRole`/`[Authorize(Roles)]` checks need a re-login (permission checks are live) | migration, `AuthService` |

---

## 7. How to test — environment and data

### 7.1 Environment

```bash
# Backend (repo root)
dotnet run --project Api/Api/Api.csproj        # http://localhost:5163, Swagger /swagger

# Frontend
cd Client && npm install && npm run dev       # http://localhost:5173
```

DB: SQL Server, `Server=.;Database=CustomerSupportDb;Trusted_Connection=True`
(`Api/Api/appsettings.json`). Migrations apply automatically on boot, and the admin is seeded.

**Seeded admin:** username `jo`, email `joz@gmail.com`, password `P@ssw0rd`.

> Tip: use `curl`/Swagger rather than the UI for negative tests — the UI mostly hides actions by
> role, so it cannot prove that the *server* rejects them.

Set a shell helper:

```bash
API=http://localhost:5163/api
login() { curl -s -X POST "$API/auth/login" -H 'Content-Type: application/json' \
  -d "{\"username\":\"$1\",\"password\":\"$2\"}" | python -c "import sys,json;print(json.load(sys.stdin)['tokenData']['token'])"; }
ADMIN=$(login jo 'P@ssw0rd')
auth() { echo "Authorization: Bearer $1"; }
```

### 7.2 Seed data for all roles

**Step 1 — users (Admin only).** Create one account per role:

```bash
mkuser() { # $1=token $2=fullName $3=username $4=email $5=roleName
  curl -s -X POST "$API/users" -H "$(auth $1)" -H 'Content-Type: application/json' -d "{
    \"fullName\":\"$2\",\"userName\":\"$3\",\"email\":\"$4\",
    \"password\":\"P@ssw0rd\",\"phoneNumber\":\"+2519110$((RANDOM%1000))\",
    \"role\":\"$5\"
  }"; echo; }

mkuser "$ADMIN" "Selam Support Head" supporthead1 supporthead1@daf.test SupportHead
mkuser "$ADMIN" "Abebe Support"      agent1       agent1@daf.test       SupportAgent
mkuser "$ADMIN" "Hana Support"       agent2       agent2@daf.test       SupportAgent
mkuser "$ADMIN" "Dawit Director"     director1    director1@daf.test    Director
mkuser "$ADMIN" "Meron Marketing"    mhead1       mhead1@daf.test       MarketingHead
mkuser "$ADMIN" "Sara Sales"         sales1       sales1@daf.test       Sales
mkuser "$ADMIN" "Brook Social"       social1      social1@daf.test      SocialMedia
mkuser "$ADMIN" "Ruth Relations"     relations1   relations1@daf.test   CustomerRelations
mkuser "$ADMIN" "Customer Rep"       portal1      portal1@daf.test      Customer
```

**Step 2 — customer tenant and project.** Admin creates both the organization and the project
(Admin now has `Projects.Create`):

```bash
ORG=$(curl -s -X POST "$API/organizations" -H "$(auth $ADMIN)" -H 'Content-Type: application/json' \
  -d '{"name":"Acme Trading PLC","isActive":true,"email":"ops@acme.test","phone":"+251911223344","address":"Addis Ababa"}' \
  | python -c "import sys,json;print(json.load(sys.stdin)['data']['id'])")

PROJ_JSON=$(curl -s -X POST "$API/projects" -H "$(auth $ADMIN)" -H 'Content-Type: application/json' -d "{
  \"organizationId\":\"$ORG\",\"name\":\"Acme ERP Rollout\",\"description\":\"Phase 1\",
  \"status\":\"Active\",\"startDate\":\"2026-11-01T00:00:00Z\",
  \"contactPersonName\":\"Mesfin Bekele\",\"contactPersonPhone\":\"+251911556677\",
  \"modules\":[{\"name\":\"Inventory\",\"version\":\"v2.0\"},{\"name\":\"Payroll\",\"version\":\"v1.4\"}]
}")
echo "$PROJ_JSON"
PROJ=$(echo "$PROJ_JSON" | python -c "import sys,json;print(json.load(sys.stdin)['data']['id'])")
```

**Step 3 — contact persons.** No API exists. Use the commercial path (creates exactly one
contact) *or* insert directly. Commercial path (Admin/Director/MarketingHead/Sales have
`Commercial.Manage`):

```bash
LEAD=$(curl -s -X POST "$API/leads" -H "$(auth $ADMIN)" -H 'Content-Type: application/json' -d '{
  "fullName":"Mesfin Bekele","organizationName":"Acme Trading PLC",
  "email":"mesfin@acme.test","phoneNumber":"+251911556677","region":"Addis Ababa",
  "source":"DirectReferral","estimatedValueETB":450000,
  "interestedModules":"Inventory, Payroll","notes":"Seed contact for schedule tests"
}' | python -c "import sys,json;print(json.load(sys.stdin)['data']['id'])")

curl -s -X POST "$API/leads/$LEAD/convert-to-client" -H "$(auth $ADMIN)" \
  -H 'Content-Type: application/json' -d '{"supportWindowMonths":12}'
```

This creates a **second** organization (`Acme Trading PLC`) with its own project, module(s) and a
primary contact — which is perfectly fine for scheduling tests: use the returned
`organizationId`/`projectId`.

For finer control (multiple contacts, module-scoped contacts, expired warranty), insert SQL:

```sql
-- multiple stakeholders for one project
DECLARE @org UNIQUEIDENTIFIER = '<ORG>', @proj UNIQUEIDENTIFIER = '<PROJ>';
INSERT INTO ContactPersons (Id, OrganizationId, ProjectId, ProjectModuleId, FullName, Phone, Email,
                            JobTitle, IsPrimary, IsActive, CreatedAt)
VALUES
 (NEWID(), @org, @proj, NULL, N'Mesfin Bekele', '+251911556677', 'mesfin@acme.test', N'IT Manager', 1, 1, SYSUTCDATETIME()),
 (NEWID(), @org, @proj, NULL, N'Liya Tesfaye', '+251911556678', 'liya@acme.test',  N'Finance Head', 0, 1, SYSUTCDATETIME()),
 (NEWID(), @org, @proj, NULL, N'Yonas Girma',  '+251911556679', 'yonas@acme.test', N'Ops Lead',     0, 1, SYSUTCDATETIME());

-- link the Customer portal rep to the tenant (required: API has no OrganizationId field)
UPDATE Users SET OrganizationId = @org WHERE Email = 'portal1@daf.test';

-- an EXPIRED warranty project (for out-of-scope gate)
INSERT INTO Projects (Id, OrganizationId, Name, Status, StartDate, SupportWindowMonths, CreatedAt)
VALUES (NEWID(), @org, N'Legacy Billing (expired)', 1, DATEADD(month,-18,SYSUTCDATETIME()), 12, SYSUTCDATETIME());
```

**Step 4 — assignment (SupportHead).** SupportHead assigns `agent1` to the project with a daily target:

```bash
SH=$(login supporthead1 'P@ssw0rd')

AGENT1_ID=$(curl -s "$API/users?searchTerm=agent1" -H "$(auth $ADMIN)" \
  | python -c "import sys,json;print(json.load(sys.stdin)['data']['items'][0]['id'])")

curl -s -X POST "$API/assignments" -H "$(auth $SH)" -H 'Content-Type: application/json' -d "{
  \"userId\":\"$AGENT1_ID\",\"projectId\":\"$PROJ\",\"projectModuleId\":null,
  \"isActive\":true,\"dailyTouchpointTarget\":2,\"notes\":\"ERP rollout owner\"
}"
```

**Step 5 — schedule.** SupportHead creates a cycle covering the current week and generates items:

```bash
SCHED=$(curl -s -X POST "$API/schedules" -H "$(auth $SH)" -H 'Content-Type: application/json' \
  -d '{"weekStartDate":"2026-12-01T00:00:00Z","weekEndDate":"2026-12-07T00:00:00Z","status":"Draft","notes":"Week 49"}' \
  | python -c "import sys,json;print(json.load(sys.stdin)['data']['id'])")

curl -s -X POST "$API/schedules/$SCHED/generate" -H "$(auth $SH)"
```

Expected: `3 contacts × 7 days × min(2,3) = 42` items (minus dedupe), status `Active`, two
`ScheduleAssignment` notifications per agent.

If you prefer no SQL at all, note that **the lead conversion already gives you 1 contact**, so
`dailyTouppointTarget=1` yields 7 items — enough to exercise the flow.

---

## 8. Role-by-role test matrix (positive + negative)

Conventions: `2xx` = allowed, `403` = authenticated but missing permission, `401` = no/expired token.
Every "denied" row is a **server-side** expectation — verify with curl, not the UI.

### 8.1 Admin (`jo / P@ssw0rd`)

| # | Call | Expected |
|---|---|---|
| A1 | `POST /api/auth/login` | 200, `tokenData.token`, `user.role="Admin"` |
| A2 | `GET /api/users` | 200 paged users |
| A3 | `POST /api/users` (new SupportAgent) | 201 |
| A4 | `PUT /api/users/{id}/roles` `{"role":"SupportHead"}` | 200, role changed |
| A5 | `GET /api/permissions` | 200 catalog, permission ids are Base64 ciphertext |
| A6 | `PUT /api/permissions/roles` for `SupportAgent` | 200, `permissions.json` rewritten |
| A7 | `GET /api/configuration`, `PUT /api/configuration` | 200 |
| A8 | `GET /api/organizations`, `POST /api/organizations` | 200 / 201 |
| A9 | `GET /api/tickets`, `POST /api/tickets` | 200 / 201 |
| A10 | `GET /api/leads`, `POST /api/leads/{id}/convert-to-client` | 200 |
| A11 | `GET /api/projects`, `POST /api/projects`, `POST /api/projects/{id}/modules` | 200 / 201 |
| A12 | `POST /api/assignments` (valid user + project) | 201 |
| A13 | `GET /api/schedules` | **403** (Admin has no `Schedules.View`) |
| A14 | `GET /api/feedbacks` | **403** (no `Feedbacks.View`) |
| A15 | `GET /api/clientportal/dashboard?organizationId={ORG}` | 200 (staff override allowed) |
| A16 | `PUT /api/clientportal/requests/{id}/review` | 200 (Admin is in the role allow-list) |

Admin nuance: A13/A14 look "wrong" to a human but are the configured policy — Admin owns
**setup and governance** (orgs, projects, users, assignments, reports, tickets, commercial),
while schedule execution and feedback stay with the support module (`SupportHead`). The old
limitations (no `Projects.*`, `Assignments.*`, `Reports.*`) no longer apply.

### 8.2 Director (`director1 / P@ssw0rd`)

| # | Call | Expected |
|---|---|---|
| D1 | `GET /api/projects`, `/api/projects/{id}/modules` | 200 |
| D2 | `POST /api/projects` | **403** (`Projects.Create` absent) |
| D3 | `GET /api/schedules`, `/api/assignments` | 200 |
| D4 | `POST /api/schedules` | **403** |
| D5 | `GET /api/feedbacks`, `PUT /api/feedbacks/{id}` | 200 |
| D6 | `POST /api/feedbacks` | **403** (`Feedbacks.Create` absent) |
| D7 | `GET /api/tickets`, `PUT /api/tickets/{id}` | 200 |
| D8 | `POST /api/tickets` | **403**; `POST /api/tickets/{id}/assign` → **403** |
| D9 | `GET /api/leads`, `POST /api/leads`, `/convert-to-client` | 200 |
| D10 | `GET /api/users` | 200; `POST /api/users` → **403** |
| D11 | `GET /api/permissions/roles` | 200; `PUT /api/permissions/roles` → **403** |
| D12 | `PUT /api/clientportal/requests/{id}/review` | 200 (in the role allow-list) |

### 8.3 SupportHead (`supporthead1 / P@ssw0rd`) — the support operational owner

| # | Call | Expected |
|---|---|---|
| T1 | `POST /api/projects`, `POST /api/projects/{id}/modules` | **403** (Admin owns project setup) |
| T2 | `GET /api/projects`, `GET /api/projects/{id}/modules` | 200 |
| T3 | `POST /api/assignments` (target 3), then duplicate | 201, then **400** "already actively assigned" |
| T4 | `POST /api/assignments` with `dailyTouchpointTarget: 11` | **400** exceeding configured max |
| T5 | `POST /api/schedules` + `POST /api/schedules/{id}/generate` | 201 / 200 with `totalItems > 0` |
| T6 | Re-run `generate` immediately | 200, **no new items** (idempotent) |
| T7 | `POST /api/schedules/reschedule-overdue` | 200 `{rescheduledCount, unplacedCount}` |
| T8 | `PATCH /api/schedules/items/{id}/status` `{"status":"Skipped","notes":"Customer unreachable"}` | 200 + SupportHead notifications |
| T9 | `POST /api/feedbacks` (rating 5 → then 2), then `PUT` | 201, then 200 (upsert by schedule item) |
| T10 | `POST /api/feedbacks/{id}/escalate` twice | 201 then **same ticket id** (idempotent) |
| T11 | `POST /api/tickets/{id}/assign`, `/resolve` | 200 |
| T12 | `GET /api/leads` | **403** (no `Commercial.View`) |
| T13 | `GET /api/configuration` | **403** |
| T14 | `PUT /api/users/{id}/roles` | **403** (`Users.ManageRoles` absent) |
| T15 | `GET /api/users` | 200 (read-only directory) |

**T5/T6 data checks (SQL):**

```sql
SELECT si.AssignedUserId, si.ScheduledDate, cp.FullName, si.Status
FROM ScheduleItems si JOIN ContactPersons cp ON cp.Id = si.ContactPersonId
WHERE si.WeeklyScheduleId = '<SCHED>' ORDER BY si.ScheduledDate;

-- invariant: no agent sees the same contact twice on one day
SELECT AssignedUserId, ContactPersonId, CAST(ScheduledDate AS date) d, COUNT(*) c
FROM ScheduleItems WHERE WeeklyScheduleId='<SCHED>'
GROUP BY AssignedUserId, ContactPersonId, CAST(ScheduledDate AS date) HAVING COUNT(*) > 1;
-- must return 0 rows
```

### 8.4 SupportAgent (`agent1 / P@ssw0rd`) — execution only

| # | Call | Expected |
|---|---|---|
| S1 | `GET /api/schedules/my-items` | 200, only `agent1`'s items |
| S2 | `GET /api/schedules/{id}/items?assignedUserId=<agent2>` | 200 — ⚠️ agent can read *others'* items (no row-level scoping in `GetScheduleItemsAsync`) |
| S3 | `PATCH /api/schedules/items/{ownItem}/status` `Completed` | 200, `completedAt` set |
| S4 | `POST /api/feedbacks` for that item | 201 |
| S5 | `POST /api/schedules` | **403** (`Schedules.Create` absent) |
| S6 | `POST /api/schedules/{id}/items` | **403** (`Schedules.Assign` absent) |
| S7 | `GET /api/tickets` | 200 — ⚠️ returns tickets **assigned to anyone** (no owner filter) |
| S8 | `POST /api/tickets`, `PUT /api/tickets/{id}`, `/resolve` | 201/200/200 |
| S9 | `POST /api/tickets/{id}/assign` | **403** (`Tickets.Assign` absent) |
| S10 | `GET /api/assignments`, `GET /api/projects`, `GET /api/organizations` | 200 |
| S11 | `POST /api/assignments` | **403** |
| S12 | `GET /api/users` | **403** (`Users.View` absent) |
| S13 | `GET /api/feedbacks/analytics` and `GET /api/tickets/analytics` | both **200** — these are gated by `Feedbacks.View` / `Tickets.View`, **not** by `Reports.View` (which no endpoint enforces) |

> S2/S7 are the two most likely "should be denied" findings. If the requirement is
> "agents only see their own work", `ScheduleService.GetScheduleItemsAsync` and
> `TicketService.GetTicketsAsync` need a caller-scoped filter (see §6/§10).

### 8.5 Customer (`portal1 / P@ssw0rd`) — tenant-isolated

Precondition: `Users.OrganizationId` set to `ORG` (Step 3). Customer users have **no** operational perms.

| # | Call | Expected |
|---|---|---|
| C1 | `GET /api/clientportal/dashboard` | 200, `organizationId == ORG` |
| C2 | `GET /api/clientportal/dashboard?organizationId=<other org>` | 200 **but still ORG** (override ignored) |
| C3 | `GET /api/clientportal/tickets` | 200, only `ORG` tickets |
| C4 | `POST /api/clientportal/tickets` with `projectId` of another org | **400** "does not belong to your organization" |
| C5 | `POST /api/clientportal/tickets` valid | 201, `channel="WebPortal"`, SupportHead notified |
| C6 | `POST /api/clientportal/tickets/{id}/messages` | 201, `isInternalNote=false` |
| C7 | `GET /api/tickets/{id}` where an internal note exists | **403** (no `Tickets.View`) |
| C8 | `POST /api/clientportal/requests` | 201, Director **and** MarketingHead notified |
| C9 | `PUT /api/clientportal/requests/{id}/review` | **403** (role not in `Admin,Director,MarketingHead,SupportHead`) |
| C10 | `GET /api/users`, `/organizations`, `/projects`, `/schedules` | **403** each |
| C11 | Customer user with `OrganizationId = NULL` | `403` "not associated with an active organization" |
| C12 | `GET /api/clientportal/tickets/{id}` for a ticket of another org | **404** (not 403 — no existence leak) |

### 8.6 Marketing roles (`mhead1`, `sales1`, `social1`, `relations1`)

Columns: **MH**=MarketingHead, **Sa**=Sales, **SM**=SocialMedia, **CR**=CustomerRelations.

| # | Call | MH | Sa | SM | CR |
|---|---|---|---|---|---|
| M1 | `GET /api/leads` | 200 | 200 | 200 | 200 |
| M2 | `POST /api/leads` | 201 | 201 | 201 | 201 |
| M3 | `PUT /api/leads/{id}` with `assignedSalesUserId=<sales1>` | 200 | 200 | 200 | 200 |
| M4 | `POST /api/leads/{id}/convert-to-client` | 200 | 200 | **403** | **403** |
| M5 | `GET /api/users?role=Sales` | 200 | **403** | **403** | **403** |
| M6 | `POST /api/users` | **403** | **403** | **403** | **403** |
| M7 | `GET /api/organizations` | 200 | 200 | **403** | 200 |
| M8 | `GET /api/projects` | 200 | 200 | **403** | 200 |
| M9 | `POST /api/projects` | **403** | **403** | **403** | **403** |
| M10 | `GET /api/tickets` | **403** | **403** | **403** | **403** |
| M11 | `POST /api/assignments` | **403** | **403** | **403** | **403** |
| M12 | `PUT /api/clientportal/requests/{id}/review` | 200 | **403** | **403** | **403** |

Notes:
- Only MarketingHead can list Sales reps (M5), which is what powers the **Account Representative**
  dropdown in the pipeline; Sales/SocialMedia/Relations see the assignment read-only.
- MarketingHead's team page is the read-only user directory (`Users.View`, no management).
- None of the marketing roles touch schedules, assignments, or the ticket desk.

### 8.7 Anonymous

| # | Call | Expected |
|---|---|---|
| N1 | `GET /api/tickets` | **401** |
| N2 | `POST /api/public/leads` valid | 201 |
| N3 | `POST /api/public/leads` with `<script>` in name | 201, sanitized |
| N4 | 6th `POST /api/public/leads` in 10 min from one IP | **429** |
| N5 | `POST /api/auth/login` wrong password ×5 | 401 each (⚠️ no lockout — see Finding #3) |
| N6 | `GET /swagger` (Development) | 200 |

---

## 9. End-to-end scenario scripts (paste-and-run)

### 9.1 Proactive → reactive (the core loop)

1. Admin creates org + project + modules + users; SupportHead configures project assignments.
2. SQL/conversion adds 3 contacts; the Customer rep gets `OrganizationId`.
3. SupportHead: assignment (target 2) → schedule → generate ⇒ **42 items**.
4. Agent1: `GET /schedules/my-items` → patch 3 items `Completed`.
5. Agent1: `POST /feedbacks` rating **1**, `priority: "Blocker"` on one completed item.
6. SupportHead: `POST /feedbacks/{id}/escalate` (empty body).
   Expect: ticket `DAF-TCK-…`, `priority=Blocker`, `failureType=CompleteOutage`,
   `channel=ProactiveEscalation`, `assignedToUserId=agent1`, SLA ≤ 4 **working** hours,
   and `Feedback.ResolutionNotes` contains the ticket number.
7. Re-escalate → same ticket id (no duplicate).
8. Agent1 adds an internal note, then `POST /tickets/{id}/resolve` → `status=Resolved`, `slaBreached` computed.
9. Portal1: `GET /clientportal/tickets` → sees the resolved ticket; detail shows **no internal note**.
10. Director: `GET /tickets/analytics` and `GET /feedbacks/analytics` → counts reflect the loop.

### 9.2 Commercial onboarding

1. Anonymous: `POST /public/leads` (5× max per 10 min).
2. Director or MarketingHead: `GET /leads`, `PUT /leads/{id}` `stage:"Negotiation"`.
3. MarketingHead: `PUT /leads/{id}` `assignedSalesUserId=<sales1>` — the pipeline shows the
   rep name; Sales can also update the lead but cannot list users.
4. Director or Sales: `POST /leads/{id}/convert-to-client` `{"supportWindowMonths":6,"primarySupportSpecialistUserId":"<agent1>"}`.
5. Verify: Organization + Project + primary Contact + one module per comma-separated value,
   lead `stage=Won`, `convertedOrganizationId` set; repeat call → **400**.
6. Agent1: `GET /assignments/by-user/{agent1}` → new assignment visible.
7. SupportHead: generate a schedule → items now come from the new project's contact too.

### 9.3 SLA boundary cases (must be computed in EAT)

Remember: **Saturday is a half-day (08:30–12:30)** and counts 4 working hours.

| Created (local EAT) | Priority | Expected deadline (EAT) | Why |
|---|---|---|---|
| Mon 08:00 | High (8h) | Mon 17:30 | 4 h morning + 4 h afternoon |
| Mon 12:45 (lunch) | Medium (24h) | Thu 12:30 | starts 13:30 Mon, +4 h Mon +8 h Tue +8 h Wed +4 h Thu |
| Fri 18:00 | Medium (24h) | Wed 12:30 | 4 h Sat morning, then Mon 8 + Tue 8 + Wed 4 |
| Sat 10:00 | Blocker (4h) | Mon 10:00 | 2.5 h left on Saturday, Sunday closed, +1.5 h Monday |
| Sat 13:00 (after window) | Blocker (4h) | Mon 12:30 | 4 h from Monday 08:30 |
| Sun 10:00 | Low (48h) | Next Mon 12:30 | Mon–Fri 40 h + Sat 4 h + Mon 4 h |

(Convert EAT → UTC by subtracting 3 h; the API returns `slaDeadline` in UTC.)

Verify by inserting a ticket then reading `slaDeadline`/`remainingWorkingHours`; also test the
priority-change recalculation (`PUT /tickets/{id}` with a new priority on a `Resolved` ticket must
**not** move the deadline).

### 9.4 Tenant isolation (the security test that matters)

For **every** portal route: call it as `portal1` with `?organizationId=<ORG_B>` and assert the
response body's `organizationId`/ids still belong to `ORG_A`. Then repeat as `agent1` and
confirm that the same call **succeeds** — that proves Finding #2 (staff bypass) is real.

### 9.5 Permission engine test

1. `PUT /api/permissions/roles` as Admin, remove `Schedules.Execute` from `SupportAgent`.
2. Without re-login, call `PATCH /api/schedules/items/{id}/status` as agent1 → **403** (live check).
3. Restore the permission, `POST /api/permissions/reload` → 200 again.
4. `PUT /api/users/{agent1}/permissions` with `["Tickets.Assign"]` → agent1 can now
   `POST /tickets/{id}/assign` (**direct claim beats role**).
5. Change agent1's role to `Director` and re-use the **old** token on a
   `[Authorize(Roles=Admin,Director,MarketingHead,SupportHead)]` endpoint → behavior follows the
   stale claim; permission-gated endpoints reflect the new role immediately. Re-login refreshes
   the claim.

---

## 10. Recommended fixes before formal UAT

1. Add `[HasPermission("Users.View")]` (or a self-only branch) to `GET /api/users/{id}`.
2. Add permission attributes (`Portal.Access`, `Portal.Tickets.View`, …) to
   `ClientPortalController` and reject org overrides for non-`Admin`/`Director` staff, or at
   minimum for `SupportAgent`.
3. Enable lockout properly: stop ignoring `LockoutEnabled`/`LockoutEnd`, or set
   `options.Lockout.AllowedForNewUsers` **and** persist `LockoutEnabled = true` on create.
4. Scope list queries: `TicketService.GetTicketsAsync` should filter to the caller when the role
   is `SupportAgent`; `GetScheduleItemsAsync` should do the same.
5. Replace count-based ticket numbering with a DB sequence or a retry-on-unique-violation loop.
6. Expose `ContactPerson` CRUD (or accept it as a conversion artifact) and add
   `OrganizationId` to `CreateUserDto`/`UpdateUserDto` so portal accounts can be provisioned
   without SQL.
7. Make `slaConsumedPercent` working-hour based to match the deadline calculation.
8. Admin scope is now decided: Admin is the **platform + delivery-setup** admin
   (organizations, projects/modules, users, assignments, reports) while `SupportHead` owns
   schedule/feedback execution. Revisit only if SupportHead should regain `Projects.Create`.

---

## 11. Quick reference — enums accepted by the API (as strings)

| Enum | Values |
|---|---|
| TicketStatus | `New, Assigned, InProgress, PendingCustomer, Resolved, Closed` |
| TicketPriority / FeedbackPriority | `Low, Medium, High, Blocker` |
| TicketCategory | `SoftwareBug, HardwareIssue, NetworkInfrastructure, TrainingRequest, BillingInquiry, SystemConfiguration` |
| FailureType | `CompleteOutage, SevereDegradation, IsolatedFailure, MinorBug, OperationalInquiry` |
| SupportChannel | `WebPortal, Phone, Email, ProactiveEscalation, FieldVisit` |
| ScheduleItemStatus | `Pending, Completed, Skipped` |
| WeeklyScheduleStatus | `Draft, Active, Completed` |
| FeedbackStatus | `Open, InProgress, Resolved, Closed` |
| ProjectStatus | `Active, Maintenance, OnHold, Completed, Archived` |
| LeadStage | `New, Contacted, DemoScheduled, ProposalSent, Negotiation, Won, Lost` |
| LeadSource | `Website, Campaign, DirectReferral, FieldSales, InboundInquiry` |
| PortalRequestType / Status | `AddonModule, UserTraining, ContractRenewal, GeneralInquiry` / `Pending, InReview, Approved, Rejected` |

---

*Report generated from source inspection of `Api/` and `Client/src` at commit state 2026-12-02.
Role model refreshed to the nine-role module structure (Admin, Director, SupportHead,
SupportAgent, MarketingHead, Sales, SocialMedia, CustomerRelations, Customer).
No automated test project exists in the repository, so all verification above is API/SQL-driven.*
