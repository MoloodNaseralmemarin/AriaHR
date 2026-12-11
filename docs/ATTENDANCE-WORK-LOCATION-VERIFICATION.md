# Attendance Verification — Work Location Architecture

**Scope:** backend (AriaHR.API, Attendance module, Organization module)
**Last update:** 2026-12-11

---

## 1. Rule of the module

Attendance verification is configured **only on the work location** that the employee selects.
There is **no center-level attendance method** and **no fallback**: if the selected work location cannot be
resolved, is inactive, has no supported mode, or belongs to another center, the request is rejected with a
structured error. The server never switches to another work location or to another verification method.

Supported modes (one per work location, `WorkLocation.AttendanceVerificationMode`):

| API name | Stored value | GPS | QR scan |
|---|---|---|---|
| `GPS_ONLY` | `AttendanceMethod.GpsOnly` | required | not allowed (a supplied token is rejected) |
| `QR_CODE_AND_GPS` | `AttendanceMethod.GpsAndQr` | required | required, must belong to the selected location |

The legacy `Organization.AttendanceMethod` column and the center settings endpoints
(`GET/PATCH /api/organizations/{organizationId}/attendance-method`) are kept for backward compatibility of the
admin UI and reporting. They are **never read** when attendance is registered and must not be used as a fallback.
`IWorkLocationLookupService.GetWorkLocationForOrganizationAsync` (the "first location of the center" lookup) was
removed so no code can silently pick a location for an employee.

---

## 2. Employee work location selection

| Endpoint | Purpose |
|---|---|
| `GET /api/attendance/work-locations` | Active, selectable work locations of the signed-in employee's center |
| `GET /api/attendance/authentication-config` | Verification configuration of those locations (display metadata) |

`GET /api/attendance/work-locations` response item:

```json
{
  "workLocationId": "3f2504e0-4f89-11d3-9a0c-0305e82c3301",
  "name": "Main Site",
  "address": null,
  "latitude": 35.6892,
  "longitude": 51.389,
  "allowedRadiusInMeters": 50,
  "attendanceVerificationMode": "GPS_ONLY",
  "gpsRequired": true,
  "qrCodeRequired": false,
  "qrCodeEnabled": false,
  "qrRotationIntervalMinutes": 5
}
```

The list contains only locations of the employee's own center (`Employee.OrganizationId` from the database, never
from the request), only active locations, and only locations whose mode is `GPS_ONLY` or `QR_CODE_AND_GPS`.

`address` is `null` because `WorkLocation` stores coordinates only; adding an address field is a domain change
that this task did not introduce.

---

## 3. Request contract

`workLocationId` is **required** for `POST /api/attendance/scan` and `POST /api/attendance/check-in`.
For `POST /api/attendance/check-out` it is optional while the open attendance record already stores its work
location, and required otherwise.

```json
POST /api/attendance/scan
{
  "workLocationId": "3f2504e0-...",
  "qrCodeToken": "optional-or-required",
  "latitude": 35.6892,
  "longitude": 51.389,
  "gpsAccuracyInMeters": 8,
  "locationTimestampUtc": "2026-12-11T07:30:00Z",
  "attendanceAction": "CheckIn",
  "idempotencyKey": "device-key-1",
  "deviceInfo": "Pixel 8",
  "notes": null
}
```

### Server-side validation of `workLocationId`

1. Missing or empty → `WORK_LOCATION_REQUIRED` (400).
2. Unknown id → `WORK_LOCATION_NOT_FOUND` (404).
3. Location belongs to another center → `WORK_LOCATION_ACCESS_DENIED` (403).
4. Location inactive → `WORK_LOCATION_INACTIVE` (400).
5. Mode not `GPS_ONLY` / `QR_CODE_AND_GPS` → `ATTENDANCE_METHOD_INVALID` (400).

The frontend value never authorizes anything. The server reloads the location for every request.

### Check-out and the selected location

The open attendance record keeps the work location of its check-in. A check-out request is verified against that
location. A request that names a different location is rejected with `WORK_LOCATION_MISMATCH` (400) instead of
silently moving the open record to a location with weaker rules.

---

## 4. Validation pipeline

Both attendance endpoints and `ScanAttendanceUseCase` use one service: `AttendanceAuthenticationService`.

1. Employee identity from JWT claims; the employee's center comes from the database.
2. Selected work location resolved and authorized (steps in section 3).
3. GPS reading validated: presence, latitude/longitude ranges, finite non-negative accuracy,
   `MaxGpsAccuracyInMeters` admission, no future timestamp (`MaxFutureSkewSeconds`), no stale reading
   (`MaxLocationAgeSeconds`).
4. `QR_CODE_AND_GPS`: the token is validated by `IWorkLocationLookupService.ValidateQrCodeAsync`
   (HMAC signature, enabled state, mode, expiry, rotation window, owning center). The token's work location must
   equal the selected work location, otherwise `QR_LOCATION_MISMATCH`.
5. `GPS_ONLY`: no QR token may be supplied; a token is rejected with `QR_CODE_NOT_ALLOWED`.
6. Geofence: distance from the reading to the selected location compared with that location's allowed radius,
   with a bounded uncertainty credit (`MaxAssumedUncertaintyMeters`).
7. Shift and approved-leave rules (unchanged).
8. Duplicate check-in / invalid check-out protection, then persistence.

All decisions are made on the server. No client value is trusted.

---

## 5. Error codes

