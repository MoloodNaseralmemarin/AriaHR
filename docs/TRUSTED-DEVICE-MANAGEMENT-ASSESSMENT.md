# Architecture Assessment: Trusted Device Management for Employee Attendance

**Scope:** backend (AriaHR.API, all modules)
**Date:** 2026-12-15
**Question:** Can the existing AriaHR system support a secure **Trusted Device Management** mechanism for employee attendance?

---

## 1. Executive summary

**Short answer: the architecture can host it, but the capability does not exist today.**

The existing system is a well-structured modular monolith (.NET 10, EF Core, SQL Server) with clean module boundaries, a reusable attendance verification pipeline, JWT authentication, and an established entity/repository/use-case pattern. These provide a solid foundation for adding Trusted Device Management. However, **no device identity, device trust store, device registration lifecycle, device attestation, or device binding to attendance exists**. The only device-related code is a push-notification token registry (`UserDevice` in the Notification module), which is not a trust mechanism and cannot be reused for attendance security without violating module ownership.

Therefore the determination is:

- **Feasible within the existing architecture** — a new Device module (or an extension of Identity/Attendance) plus a cross-module lookup contract and a new gate in the attendance pipeline can deliver it, following the established patterns.
- **Not supported as-is** — implementing it requires new entities, repositories, use cases, controllers, migrations, options, and (for true security) platform attestation SDKs that are not present.
- **Security caveat** — without device attestation (iOS App Attest / DeviceCheck, Android Play Integrity) and secure key binding, a "trusted device" would degrade to a registered device identifier, which is spoofable. The current codebase explicitly acknowledges this gap (see `docs/QR-GEOFENCING-ATTENDANCE-API-REPORT.md` §5 "Known limitations").

---

## 2. Investigation method

The following were inspected to reach this determination:

- Module structure and dependency rules: `01-AriaHR-RULES.md`, `02-MODULE_ARCHITECTURE_RULES.md`, `03-ENTITY_RULES.md`, `ARIAHR_API_STANDARD.md`.
- Solution layout: `src/Modules/{Attendance,Identity,Notification,Organization,Payroll,Reporting,Requests,Scheduling}`, `src/Shared`, `src/AriaHR.API`.
- Authentication and session: `AuthController`, `RefreshTokenUseCase`, `RefreshToken` entity, JWT configuration in `Program.cs`, `CurrentUserService`, role policies.
- Attendance verification: `AttendanceController`, `AttendanceAuthenticationService` / `IAttendanceAuthenticationService`, `ScanAttendanceUseCase`, `AttendanceRecord`, `AttendanceRecordRepository`, geofencing (`GeoDistanceCalculator`, `GeofenceEvaluator`), QR/HMAC (`QrCodeTokenService`), `GpsValidationOptions`, `AttendancePolicyOptions`.
- Device-related code: `UserDevice` entity/configuration/repository/controller in the Notification module; `AttendanceRecord.DeviceInfo` / `IPAddress`.
- Existing docs: `docs/ATTENDANCE-WORK-LOCATION-VERIFICATION.md`, `docs/QR-GEOFENCING-ATTENDANCE-API-REPORT.md`.
- Test infrastructure: `tests/AriaHR.Modules.*.Tests`.
- Build verification: `dotnet build AriaHR.sln` (passed, 0 errors).

---

## 3. Existing capabilities that support the feature

### 3.1 Architectural foundation (strong)

- **Modular monolith** with strict layering `Domain → Application → Infrastructure → API` and per-module `DbContext` (`AttendanceDbContext`, `IdentityDbContext`, etc.). A new Device capability can be added as a module or as a vertical slice inside an existing module without disturbing others.
- **Entity conventions** (`BaseEntity`: `Id` Guid, audit fields, soft delete) and the rule "one entity per file, Fluent API configuration" give a ready template for a `TrustedDevice` entity.
- **Repository + UseCase pattern** is established and tested (`IAttendanceRecordRepository`, `ScanAttendanceUseCase`, `ICheckInUseCase`). Device registration/revocation can follow the same shape.
- **Options pattern** (`GpsValidationOptions`, `AttendancePolicyOptions`) bound from `appsettings.json` — device policy (max devices per employee, attestation required, etc.) slots in directly.
- **DI registration pattern** per module (`AddAttendanceModule`, `AddIdentityModule`) — a new `AddDeviceModule` follows the same form.
- **Migration discipline** per context (`__EFMigrationsHistory_Attendance`) — device tables get their own migration stream.

