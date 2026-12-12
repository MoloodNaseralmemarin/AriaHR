# Prompt for the Angular team — attendance work location

Copy the text below into the Angular project chat or ticket.

---

You are working on the Angular employee attendance page. The backend now verifies attendance against the work
location that the employee selects. Do these changes.

## 1. Load the work locations and let the employee select one

Call `GET /api/attendance/work-locations` with the signed-in employee's token. The server returns the active
locations of the employee's own center. Do not send an organization or center id in the request.

Response item:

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

Rules for the page:

- Show the locations in a select list or a card list. Show `name`. `address` can be `null`, so show the
  coordinates when the address is empty.
- The employee must select a location before check-in or scan. Do not select a location for the employee and do
  not choose the nearest one. Keep the selection on the page and send it with every request.
- Show the mode per location: `GPS_ONLY` means GPS only, `QR_CODE_AND_GPS` means GPS and a QR scan.
- Open the QR scanner only when the selected location has `qrCodeRequired: true`.
- If the list is empty, show a message that no work location is available, and disable check-in.

## 2. Send `workLocationId` in the request body

`workLocationId` is a GUID string.

- `POST /api/attendance/scan` — required.
- `POST /api/attendance/check-in` — required.
- `POST /api/attendance/check-out` — optional. Send the same `workLocationId` that the open check-in used. The
  server rejects a different one with `WORK_LOCATION_MISMATCH`.

Scan body:

```json
{
  "workLocationId": "3f2504e0-4f89-11d3-9a0c-0305e82c3301",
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

- Send `qrCodeToken` only for `QR_CODE_AND_GPS` locations. Do not send it for `GPS_ONLY` locations.
- Always send `latitude`, `longitude`, `gpsAccuracyInMeters` and `locationTimestampUtc` from the current device
  reading. Use a fresh reading for every request.
- Keep one `idempotencyKey` per user action and reuse it on retry.

## 3. Show the errors to the employee

`POST /api/attendance/scan` returns `{ success, code, message, data }`.
`/check-in` and `/check-out` return `ProblemDetails` with the code in the `errorCode` extension.
Read the code, not the text. The text can change.

| Code | HTTP | What the employee must do |
|---|---|---|
| `WORK_LOCATION_REQUIRED` | 400 | Select a work location and try again |
| `WORK_LOCATION_NOT_FOUND` | 404 | Reload the location list, then select again |
| `WORK_LOCATION_INACTIVE` | 400 | This location is closed. Select another location |
| `WORK_LOCATION_ACCESS_DENIED` | 403 | This location is not for your center. Select another location |
| `WORK_LOCATION_MISMATCH` | 400 | Check out at the location of your open check-in |
| `ATTENDANCE_METHOD_INVALID` | 400 | This location cannot be used for attendance. Select another location |
| `QR_CODE_REQUIRED` | 400 | Scan the QR code shown at the location |
| `QR_CODE_INVALID` | 400 | Scan the QR code again |
| `QR_CODE_EXPIRED` | 400 | The code changed. Scan the new code |
| `QR_CODE_DISABLED` | 400 | QR scanning is off here. Tell your center manager |
| `QR_LOCATION_MISMATCH` | 400 | That is another site's code. Scan the code of your selected location |
| `QR_CODE_NOT_ALLOWED` | 400 | This location needs GPS only. Close the scanner and send the request without a token |
| `LOCATION_UNAVAILABLE` | 400 | Turn on location on the device and allow it for the app |
| `LOCATION_COORDINATES_INVALID` | 400 | Read the GPS position again |
| `LOCATION_ACCURACY_INSUFFICIENT` | 400 | Wait for a better GPS signal and try again |
| `LOCATION_DATA_EXPIRED` | 400 | Read the GPS position again |
| `LOCATION_TIMESTAMP_INVALID` | 400 | Send the device time, not a future time |
| `OUTSIDE_ALLOWED_RADIUS` | 400 | You are outside the radius of the selected location |
| `DUPLICATE_ATTENDANCE` | 409 | You already have an open check-in |
| `INVALID_ATTENDANCE_ACTION` | 400 | There is no open check-in to close |
| `IDEMPOTENCY_KEY_REUSED` | 409 | Use a new idempotency key for this action |
| `EMPLOYEE_NOT_AUTHORIZED` | 403 | Your account has no access to this center |
| `EMPLOYEE_NOT_FOUND` | 403 | Your account has no employee record |

On `OUTSIDE_ALLOWED_RADIUS`, `LOCATION_ACCURACY_INSUFFICIENT` and `LOCATION_DATA_EXPIRED`, show a retry button.
On `WORK_LOCATION_INACTIVE`, `WORK_LOCATION_ACCESS_DENIED` and `ATTENDANCE_METHOD_INVALID`, reload the location list
and ask the employee to select again.

## 4. Do not do these

- Do not send a center or organization attendance method. The backend ignores it.
- Do not pick a work location on the client. The employee selects it.
- Do not resend a request without `workLocationId` to "try GPS only". The backend rejects it.
- Do not map an unknown code to a success state. Show the `message` from the response.

## 5. Done when

- The page loads the location list and the employee selects a location.
- `workLocationId` is in every scan and check-in body, and in check-out when a check-in is open.
- The QR field appears only for `QR_CODE_AND_GPS` locations.
- Every code in the table has a message for the employee, and the unknown-code path shows the server message.