| Code | HTTP | Meaning |
|---|---|---|
| `WORK_LOCATION_REQUIRED` | 400 | No `workLocationId` supplied |
| `WORK_LOCATION_NOT_FOUND` | 404 | Unknown work location (or QR token without a location) |
| `WORK_LOCATION_ACCESS_DENIED` | 403 | Work location belongs to another center |
| `WORK_LOCATION_INACTIVE` | 400 | Work location is inactive |
| `WORK_LOCATION_MISMATCH` | 400 | Check-out names a different location than the open record |
| `ATTENDANCE_METHOD_INVALID` | 400 | Work location has no supported verification mode |
| `QR_CODE_REQUIRED` | 400 | `QR_CODE_AND_GPS` location without a QR token |
| `QR_CODE_INVALID` | 400 | Signature, identifier or mode check failed |
| `QR_CODE_EXPIRED` | 400 | Dynamic token outside its rotation window |
| `QR_CODE_DISABLED` | 400 | QR scanning disabled on that location |
| `QR_LOCATION_MISMATCH` | 400 | Token is valid but belongs to another work location |
| `QR_CODE_NOT_ALLOWED` | 400 | QR token supplied for a `GPS_ONLY` location |
| `LOCATION_UNAVAILABLE` | 400 | No GPS reading |
| `LOCATION_COORDINATES_INVALID` | 400 | Coordinates or accuracy are not valid numbers |
| `LOCATION_ACCURACY_INSUFFICIENT` | 400 | Accuracy worse than `MaxGpsAccuracyInMeters` |
| `LOCATION_DATA_EXPIRED` | 400 | Reading older than `MaxLocationAgeSeconds` |
| `LOCATION_TIMESTAMP_INVALID` | 400 | Missing or future timestamp |
| `OUTSIDE_ALLOWED_RADIUS` | 400 | Outside the selected location's radius |
| `DUPLICATE_ATTENDANCE` | 409 | Open check-in already exists, or a concurrent duplicate was rejected |
| `INVALID_ATTENDANCE_ACTION` | 400 | Check-out without an open check-in, or unknown action |
| `IDEMPOTENCY_KEY_REUSED` | 409 | Key reused for a different action |
| `EMPLOYEE_NOT_AUTHORIZED` | 403 | QR token of another center |
| `EMPLOYEE_NOT_FOUND` | 403 | No employee for the current user |

`POST /api/attendance/scan` returns `{ success, code, message, data }`.
`/check-in` and `/check-out` return `ProblemDetails` with an `errorCode` extension.

GPS errors are reported through the existing `LOCATION_*` family; an unsupported mode uses the existing
`ATTENDANCE_METHOD_INVALID` value and duplicates use the existing `DUPLICATE_ATTENDANCE`. No alias codes were added.

---

## 6. Idempotency and concurrency

- `AttendanceRecords` has filtered unique indexes for the open check-in per employee
  (`IX_AttendanceRecords_EmployeeId`, `WHERE CheckOutTime IS NULL AND IsDeleted = 0`) and for the idempotency keys
  (`IX_AttendanceRecords_EmployeeId_CheckInIdempotencyKey`, `..._CheckOutIdempotencyKey`).
- A repeated idempotency key returns the original record with `isReplay = true`.
- If two requests race, the losing request hits a unique-index violation; `AttendanceRecordRepository` translates
  SQL Server 2601/2627 into `DUPLICATE_ATTENDANCE` (409) instead of a raw database error.
- No schema change was needed: the indexes already exist in the migrations.

---

## 7. Known limitations

1. **No employee-to-work-location assignment exists in the domain.** An employee belongs to a center
   (`Employee.OrganizationId`) and may use any active work location of that center. This task did not invent a
   per-employee assignment rule. If one is required later, add an entity and extend
   `AttendanceAuthenticationService.ResolveSelectedWorkLocationAsync`.
2. **`WorkLocation` has no address field**, so the selection list returns `address: null`.
3. **QR tokens are stateless HMAC tokens**, not a one-time-use ledger. Reuse of the same dynamic token inside its
   rotation window is possible by design (a displayed code is scanned by many employees); replay protection comes
   from the rotation window and the idempotency keys. There is no server-side token-reuse table to consult, and
   adding one would be a new domain concept.
4. **Location spoofing cannot be fully prevented on the client**: the server validates ranges, accuracy, freshness
   and distance, but it cannot prove the device is physically at the reported point. Mock location detection is a
   client/platform concern.
5. **The legacy center attendance-method column and endpoints remain** to avoid breaking the admin UI. They have no
   effect on attendance. Removing the column needs a data migration and a frontend change, so it was left out of
   this change.

---

## 8. Tests

`tests/AriaHR.Modules.Attendance.Tests`:

- `WorkLocationSelectionTests` — authorization matrix, `GPS_ONLY`, `QR_CODE_AND_GPS`, check-in/check-out, work
  location list, idempotency, and regression guards (no `IOrganizationLookupService` dependency in the attendance
  services, no nearest-location selection when an explicit id is supplied).
- `ScanAttendanceTests` — scan pipeline, GPS/geofence, shift and duplicate rules, QR binding.
- `AttendanceUseCaseTests`, `LeaveAttendanceRestrictionTests` — check-in/check-out use cases and controllers.

`tests/AriaHR.Modules.Organization.Tests/CenterAttendanceMethodTests` covers the work-location-based activation
gate.