### 3.2 Authentication and identity (adequate foundation)

- JWT bearer authentication with issuer/audience/signing-key validation, `[Authorize]` / role policies (`SystemAdminPolicy`, `CenterManagerPolicy`, `EmployeePolicy`) — device endpoints can be protected the same way.
- `ICurrentUserService` resolves `UserId`, roles, and `OrganizationId` from claims — device ownership can be derived from the authenticated user, never from the request body (per API standard §5).
- `RefreshToken` entity tracks `CreatedByIp` and supports rotation/revocation — a starting point for coupling sessions to devices, although no `DeviceId` exists yet.
- OTP-based login flow is in place; device registration can be gated behind a successful authenticated session.

### 3.3 Attendance verification pipeline (the right insertion point)

- `IAttendanceAuthenticationService.AuthenticateAsync` is the single server-side authority for attendance verification (work location → GPS → QR → geofence). A trusted-device check can be added as an additional gate here or in `ScanAttendanceUseCase`, keeping "all decisions on the server" (per `docs/ATTENDANCE-WORK-LOCATION-VERIFICATION.md` §4).
- `AttendanceRecord` already stores `DeviceInfo` (free text) and `IPAddress` — an audit surface exists; it only needs a structured `DeviceId` foreign key and a trust decision field.
- Idempotency + filtered unique indexes (`IX_AttendanceRecords_EmployeeId_*`) and SQL Server 2601/2627 translation in `AttendanceRecordRepository` — the same concurrency-safety pattern can protect device registration races.
- HMAC-signed tokens (`QrCodeTokenService`, `CryptographicOperations.FixedTimeEquals`) — a proven pattern for signing/verifying device tokens or attestation assertions.

### 3.4 Cross-module lookup contracts (the allowed communication channel)

- `IEmployeeLookupService`, `IWorkLocationLookupService`, `IShiftLookupService` define how modules talk without direct references. A new `ITrustedDeviceLookupService` (e.g. "is this device trusted for this employee?") can be added the same way, satisfying the module-isolation rules (`02-MODULE_ARCHITECTURE_RULES.md` §7–§8).

### 3.5 Tests

- xUnit-based module tests with fakes for lookup services and deterministic clocks (`TimeProvider`). Device logic can be tested in the same style; `ScanAttendanceTests` and `WorkLocationSelectionTests` show the expected coverage depth.

---

## 4. Gaps and blockers

### 4.1 No device identity or trust store (core gap)

- There is **no entity** representing a device, its owner, its fingerprint, its public key/attestation, its trust status, or its lifecycle (registered / trusted / revoked / expired).
- `UserDevice` (Notification module) stores only `DeviceToken` (push token), `DeviceType`, `IsActive`, `LastActiveDate`. It is owned by Notification, is push-specific, and has no trust semantics. It cannot be reused by Attendance directly because of module isolation; reusing it would either violate ownership or require duplication (forbidden by `02-MODULE_ARCHITECTURE_RULES.md` §7, §10).
- `AttendanceRecord.DeviceInfo` is an unstructured free-text string (user agent), not a device identity.

### 4.2 No device registration lifecycle

- No endpoints for registering, listing, renaming, or revoking devices.
- No per-employee device limits, no concurrency protection for registration, no "first device auto-trust" or admin-approval flow.
- No audit trail of device events (registration, revocation, attestation failures).

### 4.3 No device binding in attendance

- `ScanAttendanceUseCase` / `CheckInUseCase` do not accept or verify a device identifier. The scan request (`ScanAttendanceRequest`) has no `deviceId` / device token field (only `deviceInfo` free text).
- `AttendanceRecord` has no `DeviceId` foreign key, so attendance cannot be correlated to a trusted device after the fact.

### 4.4 No device attestation (the real security gap)

