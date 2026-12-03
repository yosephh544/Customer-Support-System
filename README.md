# DAF Support — Customer Support Operations Platform

An enterprise customer-support system with two service motions:

- **Proactive** — scheduled customer *touchpoints* (calls/visits) with CSAT feedback.
- **Reactive** — SLA-backed support *tickets* with conversation threads.
- Plus a **Commercial** acquisition pipeline and a **Client self-service Portal**.

Nine fixed roles drive every screen and every API rule:

| Role | Responsibility |
|---|---|
| **Admin** (System Administrator) | Registers organizations, projects/modules, and all users; wires users to organizations and projects; owns roles, configuration, and platform reporting |
| **Director** | Read-all across marketing, support, customers, staff, and project status; edits feedback/tickets and exports reports |
| **SupportHead** | Runs the support module: assigns agents to projects, plans schedules, assigns tickets, records/escalates feedback |
| **SupportAgent** | Executes touchpoints and works reactive tickets |
| **MarketingHead** | Runs the marketing module: campaigns/leads, assigns Sales representatives, views the marketing team directory |
| **Sales** | Owns opportunities in the commercial pipeline (assigned by the MarketingHead) |
| **SocialMedia** | Runs campaigns and social channels in the commercial suite |
| **CustomerRelations** | Marketing-only role focused on customer/organization relationships |
| **Customer** | Client-portal self-service for their own organization |

> Deep-dive technical analysis (business logic internals, findings, risk list):
> see [`SYSTEM_ANALYSIS_REPORT.md`](./SYSTEM_ANALYSIS_REPORT.md).
> This README is the "run it, understand it, test it" guide.

---

## 1. Tech stack

| Layer | Technology |
|---|---|
| Backend | ASP.NET Core Web API, Entity Framework Core, ASP.NET Identity Core (users only) |
| Auth | JWT bearer (HS256), dynamic permission policies |
| Database | SQL Server (`CustomerSupportDb`), EF migrations |
| Frontend | React 19 + TypeScript + Vite (no UI framework, custom CSS) |
| Docs | Swagger / OpenAPI (Development only) |

**Solution layout**

```
Api/
  Api/                      ← web host: controllers, authorization plumbing, middleware
  Implementation/           ← business logic (services), DbContext, DTOs, helpers
  Infrustructure/           ← entities + enums only
  Api/Api/permissions.json  ← the role → permission catalog (source of truth)
Client/
  src/                      ← SPA: pages per role, api layer, AuthContext
```

Request pipeline order (`Api/Api/Program.cs`):

```
GlobalExceptionMiddleware → Swagger(dev) → HttpsRedirection → CORS
  → Authentication → Authorization → Controllers
```

Startup also runs migrations, ensures the default role entries exist, and seeds the admin user.

---

## 2. Run it locally

### Prerequisites

- .NET SDK matching `Api/global.json`
- Node.js 20+
- SQL Server reachable from the machine
  (default: `Server=.;Database=CustomerSupportDb;Trusted_Connection=True;TrustServerCertificate=True`)

### Start the API

```bash
dotnet run --project Api/Api/Api.csproj
# → http://localhost:5163
# → Swagger UI: http://localhost:5163/swagger   (Development only)
```

The database is created/migrated automatically on first boot.

### Start the SPA

```bash
cd Client
npm install
npm run dev
# → http://localhost:5173
```

The SPA points at `http://localhost:5163/api` through
`Client/src/environments/environment.ts` (override with `VITE_API_BASE_URL`).

### Seeded admin account

| Username | Email | Password | Role |
|---|---|---|---|
| `jo` | `joz@gmail.com` | `P@ssw0rd` | Admin |

There is **no self-registration endpoint**. Every other account is created by an Admin via
`POST /api/users`, or by inserting rows manually.

### Configuration you may need to touch

`Api/Api/appsettings.json`

```jsonc
"ConnectionStrings": { "DefaultConnection": "..." },
"JwtSettings": {
  "SecretKey": "...",       // also seeds the AES helper used to encrypt permission payloads
  "Issuer": "CustomerSupportApi",
  "Audience": "CustomerSupportClient",
  "ExpiryInHours": 24
}
```

