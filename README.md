# Cerebroid

API for managing **Microsoft Entra ID group membership** using the [Microsoft Graph SDK](https://github.com/microsoftgraph/msgraph-sdk-dotnet). The app only exposes groups that have been assigned an **app role** on this application's enterprise application.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- An Entra ID tenant with permission to register applications and grant admin consent

## Entra app registration

1. In [Microsoft Entra admin center](https://entra.microsoft.com), register an application named **cerebroid** (or use an existing one).
2. Note the **Application (client) ID** and **Directory (tenant) ID**.
3. Under **Certificates & secrets**, create a **client secret** and copy its value.
4. Under **App roles**, define roles including:
   - A **user** role (default value `user`) for end users who receive access via group membership
   - One or more roles for managed groups (e.g. `ManagedGroupA`)
5. Under **API permissions**, add these **Application** permissions and grant **admin consent**:
   - `AppRoleAssignment.Read.All`
   - `Application.Read.All` (resolve app role definitions)
   - `GroupMember.ReadWrite.All`
   - `User.Read.All`
6. Under **Enterprise applications** → your app → **Users and groups**, assign **groups** (not only users) to the app roles you created. Only those groups appear in `GET /groups` and can receive member changes.

**Operational rule:** Removing a group's app role assignment removes it from the API immediately after the cache refreshes (default 5 minutes, or call `POST /groups/refresh`).

## Configuration

Set Graph settings via user secrets, environment variables, or `appsettings.Development.json` (do not commit secrets):

```bash
cd src/Cerebroid.Api
dotnet user-secrets init
dotnet user-secrets set "Graph:TenantId" "<tenant-id>"
dotnet user-secrets set "Graph:ClientId" "<client-id>"
dotnet user-secrets set "Graph:ClientSecret" "<client-secret>"
dotnet user-secrets set "Auth:ApiKey" "<long-random-api-key>"
```

| Setting | Description |
|---------|-------------|
| `Auth:ApiKey` | API key required on all routes except `GET /health` |
| `Auth:HeaderName` | Header for the key (default: `X-Api-Key`) |
| `Graph:TenantId` | Entra tenant ID |
| `Graph:ClientId` | Application (client) ID of cerebroid |
| `Graph:ClientSecret` | Client secret value |
| `Graph:AllowedGroupsCacheMinutes` | Allowlist cache TTL (default: 5) |
| `Graph:UserAppRoleValue` | App role value or display name for end users (default: `user`) |
| `Schedule:DatabasePath` | SQLite file path for scheduled memberships |
| `Schedule:PollIntervalSeconds` | Worker poll interval (default: 30) |

## Run locally

### API

```bash
dotnet run --project src/Cerebroid.Api
```

Default HTTP URL: `http://localhost:5122` (see `Properties/launchSettings.json`).

In **Development**, Swagger UI is at `/swagger` (opens automatically from Visual Studio / `dotnet run`). Use **Authorize** and enter your `Auth:ApiKey` value to try endpoints.

### Test UI (SvelteKit)

A Bun-powered SvelteKit app in [`web/`](web/) proxies all API calls through **remote functions** so the API key stays server-side.

**Prerequisites:** [Bun](https://bun.sh)

```bash
# Terminal 1 — API
dotnet run --project src/Cerebroid.Api

# Terminal 2 — UI
cd web
cp .env.example .env   # set CEREBROID_API_KEY and Entra OAuth variables
bun install
bun dev                # http://localhost:5173 (runs Vite under Bun via --bun)
```

The UI uses **Bun's built-in SQLite** (`bun:sqlite`) for auth sessions and **svelte-adapter-bun** for production. Use `bun run build` then `bun run start` (or `bun build/index.js`) to serve the built app.

| Variable | Description |
|----------|-------------|
| `CEREBROID_API_URL` | API base URL (default `http://localhost:5122`) |
| `CEREBROID_API_KEY` | Same value as `Auth:ApiKey` (required) |
| `ENTRA_TENANT_ID` | Entra tenant ID |
| `ENTRA_CLIENT_ID` | App registration client ID for the web UI |
| `ENTRA_CLIENT_SECRET` | Client secret for the web app |
| `ENTRA_REDIRECT_URI` | OAuth redirect (default `http://localhost:5173/auth/callback/entra`) |

**Web sign-in:** Sessions follow the [Lucia v4](https://lucia-auth.com) pattern (`bun:sqlite` + cookies) with [Arctic](https://arcticjs.dev) for Microsoft Entra ID. All routes except `/login` and `/auth/*` require sign-in. `prompt=login` forces Entra credentials on each visit.

Add redirect URI **Web** → `http://localhost:5173/auth/callback/entra` on your Entra app registration (**Authentication**).

Routes: `/login`, `/` (dashboard), `/groups`, `/groups/{groupId}`, `/users`, `/users/{userId}`, `/schedules`.

## API authentication

Send the configured API key on every request except `GET /health`:

```bash
-H "X-Api-Key: <your-api-key>"
```

Alternatively: `Authorization: Bearer <your-api-key>`.

If `Auth:ApiKey` is not set, protected routes return **503**. Invalid or missing keys return **401**.

## API

| Method | Route | Description |
|--------|-------|-------------|
| GET | `/health` | Config check (503 if Graph settings missing) |
| GET | `/stats` | Dashboard counts (groups, users, schedules, pending/active/failed) without full lists |
| GET | `/groups` | Groups with app role assignments on this app |
| POST | `/groups/refresh` | Invalidate allowlist cache |
| GET | `/groups/{groupId}/members` | Members of an allowed group |
| POST | `/groups/{groupId}/members` | Add user (`userId` or `userPrincipalName`) |
| DELETE | `/groups/{groupId}/members/{userId}` | Remove user from group |
| GET | `/users` | Users eligible to move between groups (see below) |
| GET | `/users/search` | Search eligible users by UPN or name (`?q=&limit=15`, min 2 chars) |
| GET | `/users/{userId}` | One eligible user with their allowed group memberships |
| POST | `/schedules` | Schedule temporary membership for **one** user |
| POST | `/schedules/bulk` | Schedule temporary membership for **many** users as **one batch** |
| GET | `/schedules` | List single-user schedules (optional `?status=&groupId=&userId=`) |
| GET | `/schedules/{id}` | Get one single-user schedule |
| DELETE | `/schedules/{id}` | Cancel a pending/active single-user schedule |
| GET | `/schedules/batches` | List batch schedules (optional `?status=&groupId=`) |
| GET | `/schedules/batches/{id}` | Get batch with all members and per-member status |
| DELETE | `/schedules/batches/{id}` | Cancel entire batch |
| DELETE | `/schedules/batches/{batchId}/members/{userId}` | Remove one member from a batch (skip add, or remove early if already active) |

### Bulk batch (`POST /schedules/bulk`)

Creates **one** batch row plus member rows (not one schedule per user). Body includes `groupId`, the same time window fields as a single schedule, plus `userIds` (GUID array) and optional `sourceGroupId` for UI context.

### Temporary membership (`POST /schedules`)

Schedules a user to be **added** to an allowed group at `startsAt` (UTC) and **removed** at a fixed end time or after a duration. Body includes `groupId` plus user identification (`userId` or `userPrincipalName`). Specify **one** end condition:

| Field | Alias | Meaning |
|-------|-------|---------|
| `endAt` | `endsAt` | UTC datetime when membership ends |
| `durationMinutes` | `duration` | Minutes from `startsAt` until removal |

A background worker polls every `Schedule:PollIntervalSeconds` (default 30) and calls Microsoft Graph at the right times.

Statuses: `Pending` → `Active` (member added) → `Completed` (member removed). `Cancelled` or `Failed` on cancel/errors.

Persisted in SQLite (`Schedule:DatabasePath`, default `Data/cerebroid.db`).

### Eligible users (`GET /users`)

Lists users who:

1. Are members of at least one **allowed group** (group with an app role on cerebroid) that is assigned the **User** app role (`Graph:UserAppRoleValue`, default `user`).
2. Do **not** have a **direct** User app role assignment on the enterprise application (direct assignments are for admins/operators only).

Each user includes which allowed groups they belong to, so you can move them with the group member endpoints.

`POST /groups/refresh` invalidates both the group and user caches.

### Examples

```bash
# Replace KEY with your Auth:ApiKey value
export API_KEY="your-api-key"

# List allowed groups
curl -k -H "X-Api-Key: $API_KEY" https://localhost:PORT/groups

# List users eligible to move between groups
curl -k -H "X-Api-Key: $API_KEY" https://localhost:PORT/users

# One eligible user
curl -k -H "X-Api-Key: $API_KEY" https://localhost:PORT/users/{userId}

# List members
curl -k -H "X-Api-Key: $API_KEY" https://localhost:PORT/groups/{groupId}/members

# Add by object ID
curl -k -H "X-Api-Key: $API_KEY" -X POST https://localhost:PORT/groups/{groupId}/members \
  -H "Content-Type: application/json" \
  -d '{"userId":"<user-object-id>"}'

# Add by UPN
curl -k -H "X-Api-Key: $API_KEY" -X POST https://localhost:PORT/groups/{groupId}/members \
  -H "Content-Type: application/json" \
  -d '{"userPrincipalName":"user@contoso.com"}'

# Remove member
curl -k -H "X-Api-Key: $API_KEY" -X DELETE https://localhost:PORT/groups/{groupId}/members/{userId}

# Schedule with duration (minutes) — use duration or durationMinutes
curl -k -H "X-Api-Key: $API_KEY" -X POST https://localhost:PORT/schedules \
  -H "Content-Type: application/json" \
  -d '{"groupId":"<group-id>","userPrincipalName":"user@contoso.com","startsAt":"2026-05-27T10:00:00Z","duration":120}'

# Schedule with fixed end time — use endAt or endsAt
curl -k -H "X-Api-Key: $API_KEY" -X POST https://localhost:PORT/schedules \
  -H "Content-Type: application/json" \
  -d '{"groupId":"<group-id>","userId":"<user-object-id>","startsAt":"2026-05-27T10:00:00Z","endAt":"2026-05-27T18:00:00Z"}'

# List pending schedules
curl -k -H "X-Api-Key: $API_KEY" "https://localhost:PORT/schedules?status=Pending"

# Cancel (removes member immediately if already active)
curl -k -H "X-Api-Key: $API_KEY" -X DELETE https://localhost:PORT/schedules/{scheduleId}
```

## Verification checklist

1. Assign **Group A** an app role on cerebroid; leave **Group B** unassigned.
2. `GET /groups` returns only Group A.
3. `POST /groups/{groupB}/members` returns **403** (group not allowed).
4. Add a user to Group A → user appears in Entra and in `GET .../members`.
5. `DELETE` removes the membership.
6. Remove Group A's app role assignment → after refresh, Group A is no longer listed and mutations fail.

## Security notes

- Graph **application permissions** protect Entra data; the **API key** protects this HTTP surface. Use a long random `Auth:ApiKey`, store it in user secrets or a vault, and prefer HTTPS in production.
- Member removal uses `Members[id].Ref.DeleteAsync()` so the user object is not deleted from the tenant.

## Project layout

```
web/                                  # SvelteKit test UI (Bun, remote functions)
src/Cerebroid.Api/
  Configuration/GraphOptions.cs
  Services/AllowedGroupsService.cs    # appRoleAssignedTo allowlist
  Services/EligibleUsersService.cs    # group-based User app role members
  Services/GroupMembershipService.cs  # Graph SDK member operations
  Services/ScheduledMembershipService.cs
  Services/ScheduledMembershipWorker.cs
  Endpoints/GroupEndpoints.cs
  Endpoints/UserEndpoints.cs
  Endpoints/ScheduleEndpoints.cs
  Data/CerebroidDbContext.cs
  Program.cs
```