- The backend has no integration with platform attestation (Apple App Attest / DeviceCheck, Google Play Integrity). These require client-side native code and server-side SDK/verification keys.
- The existing docs explicitly list "No device attestation … is implemented" and "No device attestation, IP cross-check, BLE/NFC or Wi-Fi fingerprinting is implemented" as out of scope (`docs/QR-GEOFENCING-ATTENDANCE-API-REPORT.md` §5, §9 follow-ups).
- Without attestation, a device identifier is just a client-supplied string and can be replayed/spoofed, so "trusted device" would be nominal only.

### 4.5 No secure device key storage / fingerprinting

- No server-side storage of device public keys or certificate chains; no verification of signatures produced by the device.
- `DeviceInfo` (user agent) is trivially spoofable. Reliable device re-identification needs client-generated keys bound to the device's secure enclave/keystore.

### 4.6 Session is not device-scoped

- `RefreshToken` tracks `CreatedByIp` but no `DeviceId`. Revoking a device would not revoke its sessions, and a stolen refresh token cannot be tied to a device.

### 4.7 Cross-module contract must be designed (not a blocker, but a constraint)

- Under `02-MODULE_ARCHITECTURE_RULES.md` §7–§8, Attendance cannot reference a Device module's internals. Any device-trust check in Attendance requires an explicitly defined public contract (lookup service / integration event). This is doable but must be designed deliberately; "do not invent cross-module communication" is a rule, so it needs explicit approval.

### 4.8 Frontend / client gap

- The repository is backend-only; the Angular client is a separate phase. Device attestation and secure key generation require native client capabilities (secure enclave, keystore) that the web frontend cannot provide. A "trusted device" for web attendance is inherently weaker.

### 4.9 Operational gaps

- No rate limiting on `POST /api/attendance/scan` (already noted as a follow-up in the QR/geofencing report). Adding device trust increases the abuse surface for registration endpoints.
- No secret-management for a device-signing key analogous to `QrCode:SigningKey` (must be added to configuration and never committed).

---

## 5. Feasibility determination

| Capability | Supported today? | Effort to add |
|---|---|---|
| Host a new Device module / extend an existing one | Yes (patterns exist) | Low |
| Device entity + repository + EF migration | Yes (BaseEntity + Fluent API) | Low |
| Device registration/revocation endpoints | Yes (controller + use case pattern) | Low–Medium |
| Device trust gate inside attendance pipeline | Yes (insert into `IAttendanceAuthenticationService` / `ScanAttendanceUseCase`) | Medium |
| Device id on `AttendanceRecord` + migration | Yes | Low |
| Cross-module device lookup for Attendance | Yes (new `ITrustedDeviceLookupService` contract) | Medium |
| Per-employee device limits + concurrency safety | Partially (indexes pattern exists) | Medium |
| Session/device coupling (revoke sessions with device) | No (no `DeviceId` on `RefreshToken`) | Medium |
| Device attestation (iOS/Android) | No (no SDK, no client native code) | High |
| Secure device key storage / signing | No | High |
| Reliable device fingerprinting on web | No (user agent only) | High / impossible for web |
| Audit of device events | Partially (BaseEntity audit fields) | Low |

**Conclusion:** The existing system **can support** Trusted Device Management at the data, API, and attendance-pipeline levels, and the modular architecture is well-suited to host it. However, it **cannot deliver a truly secure trusted-device guarantee today**, because the two things that make a device "trusted" rather than merely "registered" — platform attestation and secure key binding — are absent and require client-side native work and third-party SDKs beyond this backend.

A pragmatic, honestly-scoped delivery is:

- **Phase 1 (backend, feasible now):** Device registry + registration/revocation + device id on attendance + trust gate in the pipeline. Delivers "registered device" management and blocks unregistered devices. This is the part the existing architecture supports directly.
- **Phase 2 (security, requires client + SDK work):** Platform attestation and secure key binding. Delivers "trusted device" security. This is outside the current backend scope and depends on Angular/native client work not present in this repository.

---

## 6. Recommended integration shape (if approved)