`Api/Api/permissions.json` is **written at runtime** when an Admin edits role permissions
(`PUT /api/permissions/roles`). It must be writable by the API process and identical across
instances in a multi-node deployment.

---

## 3. How authentication works

1. `POST /api/auth/login` with `username` (or `email`, or `usernameOrEmail`) + `password`.
2. Server verifies the account is **active** and the password matches; wrong user and wrong
   password return the same generic message (no user enumeration).
3. A JWT is issued containing:
   `NameIdentifier` (user id), `Email`, `Name`, `Role`, `Jti`, and `OrganizationId` (when set).
4. The SPA stores `auth_token` + `auth_user` in `localStorage`, sends
   `Authorization: Bearer <token>`, and refreshes the profile from `GET /api/users/me`.
5. Any `401` on a non-login endpoint clears the session and returns the user to the login screen.

Password rule: **minimum 6 characters, at least one digit and one lowercase letter**.

Passwords and permission arrays in request bodies may be sent **either as plaintext or as
AES ciphertext** — the server decrypts only if the value is valid ciphertext, otherwise it uses
the raw string. That means plain JSON is fine for manual testing.

---

## 4. How authorization works (the key concept)

Roles are **not** Identity roles. `Users.Role` is an enum column. Access is decided by a
**permission engine**:

```
[HasPermission("Tickets.Create")]
   → policy "Permission:Tickets.Create"
   → PermissionPolicyProvider
   → PermissionAuthorizationHandler
   → PermissionService.HasPermissionAsync(userId, "Tickets.Create")
```

Effective permissions are computed per request:

```
effective = permissions.json → roleDefaultPermissions[user.Role]
            ∪ direct "Permission" claims stored on the user
```

Consequences you must keep in mind when testing:

- **Role changes and permission edits apply immediately** to permission-gated endpoints
  (the user is re-read from the DB on every call).
- **The JWT's role claim goes stale.** Two places trust the token instead of the DB:
  `[Authorize(Roles = AppRoles.InternalStaff)]` (`Admin,Director,MarketingHead,SupportHead`) on
  the portal review endpoint, and `User.IsInRole(AppRoles.Customer)` in portal tenant resolution.
  Re-login after a role change.
- `Admin` is a **platform + delivery-setup** admin: users, roles, organizations, projects,
  modules, assignments, configuration, tickets, commercial, and reports. It does **not** have
  `Schedules.*` or `Feedbacks.*` — those belong to the support module.
- The SPA gates screens by **role only** (`App.tsx` / `Sidebar.tsx` switches). It cannot prove
  that the server rejects a call — always test denials with curl/Swagger.

### Role → permission matrix (default catalog)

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
| Portal.Access + Portal.* | – | – | – | – | – | – | – | – | ✅ |

Grant counts: Admin 34, Director 16, SupportHead 19, SupportAgent 12, MarketingHead 7,
Sales 5, SocialMedia 2, CustomerRelations 4, Customer 4.

> `Reports.View` / `Reports.Export` are in the catalog but **no API endpoint enforces them** —
> analytics are guarded by `Tickets.View` and `Feedbacks.View` instead. Do not rely on the
> reports permissions to protect anything.

### Endpoint catalog

| Area | Routes | Guard |
|---|---|---|
| Auth | `POST /api/auth/login` | anonymous |
| Public leads | `POST /api/public/leads` | anonymous, rate-limited 5 / 10 min / IP |
| Users | `/api/users`, `/api/users/me`, `/{id}`, `/profile`, `/{id}/password`, `/{id}/status`, `/{id}/roles`, `/{id}/permissions` | `Users.*` |
| Roles & permissions | `/api/permissions`, `/roles`, `/me`, `/reload` | `Roles.*` |
| Organizations | `/api/organizations` | `Organizations.*` |
| Projects & modules | `/api/projects`, `/api/projects/{id}/modules` | `Projects.*` / `Modules.*` |
| Assignments | `/api/assignments`, `/by-project/{id}`, `/by-user/{id}` | `Assignments.*` |
| Schedules | `/api/schedules`, `/current`, `/{id}/items`, `/items/{itemId}`, `/my-items`, `/reschedule-overdue` | `Schedules.*` |
| Feedbacks | `/api/feedbacks`, `/analytics`, `/{id}/escalate` | `Feedbacks.*` |
| Tickets | `/api/tickets`, `/analytics`, `/{id}/assign`, `/{id}/resolve`, `/{id}/messages`, `/escalate-from-feedback/{id}` | `Tickets.*` |
| Commercial | `/api/campaigns`, `/api/leads`, `/api/leads/{id}/convert-to-client` | `Commercial.*` |
| Client portal | `/api/clientportal/dashboard`, `/tickets`, `/requests`, `/requests/{id}/review` | `[Authorize]` + org claim (review: `Admin,Director,MarketingHead,SupportHead`) |
| Notifications | `/api/notifications`, `/unread-count`, `/{id}/read`, `/read-all` | `[Authorize]`, scoped to caller |
| Configuration | `/api/configuration` | `Configuration.*` |

