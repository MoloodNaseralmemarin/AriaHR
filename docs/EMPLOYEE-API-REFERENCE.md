# Employee API Reference

Module: **Organization → Employees**
Base route: `api/organizations/employees`
Controller: `EmployeesController` (module project `AriaHR.Modules.Organization.API`)

All endpoints are protected. Send the JWT on every request:

```http
Authorization: Bearer <access_token>
```

The backend does **not** read the user, role, or organization from the request body for authorization. It uses the token claims:

| Claim | Type | Used for |
|---|---|---|
| `nameid` / `sub` | GUID | Current user ID (audit fields, own-profile check) |
| `role` | string | `CenterManager`, `SystemAdmin`, `Employee` |
| `organization_id` | GUID | Tenant scope for `CenterManager` / `Employee` |

`401 Unauthorized` = missing/invalid/expired token or no user identity.
`403 Forbidden` = authenticated but wrong role, or accessing another organization.
`404 Not Found` = employee does not exist (or is soft-deleted).

Error bodies use **ProblemDetails**:

```json
{
  "status": 400,
  "title": "ورودی نامعتبر",
  "detail": "کد ملی باید ۱۰ رقم باشد.",
  "type": null
}
```

`detail` messages are Persian; show them to the user or map them by `title`/`status`.

---

## Employee DTO (read model)

```json
{
  "id": "8c3f5b2a-...",
  "userId": "b1d2e3f4-...",
  "organizationId": "a0e1d2c3-...",
  "firstName": "Ali",
  "lastName": "Rezaei",
  "phoneNumber": "09121234567",
  "email": "ali@example.com",
  "personnelCode": "EMP-001",
  "nationalCode": "1234567890",
  "birthDate": "1990-05-15",
  "hireDate": "2022-01-10",
  "gender": "Male",
  "isActive": true,
  "profileImageUrl": "/api/organizations/employees/8c3f5b2a-.../profile-image",
  "createdAtUtc": "2026-12-07T08:30:00Z",
  "createdByUserId": "b1d2e3f4-...",
  "isOnApprovedLeave": false,
  "currentLeaveType": null,
  "leaveStartTime": null,
  "leaveEndTime": null
}
```

Notes:

- `birthDate`, `hireDate` are **ISO date only** (`yyyy-MM-dd`), no time and no timezone.
- `createdAtUtc` is UTC ISO 8601.
- `leaveStartTime` / `leaveEndTime` are time-only values (`HH:mm:ss`) when an approved leave is active today.
- `profileImageUrl` is **relative**. Prefix it with the API base URL. It is `null` when the employee has no image.
- `email`, `gender`, `profileImageUrl`, `currentLeaveType`, leave times are nullable.
- Never trust the client's employee names: `firstName`, `lastName`, `phoneNumber`, `email` are owned by the Identity module. `PUT` does **not** change them.

---

## 1. List employees

```http
GET /api/organizations/employees
```

Roles: `CenterManager`, `SystemAdmin`

Query parameters:

| Name | Type | Required | Notes |
|---|---|---|---|
| `organizationId` | GUID | No | `SystemAdmin` only. Ignored for `CenterManager`; if a `CenterManager` sends a different org → `403`. |

Behavior:

- Returns **all live (non-deleted) employees** of the target organization.
- Ordered by `createdAtUtc` **descending** (newest first).
- Includes inactive employees; use `isActive` to filter on the client.
- **No pagination or search filter yet** — the frontend should not assume paged responses.

Responses:

| Status | Body |
|---|---|
| `200` | `EmployeeDto[]` (possibly `[]`) |
| `400` | ProblemDetails — no organization could be resolved (`SystemAdmin` without `organizationId` and without an org claim) |
| `401` / `403` | — |

Example:

```http
GET /api/organizations/employees?organizationId=a0e1d2c3-...
```

---

## 2. Create employee

```http
POST /api/organizations/employees
Content-Type: multipart/form-data
```

Roles: `CenterManager`, `SystemAdmin`

Form fields:

| Field | Type | Required | Notes |
|---|---|---|---|
| `firstName` | string | Yes | Trimmed |
| `lastName` | string | Yes | Trimmed |
| `phoneNumber` | string | Yes | Normalized to canonical digits (Persian/Arabic digits accepted, `98`/`0098`/`9…` prefixes converted). 7–15 digits. Must be unique across all users, including deleted ones. |
| `email` | string | No | Validated as an email address. Unique among live users (case-insensitive). |
| `personnelCode` | string | Yes | Trimmed; max 50 characters; unique **inside the organization**. |
| `nationalCode` | string | Yes | Exactly 10 digits (Persian digits accepted and converted). Unique across all live employees. |
| `birthDate` | date `yyyy-MM-dd` | Yes | Must be in the past |
| `hireDate` | date `yyyy-MM-dd` | Yes | Must not be before `birthDate` |
| `gender` | string | No | Free text, max 50 chars |
| `profileImage` | file | No | JPEG / PNG / WebP, max **2 MB**, magic bytes verified |
| `organizationId` | GUID | No | `SystemAdmin` only. `CenterManager` value is ignored and the org claim is used. |

Behavior:

- Atomically creates the Identity `User`, assigns the `Employee` role, and creates the `Employee` record in one transaction.
- The new user is active and can later sign in with OTP using `phoneNumber`.
- If anything fails, nothing is persisted (no orphan user, no orphan employee).

Responses:

| Status | Body |
|---|---|
| `201` | `EmployeeDto` (the created employee) |
| `400` | ProblemDetails — validation or business failure (see list below) |
| `401` / `403` | — |

`400` cases: missing required field, invalid phone, invalid/malformed email, national code not 10 digits, personnel code empty or > 50 chars, future birth date, hire date before birth date, organization not found/inactive, duplicate phone, duplicate email, duplicate national code, duplicate personnel code, unsupported or oversized image, image content not matching its extension.

The `Employee` role must exist in the Identity database, otherwise the request fails with a business error.

---

## 3. Get employee by ID

```http
GET /api/organizations/employees/{employeeId}
```

Roles: `CenterManager`, `SystemAdmin`

| Status | Body |
|---|---|
| `200` | `EmployeeDto` |
| `400` | ProblemDetails — empty GUID |
| `401` / `403` | `403` when the employee belongs to another organization |
| `404` | ProblemDetails — employee not found or deleted |

---

## 4. Update employee

```http
PUT /api/organizations/employees/{employeeId}
Content-Type: multipart/form-data
```

Roles: `CenterManager`, `SystemAdmin`

Form fields (all optional at the binding level, but validated when present):

| Field | Type | Required | Notes |
|---|---|---|---|
| `personnelCode` | string | Yes | Max 50; unique in the organization |
| `nationalCode` | string | Yes | Exactly 10 digits; unique |
| `birthDate` | date | Yes | Must be in the past |
| `hireDate` | date | Yes | Not before `birthDate` |
| `gender` | string | No | Trimmed; empty → `null` |
| `isActive` | boolean | No | **Omit to keep the current state.** Changing it also activates/deactivates the user's login. |
| `removeProfileImage` | boolean | No | `true` deletes the current image (ignored when a new `profileImage` is uploaded) |
| `profileImage` | file | No | Same rules as create; replaces the current image |
| `organizationId` | GUID | No | Only accepted when it equals the employee's current organization; any other value → `400` |

Responses:

| Status | Body |
|---|---|
| `200` | `EmployeeDto` (updated) |
| `400` | ProblemDetails — validation, duplicate code, organization change attempt, missing user account |
| `401` / `403` | `403` when the employee belongs to another organization |
| `404` | ProblemDetails — employee not found |

Important frontend behavior:

- This is a **full update** of the editable employee fields. Send the current values for fields the user did not change.
- Do **not** send `isActive: true` by default; if you omit it, a suspended employee stays suspended.
- Activating/deactivating also disables/enables the employee's login.

---

## 5. Activate / deactivate employee

```http
POST /api/organizations/employees/{employeeId}/activate
POST /api/organizations/employees/{employeeId}/deactivate
```

Roles: `CenterManager`, `SystemAdmin`. No body.

| Status | Body |
|---|---|
| `200` | `EmployeeDto` with the new `isActive` |
| `400` | ProblemDetails — business error (e.g. missing user account) |
| `401` / `403` / `404` | same rules as above |

Effect: updates both the `Employee` record and the Identity `User` (`isActive`).

---

## 6. Delete employee (soft delete)

```http
DELETE /api/organizations/employees/{employeeId}
```

Roles: `CenterManager`, `SystemAdmin`. No body.

| Status | Body |
|---|---|
| `204` | No content |
| `401` / `403` / `404` | same rules as above |

Effect:

- Soft-deletes the `Employee` **and** the linked Identity `User` (both marked deleted and inactive); rows are kept for audit.
- The employee disappears from lists, lookups, and profile-image endpoints.
- The phone number stays reserved by the user's unique index, so it cannot be reused for a new account.
- There is no "restore employee" endpoint.

---

## 7. Download profile image

```http
GET /api/organizations/employees/{employeeId}/profile-image
```

Roles: `CenterManager`, `SystemAdmin`, `Employee`

Authorization rules:

- `SystemAdmin`: any employee.
- `CenterManager`: only employees of their own organization.
- `Employee`: own image, or any employee of the same organization.

| Status | Body |
|---|---|
| `200` | Binary image with `Content-Type: image/jpeg` \| `image/png` \| `image/webp` and `Content-Disposition` filename |
| `403` | Cross-organization access (or unhandled role) |
| `404` | Employee not found, deleted, or has no image |

Use this endpoint for `<img src>` with the Bearer header sent via `fetch`/`HttpClient` + blob URL, because a plain `<img>` tag cannot attach the Authorization header.

---

## Frontend integration checklist

1. Store the API base URL and prefix `profileImageUrl` (it is relative).
2. Always send `Authorization: Bearer <token>`; never send `organizationId` for `CenterManager` flows (it is ignored, and a mismatch returns `403`).
3. Create and update use **multipart/form-data** — do not send JSON. Booleans must be `"true"`/`"false"` strings.
4. Dates are `yyyy-MM-dd` (no timezone). Do not send `new Date().toISOString()`.
5. Show `detail` from ProblemDetails for `400`; use `404` to close the edit screen; `403` means wrong organization or role, not a session problem.
6. On `PUT`, omit `isActive` unless the user explicitly toggles it.
7. The list endpoint is not paginated; plan client-side search/filter until backend paging is added.

## Known limitations (not implemented yet)

- No pagination, search, or sort parameters on the list endpoint.
- No employee "restore" endpoint.
- Employee names, phone, email are not editable through this API (Identity module owns them).
- No `Idempotency-Key` support for create; a retried request returns `400` for duplicate phone/national code.