1. **Module choice:** Either a new `Device` module (cleanest, preserves isolation) or extend `Identity` (devices are identity-bound). Given `UserDevice` already lives in `Notification` for push tokens, a dedicated `Device` module avoids conflating push tokens with trust. Expose `ITrustedDeviceLookupService` to Attendance via Shared contracts (following `IEmployeeLookupService`).
2. **Entity:** `TrustedDevice : BaseEntity` with `UserId`, `EmployeeId`, `OrganizationId`, `DeviceFingerprint`, `DevicePublicKey`, `Platform`, `TrustStatus`, `RegisteredAtUtc`, `RevokedAtUtc`, `LastSeenAtUtc`, `AttestationType`. Configure with Fluent API; add filtered unique index on `(UserId, DeviceFingerprint)` where not deleted.
3. **Attendance binding:** Add `DeviceId?` to `AttendanceRecord`; add a `deviceId` (or signed device token) to `ScanAttendanceRequest`/`CheckInRequest`; verify trust in `IAttendanceAuthenticationService` before geofence evaluation; persist `DeviceId` on the record.
4. **Trust gate:** Insert a device-trust check in `ScanAttendanceUseCase` (or `AuthenticateAsync`) returning a stable error code (e.g. `DEVICE_NOT_TRUSTED`, `DEVICE_REQUIRED`) consistent with the `AttendanceErrorCodes` family.
5. **Session coupling:** Add `DeviceId?` to `RefreshToken`; on device revocation, revoke all refresh tokens for that device.
6. **Configuration:** Add `Device:MaxDevicesPerEmployee`, `Device:RequireAttestation`, `Device:SigningKey` (dedicated, ≥ 32 bytes) to `appsettings.json`, mirroring `QrCode:SigningKey`.
7. **Audit:** Reuse `BaseEntity` audit fields; add device events to attendance reporting if needed.
8. **Tests:** Add `TrustedDeviceTests` mirroring `ScanAttendanceTests` / `DynamicQrCodeTests` (registration, revocation, trust gate, concurrency, cross-organization 403).

### 6.1 Constraints to respect

- Do not reuse or reference `Notification.UserDevice` from Attendance (module isolation).
- Do not trust any device identifier from the request body for authorization; resolve ownership from JWT claims (`ICurrentUserService`).
- Do not introduce attestation verification without the corresponding client + SDK; otherwise label the feature "registered device", not "trusted device", to avoid overstating security.
- Keep the modular monolith; do not split into microservices.
- Follow `ARIAHR_API_STANDARD.md` for endpoints (JWT, `[Authorize]`, ProblemDetails, CancellationToken, Scalar metadata).

---

## 7. Risks

- **Overstated security:** Shipping Phase 1 alone as "Trusted Device Management" would be misleading; web clients cannot prove device identity. Must be scoped and named accurately.
- **Module-boundary violations:** Temptation to reuse `UserDevice` directly; must instead add a contract.
- **Migration risk on production:** Adding `DeviceId` to `AttendanceRecord` and new tables needs guarded migrations (as done in `20261115103934_AddAttendanceScanGeofenceAndIdempotency`).
- **Key management:** A device-signing key must be provisioned per environment and never committed (same rule as `QrCode:SigningKey`).
- **Attestation SDK availability and cost:** Apple/Google attestation verification may require server-side libraries and ongoing maintenance.

---

## 8. Final answer

The existing AriaHR system **can support** a Trusted Device Management mechanism for employee attendance at the architectural level — the modular monolith, entity/repository/use-case patterns, JWT auth, attendance pipeline, and cross-module lookup contracts all accommodate it. It is **not supported today**: no device identity, trust store, registration lifecycle, device binding, attestation, or secure key storage exists. Delivering the full "trusted" (not merely "registered") guarantee additionally requires client-side native attestation work that is outside this backend repository. A phased approach is recommended: Phase 1 (backend device registry + attendance gate) is feasible now; Phase 2 (attestation + key binding) requires client and SDK investment.

**Build status of the inspected system:** `dotnet build AriaHR.sln` passed with 0 errors (only pre-existing NuGet vulnerability warnings and one `CS0114` shadowing warning). No code was changed by this assessment.