All responses are wrapped as
`{ success, message, statusCode, data, timestamp }` except `GET /api/notifications`.
Errors use the same envelope with `errors[]` and `traceId`.

---

## 5. The core flows

### 5.1 Proactive loop (schedule → touchpoint → feedback → escalation)

```
SupportHead                 SupportAgent                 SupportHead / SupportAgent
───────────                 ────────────                 ──────────────────────────
create assignment(s)  →     receive notification
create schedule cycle →
generate items        →     see items in "My touchpoints"
                            mark Completed / Skipped   →  if Skipped: notify SupportHead
                            record Feedback (rating)   →  rating 1–5 + priority
                                                          escalate → Ticket
```

**Generation rules** (`POST /api/schedules/{id}/generate`):

- Reads **all active** `SupportAssignments`.
- For each assignment, `perDay = min(DailyTouchpointTarget, configuredMax, number of contacts)`.
- Contacts are the project's active contacts; a **module-scoped** assignment accepts module
  contacts **plus** project-level contacts (those with no module).
- Slots are placed at 09:00, 10:00, … (one hour apart) across every day of the cycle.
- Contacts are rotated round-robin.
- **Never duplicates** the same agent+contact+day; re-running the generator is safe.
- Sets the cycle to `Active`, notifies each agent.
- If no assignment exists at all → `400`.

**Escalation rules** (`POST /api/feedbacks/{id}/escalate`):

- Idempotent per feedback (returns the existing ticket if already escalated).
- `FeedbackPriority` maps 1:1 to `TicketPriority`; `Blocker` becomes `CompleteOutage`.
- Channel is `ProactiveEscalation`; the ticket is auto-assigned to the touchpoint's agent.
- The feedback gets an audit string in `ResolutionNotes`.

### 5.2 Reactive ticket lifecycle + SLA

```
New ──assign──> Assigned ──first staff reply──> InProgress ──> PendingCustomer
                                                                    │
                                             resolve ──> Resolved ──> Closed
```

- Ticket number: `DAF-TCK-{yyMM}-{0001…}`.
- **Warranty gate**: `Project.StartDate ?? CreatedAt` + `SupportWindowMonths` (default 12).
  Outside it, the ticket is flagged out-of-scope and gets a fixed quote of **1500 ETB**.
- **SLA** counts *working hours in Ethiopia time (UTC+3)*:

| Priority | Working hours |
|---|---|
| Blocker | 4 |
| High | 8 |
| Medium | 24 |
| Low | 48 |

| Day | Working window (EAT) |
|---|---|
| Mon–Fri | 08:30–12:30, 13:30–17:30 |
| Saturday | 08:30–12:30 (half day) |
| Sunday | closed |

- Changing priority on a **non-resolved** ticket recalculates the deadline.
- `slaBreached` is recomputed on resolve and also derived live for open tickets.

### 5.3 Customer portal (multi-tenant)

- `Customer` users **must** have `Users.OrganizationId` set; otherwise every portal call is `403`.
- The `?organizationId=` query parameter is **ignored** for customer users (no tenant escaping).
- Staff accounts (`Admin`/`Director`/`MarketingHead`/`SupportHead`/`SupportAgent`) may pass
  `?organizationId=` to preview a tenant.
- Internal notes are stripped from every client-facing ticket payload.
- Customers can never post internal notes.
- Service expansion requests can be reviewed by `Admin`/`Director`/`MarketingHead`/`SupportHead`;
  approving with `generateCommercialOpportunity: true` auto-creates a commercial `Lead`.
  New requests notify the Director **and** the MarketingHead; new portal tickets notify the
  SupportHead.

### 5.4 Commercial onboarding

```
Campaign → Lead (Website / Campaign / Referral / Field / Inbound)
        → Negotiation → Won
        → convert-to-client (single transaction):
              Organization
                └ Project (SupportWindowMonths)
                    ├ one ProjectModule per "interested module"
                    └ optional primary SupportAssignment
```

Conversion is atomic and cannot be repeated.

Within the pipeline, the **MarketingHead** (also Admin/Director) can assign or reassign a lead to
a Sales representative from the **Account Representative** column; the create-lead modal lists
only `Sales` users. The underlying call is a normal lead update carrying `assignedSalesUserId`.

---

## 6. Test it, step by step

### 6.0 Helper

```bash
API=http://localhost:5163/api
login() { curl -s -X POST "$API/auth/login" -H 'Content-Type: application/json' \
  -d "{\"username\":\"$1\",\"password\":\"$2\"}" \
  | python -c "import sys,json;print(json.load(sys.stdin)['tokenData']['token'])"; }
auth() { echo "Authorization: Bearer $1"; }

ADMIN=$(login jo 'P@ssw0rd')
echo "${ADMIN:0:20}..."
```

### 6.1 Create one user per role (as Admin)

```bash
mkuser() { # token fullName username email role
  curl -s -X POST "$API/users" -H "$(auth $1)" -H 'Content-Type: application/json' -d "{
    \"fullName\":\"$2\",\"userName\":\"$3\",\"email\":\"$4\",
    \"password\":\"P@ssw0rd\",\"phoneNumber\":\"+2519110$((RANDOM%1000))\",\"role\":\"$5\"}"; echo; }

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

### 6.2 Create a customer tenant and project

Admin creates the organization **and** the project (Admin now owns `Projects.Create`):

```bash
ORG=$(curl -s -X POST "$API/organizations" -H "$(auth $ADMIN)" -H 'Content-Type: application/json' \
  -d '{"name":"Acme Trading PLC","isActive":true,"email":"ops@acme.test","phone":"+251911223344","address":"Addis Ababa"}' \
  | python -c "import sys,json;print(json.load(sys.stdin)['data']['id'])")

PROJ=$(curl -s -X POST "$API/projects" -H "$(auth $ADMIN)" -H 'Content-Type: application/json' -d "{
  \"organizationId\":\"$ORG\",\"name\":\"Acme ERP Rollout\",\"status\":\"Active\",
  \"startDate\":\"2026-11-01T00:00:00Z\",
  \"contactPersonName\":\"Mesfin Bekele\",\"contactPersonPhone\":\"+251911556677\",
  \"modules\":[{\"name\":\"Inventory\",\"version\":\"v2.0\"},{\"name\":\"Payroll\",\"version\":\"v1.4\"}]
}" | python -c "import sys,json;print(json.load(sys.stdin)['data']['id'])")
```

### 6.3 Create contact persons

There is **no contact-person endpoint**. Contacts come from lead conversion or SQL.

Commercial path (Admin/Director/MarketingHead/Sales have `Commercial.Manage`) — creates one
primary contact:

```bash
LEAD=$(curl -s -X POST "$API/leads" -H "$(auth $ADMIN)" -H 'Content-Type: application/json' -d '{
  "fullName":"Mesfin Bekele","organizationName":"Acme Holdings",
  "email":"mesfin@acme.test","phoneNumber":"+251911556677","region":"Addis Ababa",
  "source":"DirectReferral","estimatedValueETB":450000,
  "interestedModules":"Inventory, Payroll"}' \
  | python -c "import sys,json;print(json.load(sys.stdin)['data']['id'])")

curl -s -X POST "$API/leads/$LEAD/convert-to-client" -H "$(auth $ADMIN)" \
  -H 'Content-Type: application/json' -d '{"supportWindowMonths":12}'
```

SQL path (multiple stakeholders, module scoping, expired warranty, portal org link):

```sql
DECLARE @org UNIQUEIDENTIFIER = '<ORG>', @proj UNIQUEIDENTIFIER = '<PROJ>';

INSERT INTO ContactPersons (Id, OrganizationId, ProjectId, ProjectModuleId, FullName, Phone,
                            Email, JobTitle, IsPrimary, IsActive, CreatedAt) VALUES
 (NEWID(), @org, @proj, NULL, N'Mesfin Bekele', '+251911556677', 'mesfin@acme.test', N'IT Manager',  1, 1, SYSUTCDATETIME()),
 (NEWID(), @org, @proj, NULL, N'Liya Tesfaye',  '+251911556678', 'liya@acme.test',   N'Finance Head', 0, 1, SYSUTCDATETIME()),
 (NEWID(), @org, @proj, NULL, N'Yonas Girma',   '+251911556679', 'yonas@acme.test',  N'Ops Lead',     0, 1, SYSUTCDATETIME());

-- customer portal rep must be linked to the tenant (no API field for this)
UPDATE Users SET OrganizationId = @org WHERE Email = 'portal1@daf.test';
```

### 6.4 Assign and schedule (SupportHead)

```bash
SH=$(login supporthead1 'P@ssw0rd')
AGENT1=$(curl -s "$API/users?searchTerm=agent1" -H "$(auth $ADMIN)" \
  | python -c "import sys,json;print(json.load(sys.stdin)['data']['items'][0]['id'])")

curl -s -X POST "$API/assignments" -H "$(auth $SH)" -H 'Content-Type: application/json' -d "{
  \"userId\":\"$AGENT1\",\"projectId\":\"$PROJ\",\"isActive\":true,\"dailyTouchpointTarget\":2}"; echo

SCHED=$(curl -s -X POST "$API/schedules" -H "$(auth $SH)" -H 'Content-Type: application/json' \
  -d '{"weekStartDate":"2026-12-01T00:00:00Z","weekEndDate":"2026-12-07T00:00:00Z","status":"Draft"}' \
  | python -c "import sys,json;print(json.load(sys.stdin)['data']['id'])")

curl -s -X POST "$API/schedules/$SCHED/generate" -H "$(auth $SH)"
```

Expected: `3 contacts × 7 days × min(2,3)` items, cycle status `Active`, agent notifications created.
Re-running `generate` must create **nothing new**.

### 6.5 Per-role smoke tests

Use the tokens from 6.1. `2xx` = allowed, `403` = denied, `401` = no token.

| Role | Should succeed | Should return **403** |
|---|---|---|
| **Admin** | `GET/POST /users`, `GET /permissions`, `PUT /permissions/roles`, `GET/PUT /configuration`, `GET/POST /organizations`, `GET/POST/PUT/DELETE /projects` + modules, `POST /assignments`, `GET/POST /tickets`, `/leads` suite, portal preview/review | `/schedules`, `/feedbacks` |
| **Director** | `GET /projects`, `/modules`, `/schedules`, `/assignments`, `/feedbacks` + `PUT /feedbacks/{id}`, `GET /tickets` + `PUT`, `/leads` + convert, `GET /users`, `GET /permissions/roles`, portal review | `POST /projects`, `POST /schedules`, `POST /feedbacks`, `POST /tickets`, `/tickets/{id}/assign`, `POST /users`, `PUT /permissions/roles` |
| **SupportHead** | everything support-operational: `POST /assignments`, schedules + generate + reschedule, item status, `POST /feedbacks` + edit + escalate, ticket assign/resolve, `GET /users`, `GET /projects` | `POST /projects`, `POST /projects/{id}/modules`, `GET /leads`, `GET /configuration`, `PUT /users/{id}/roles` |
| **SupportAgent** | `GET /schedules/my-items`, `PATCH /items/{id}/status`, `POST /feedbacks`, `GET/POST /tickets`, `PUT /tickets/{id}`, `/resolve`, `GET /assignments` | `POST /schedules`, `POST /schedules/{id}/items`, `POST /tickets/{id}/assign`, `POST /assignments`, `GET /users` |
| **MarketingHead** | `GET/POST /leads`, `PUT /leads/{id}` (assign a Sales rep), convert, `GET /users?role=Sales`, `GET /organizations`, `GET /projects`, portal review | `POST /users`, `POST /projects`, `POST /assignments`, `POST/PUT /schedules`, `GET /tickets`, `GET /feedbacks` |
| **Sales** | `GET/POST /leads`, `PUT /leads/{id}`, convert, `GET /organizations`, `GET /projects` | `GET /users`, `POST /projects`, `POST /assignments`, `GET /tickets`, `GET /schedules` |
| **SocialMedia** | `GET/POST /leads`, `PUT /leads/{id}` | convert, `GET /organizations`, `GET /users`, `GET /tickets` |
| **CustomerRelations** | `GET/POST /leads`, `PUT /leads/{id}`, `GET /organizations`, `GET /projects` | convert, `GET /users`, `GET /tickets`, `GET /schedules` |
| **Customer** | `/clientportal/dashboard`, `/tickets`, `/requests` | every `/api/*` business route, and `PUT /clientportal/requests/{id}/review` |
| **Anonymous** | `POST /auth/login`, `POST /public/leads` | everything else (401) |

> Marketing roles can reassign leads through the API (`assignedSalesUserId` on `PUT /leads/{id}`),
> but only Admin/Director/MarketingHead see the **Account Representative** dropdown in the SPA —
> the other marketing roles get a read-only display because they lack `Users.View` to list reps.

### 6.6 High-value scenarios

1. **Proactive → reactive:** complete a touchpoint as `agent1` → record feedback rating 1 /
   priority `Blocker` → escalate as `supporthead1` → expect a ticket with
   `priority=Blocker`, `channel=ProactiveEscalation`, `assignedToUserId=agent1`, SLA ≤ 4 working hours.
   Escalate again → same ticket id (idempotent).
2. **Tenant isolation:** call each `/clientportal/*` route as `portal1` with another
   `?organizationId=` → the response must still be scoped to `portal1`'s org.
3. **Skipped touchpoint:** set an item to `Skipped` with a note → SupportHeads get a
   `TaskIncomplete` notification; the background worker (every 15 min) or
   `POST /schedules/reschedule-overdue` moves it to a future slot without double-booking.
4. **Permission engine is live:** via `PUT /permissions/roles`, remove `Schedules.Execute` from
   `SupportAgent`; without re-login the agent's status update becomes `403`. Restore +
   `POST /permissions/reload` → allowed again.
5. **Direct claim beats role:** `PUT /users/{agent1}/permissions` with `["Tickets.Assign"]`
   → agent1 can assign tickets even though the role doesn't grant it.
6. **Commercial onboarding:** create a lead → set `stage: Negotiation` → convert
   → verify Organization + Project + module(s) + primary contact + optional assignment exist,
   lead is `Won`; converting again returns `400`.
7. **Lead assignment:** as `mhead1`, `PUT /leads/{id}` with `assignedSalesUserId=<sales1>`
   → lead shows the rep name in the pipeline and in `GET /leads`; as `sales1`, the same call
   succeeds, while `GET /users?role=Sales` stays `403`.
8. **SLA boundaries:** create `High` tickets just before 12:30 EAT, during lunch, Friday evening,
   and Saturday noon; confirm `slaDeadline` skips lunch, weekends, and Sunday.

### 6.7 SQL invariants worth asserting

```sql
-- no agent visits the same contact twice in one day
SELECT AssignedUserId, ContactPersonId, CAST(ScheduledDate AS date) d, COUNT(*) c
FROM ScheduleItems GROUP BY AssignedUserId, ContactPersonId, CAST(ScheduledDate AS date)
HAVING COUNT(*) > 1;                       -- expect 0 rows

-- feedback is 1:1 with a touchpoint
SELECT ScheduleItemId, COUNT(*) FROM Feedbacks GROUP BY ScheduleItemId HAVING COUNT(*) > 1;

-- ticket numbers unique
SELECT TicketNumber, COUNT(*) FROM Tickets GROUP BY TicketNumber HAVING COUNT(*) > 1;

-- customer portal users must have a tenant
SELECT Id, Email FROM Users WHERE Role = 'Customer' AND OrganizationId IS NULL;
```

---

## 7. Testing gotchas

| Symptom | Cause / fix |
|---|---|
| `403` on an endpoint the UI shows | The UI gates by role, the API gates by permission. Check `permissions.json`; admins are *not* superusers |
| `403` right after a role change | Two checks read the stale JWT role (`[Authorize(Roles=…)]`, `IsInRole`). Sign out/in |
| `401` with a valid token | Token expired (24 h) or issuer/audience/key changed in `appsettings.json` |
| Role edit does nothing | Ensure the process can write `permissions.json`; hit `POST /api/permissions/reload` |
| Generate says "No active assignments" | Create a `SupportAssignment` with `isActive: true` first |
| Generate creates 0 items | The project has no **active** `ContactPerson` rows |
| Customer user always `403` | `Users.OrganizationId` is null — set it in SQL |
| Customer user can't be created with an org | `CreateUserDto` has no `OrganizationId` field (known gap) — link it in SQL |
| Legacy role names after upgrade | The `RenameUserRolesForModuleStructure` migration rewrites `TeamLead→SupportHead`, `MarketingLead→MarketingHead`, `ClientPortalUser→Customer`. Tokens issued before the migration still carry the old role claim — sign out/in |
| `Login failed for user` | SQL Server connection string / Windows auth |
| CORS errors in the browser | API must be on `localhost:5163`; origins are broadly allowed via `AllowClientApp` |
| 429 on public leads | 5 requests / 10 minutes / IP by design |

---

## 8. Known limitations (see the full report for detail)

- `GET /api/users/{id}` has no permission check → any authenticated user can read any profile.
- `/api/clientportal/*` is only `[Authorize]` → staff can preview any tenant with `?organizationId=`.
- Lockout columns are ignored in EF, so the 5-attempt lockout never engages.
- Ticket numbering uses a monthly count + unique index → rare 500 under concurrent creates.
- No contact-person CRUD endpoint; contacts come from lead conversion or SQL.
- Customer users cannot be assigned an `OrganizationId` through the API.
- Permission lists returned to the SPA are AES-encrypted (and double-encrypted on `/users/{id}`);
  the SPA never decrypts and gates by role only.
- `slaConsumedPercent` is wall-clock based while the deadline is working-hour based.
- `Reports.View` / `Reports.Export` are catalog-only — no endpoint enforces them.
- The admin role-permissions screen renders a hardcoded matrix, not `permissions.json`.
- The client `toUserRole()` still accepts legacy `TeamLead` / `MarketingLead` /
  `ClientPortalUser` names from old `localStorage` sessions and maps them to the new enum values.

---

## 9. Where to look in the code

| Concern | File |
|---|---|
| App wiring, JWT, policies, seeding | `Api/Api/Program.cs` |
| Permission enforcement | `Api/Api/Authorization/*` + `Implementation/Services/Authorization/PermissionService.cs` |
| Role defaults | `Api/Api/permissions.json` |
| Login + token claims | `Implementation/Services/AuthService.cs` |
| Entities / schema | `Infrustructure/Models/*`, `Implementation/Datas/ApplicationDbContext.cs` |
| Schedule generation & rescheduling | `Implementation/Services/Schedules/ScheduleService.cs`, `Api/BackgroundServices/TouchpointRescheduleWorker.cs` |
| SLA math | `Implementation/Services/Tickets/EthiopianSlaCalculator.cs` |
| Ticket lifecycle + escalation | `Implementation/Services/Tickets/TicketService.cs` |
| Portal tenancy | `Api/Controllers/Portal/ClientPortalController.cs`, `Implementation/Services/Portal/PortalService.cs` |
| Lead → client conversion | `Implementation/Services/Commercial/LeadService.cs` |
| Role gating in the UI | `Client/src/App.tsx`, `Client/src/components/layout/Sidebar.tsx` |
| Session + token handling | `Client/src/context/AuthContext.tsx`, `Client/src/api/client.ts` |

---

*Manual verification only: the repository contains no test project. Prefer `curl`/Swagger for
denial-path testing, because the SPA hides actions the server would reject.*
