# پیشنهاد طراحی پایگاه داده — مدیریت دستگاه‌های معتمد (Trusted Device Management)

**دامنه:** طراحی مفهومی پایگاه داده برای احراز دستگاه در ثبت تردد کارکنان
**وضعیت:** پیشنهاد؛ منتظر تأیید. هیچ کد، Entity، Configuration، DbContext یا Migration ایجاد یا تغییر نکرده است.
**تاریخ:** ۲۰۲۶-۱۲-۱۵

---

## ۱. معماری پیشنهادی پایگاه داده

### ۱.۱ اصول حاکم بر طراحی

طراحی بر پایه قواعد فعلی AriaHR انجام شده است:

- **BaseEntity**: هر Entity از `AriaHR.Shared.BaseEntity` ارث می‌برد: `Id` (Guid)، `CreatedAtUtc`، `CreatedByUserId`، `UpdatedAtUtc`، `UpdatedByUserId`، `IsDeleted`، `DeletedAtUtc`، `DeletedByUserId`.
- **Entity خالص (POCO)**: بدون DataAnnotations، بدون منطق تجاری، بدون سازنده. پیکربندی فقط با Fluent API در `Infrastructure/Configurations`.
- **یک Entity در هر فایل** و نام فایل برابر نام Entity.
- **یک DbContext برای هر ماژول** و `ApplyConfigurationsFromAssembly`.
- **جدول تاریخچه Migration مستقل برای هر ماژول** با الگوی `__EFMigrationsHistory_<Module>`.
- **ایندکس‌های یکتای فیلترشده** با شرط `[IsDeleted] = 0` (مانند `EmployeeConfiguration`).
- **ستون‌های وضعیت و نوع به صورت رشته با طول محدود** (مانند `AttendanceRecord.Method` و `.Status` با طول ۵۰)، نه Enum در دیتابیس.
- **ارتباط بین ماژولی بدون FK و بدون Navigation**؛ شناسه ماژول دیگر فقط به صورت `Guid` ذخیره می‌شود (نمونه: `Employee.UserId` بدون Navigation به `User`، و `AttendanceRecord.WorkLocationId`).

### ۱.۲ انتخاب مالک ماژول: ماژول Identity

**توصیه: موجودیت‌های دستگاه معتمد در ماژول `Identity` قرار بگیرند** (Domain / Application / Infrastructure / API همان ماژول)، نه در ماژول جدید `Device` و نه در `Attendance` و نه در `Notification`.

دلایل:

1. **اتمیک بودن با RefreshToken**: `RefreshToken` در `IdentityDbContext` است. غیرفعال‌سازی یا جایگزینی دستگاه باید هم‌زمان RefreshTokenهای همان دستگاه را باطل کند. وقتی هر دو در یک DbContext باشند، این کار در یک تراکنش و یک `SaveChangesAsync` انجام می‌شود و نیازی به تراکنش توزیع‌شده یا قرارداد بین‌ماژولی برای ابطال توکن نیست. الگوی فعلی `EmployeeIdentityService` نشان می‌دهد تراکنش میان دو DbContext ممکن است، اما پیچیده و شکننده است؛ در اینجا لازم نیست.
2. **ماهیت احراز هویت**: دستگاه معتمد یک عامل احراز هویت (Factor) برای کاربر است؛ در کنار `RefreshToken`، `OtpCode` و `User` جای طبیعی دارد.
3. **حذف وابستگی ماژولی**: `TrustedDevice.UserId` می‌تواند FK واقعی به `Users.Id` داشته باشد، چون هر دو در یک ماژول‌اند.
4. **جلوگیری از ماژول غیرضروری**: طبق `02-MODULE_ARCHITECTURE_RULES.md` فصل ۱۱، ایجاد ماژول جدید فقط زمانی موجه است که لازم باشد. اینجا الزامی وجود ندارد.

**گزینه رد‌شده:** ماژول جداگانه `Device`. مزیت آن جداسازی کامل بود، اما برای ابطال RefreshToken به قرارداد بین‌ماژولی (Device → Identity) نیاز داشت و تراکنش جایگزینی دستگاه را دو‌مرحله‌ای می‌کرد. همچنین یک DbContext و Migration stream اضافه می‌ساخت. اگر در آینده دستگاه‌ها برای مقاصد دیگری (مثلاً امضای مدارک) گسترش یابند، جدا کردن آن‌ها در آن زمان ممکن است.

### ۱.۳ تفکیک کامل از Notification.UserDevice

`Notification.UserDevice` فقط توکن Push را نگه می‌دارد. در این طراحی:

- به `UserDevice` دست نمی‌زنیم.
- `TrustedDevice` هیچ رابطه، FK یا ارجاعی به `UserDevice` ندارد.
- `Attendance` هیچ ارجاعی به `Notification` ندارد.
- نام جداول و DbContext کاملاً جداست.

### ۱.۴ جدول کلی موجودیت‌ها

| موجودیت | مالک | نقش | وضعیت |
|---|---|---|---|
| `TrustedDevice` | Identity | هویت دستگاه، کلید عمومی، وضعیت چرخه عمر، اطلاعات فعال/غیرفعال/جایگزینی/ابطال | جدید |
| `TrustedDeviceHistory` | Identity | گزارش فقط‌افزودنی رویدادهای چرخه عمر دستگاه برای حسابرسی | جدید |
| `DeviceChallenge` | Identity | Nonce یک‌بارمصرف برای احراز مالکیت کلید خصوصی دستگاه حین تردد | جدید |
| `RefreshToken` | Identity | اتصال نشست به دستگاه + ابطال نشست‌های دستگاه | تغییر: افزودن `TrustedDeviceId` |
| `AttendanceRecord` | Attendance | اتصال رکورد تردد به دستگاه معتمد | تغییر: افزودن `TrustedDeviceId` |

هیچ موجودیت جداگانه‌ای برای «جایگزینی» یا «ابطال» ساخته نمی‌شود؛ این رویدادها در `TrustedDeviceHistory` ثبت می‌شوند و وضعیت جاری در `TrustedDevice` نگه داشته می‌شود.

---

## ۲. تعریف مفهومی موجودیت‌ها

### ۲.۱ `TrustedDevice`

مسئولیت: وضعیت جاری یک دستگاه ثبت‌شده برای یک کارمند در یک سازمان. کلید خصوصی هرگز ذخیره نمی‌شود.

| نام ویژگی | نوع .NET | اجباری | طول / نوع ستون | توضیح |
|---|---|---|---|---|
| `Id` | `Guid` | بله | PK | از `BaseEntity` |
| `OrganizationId` | `Guid` | بله | `uniqueidentifier` | مالکیت سازمانی؛ بدون FK به ماژول Organization |
| `EmployeeId` | `Guid` | بله | `uniqueidentifier` | کارمند مالک؛ بدون FK به ماژول Organization |
| `UserId` | `Guid` | بله | `uniqueidentifier` | FK به `Users.Id` (همین ماژول) |
| `Platform` | `string` | بله | `nvarchar(20)` | `Windows` / `Android` / `iOS` |
| `DeviceName` | `string?` | خیر | `nvarchar(100)` | نام نمایشی دستگاه |
| `OsVersion` | `string?` | خیر | `nvarchar(50)` | نسخه سیستم‌عامل |
| `AppVersion` | `string?` | خیر | `nvarchar(30)` | نسخه برنامه کلاینت |
| `PublicKey` | `string` | بله | `nvarchar(2048)` | کلید عمومی (PEM یا Base64 از SPKI) |
| `KeyAlgorithm` | `string` | بله | `nvarchar(50)` | الگوریتم کلید، مانند `ES256` یا `RS256` |
| `PublicKeyThumbprint` | `string` | بله | `nvarchar(64)` | SHA-256 کلید عمومی (Hex یا Base64URL)؛ شناسه پایدار دستگاه |
| `AttestationType` | `string?` | خیر | `nvarchar(50)` | `None` / `PlayIntegrity` / `AppAttest` / `DeviceCheck` |
| `AttestationVerifiedAtUtc` | `DateTime?` | خیر | `datetime2` | زمان تأیید attestation (فاز ۲) |
| `Status` | `string` | بله | `nvarchar(20)` | `Pending` / `Active` / `Deactivated` / `Replaced` / `Revoked` |
| `ActivatedAtUtc` | `DateTime?` | خیر | `datetime2` | زمان فعال‌سازی |
| `ActivatedByUserId` | `Guid?` | خیر | `uniqueidentifier` | کاربر فعال‌کننده (کارمند یا مدیر مرکز) |
| `DeactivatedAtUtc` | `DateTime?` | خیر | `datetime2` | زمان غیرفعال‌سازی |
| `DeactivatedByUserId` | `Guid?` | خیر | `uniqueidentifier` | کاربر غیرفعال‌کننده |
| `DeactivationReason` | `string?` | خیر | `nvarchar(500)` | دلیل غیرفعال‌سازی |
| `ReplacedAtUtc` | `DateTime?` | خیر | `datetime2` | زمان جایگزینی |
| `ReplacedByUserId` | `Guid?` | خیر | `uniqueidentifier` | مدیر مرکز مجازکننده جایگزینی |
| `ReplacementReason` | `string?` | خیر | `nvarchar(500)` | دلیل جایگزینی |
| `ReplacedByDeviceId` | `Guid?` | خیر | `uniqueidentifier` | دستگاه جانشین؛ FK خودارجاع به `TrustedDevices.Id` |
| `RevokedAtUtc` | `DateTime?` | خیر | `datetime2` | زمان ابطال |
| `RevokedByUserId` | `Guid?` | خیر | `uniqueidentifier` | کاربر ابطال‌کننده |
| `RevocationReason` | `string?` | خیر | `nvarchar(500)` | دلیل ابطال |
| `LastSeenAtUtc` | `DateTime?` | خیر | `datetime2` | آخرین استفاده موفق |
| `RowVersion` | `byte[]` | بله | `rowversion` | کنترل هم‌زمانی خوش‌بینانه |
| `IsDeleted` و سایر فیلدهای حسابرسی | از `BaseEntity` | — | — | ثبت ثبت‌کننده و زمان ثبت از `CreatedByUserId` / `CreatedAtUtc` بازاستفاده می‌شود |

یادداشت‌ها:

- **ثبت‌کننده و زمان ثبت**: به جای افزودن `RegisteredByUserId` و `RegisteredAtUtc`، از `CreatedByUserId` و `CreatedAtUtc` موجود در `BaseEntity` استفاده می‌شود. این کار از تکرار زیرساخت حسابرسی جلوگیری می‌کند (الزام «Do not duplicate existing audit infrastructure»).
- **حذف نرم**: دستگاه‌ها هرگز با `IsDeleted` حذف نمی‌شوند؛ تاریخچه با تغییر `Status` حفظ می‌شود. `IsDeleted` فقط برای سازگاری با `BaseEntity` و ایندکس‌های فیلترشده باقی می‌ماند.
- **کلید خصوصی**: هیچ ستونی برای آن وجود ندارد. فقط کلید عمومی و فراداده الگوریتم ذخیره می‌شود.
- **چرخه عمر وضعیت**:
  - `Pending` → `Active` (فعال‌سازی پس از اثبات مالکیت کلید)
  - `Active` → `Deactivated` (غیرفعال‌سازی)
  - `Deactivated` → `Active` (فعال‌سازی مجدد مجاز)
  - `Active` → `Replaced` (جایگزینی توسط مدیر مرکز)
  - `Active` یا `Deactivated` → `Revoked` (ابطال؛ برگشت‌پذیر نیست)
- **جایگزینی**: دستگاه قدیمی `Replaced` می‌شود و `ReplacedByDeviceId` به دستگاه جدید اشاره می‌کند. دستگاه جدید در همان تراکنش با وضعیت `Active` ساخته می‌شود. دلیل و زمان روی هر دو دستگاه و در History ثبت می‌شود.

### ۲.۲ `TrustedDeviceHistory`

مسئولیت: گزارش فقط‌افزودنی و تغییرناپذیر رویدادهای چرخه عمر دستگاه. این موجودیت «وضعیت جاری» نیست؛ تاریخچه است و برای پاسخ به «چه کسی، چه زمانی، چرا» استفاده می‌شود.

| نام ویژگی | نوع .NET | اجباری | طول / نوع ستون | توضیح |
|---|---|---|---|---|
| `Id` | `Guid` | بله | PK | از `BaseEntity` |
| `TrustedDeviceId` | `Guid` | بله | `uniqueidentifier` | FK به `TrustedDevices.Id` |
| `OrganizationId` | `Guid` | بله | `uniqueidentifier` | برای پرس‌وجوی سازمانی بدون Join اضافه |
| `EmployeeId` | `Guid` | بله | `uniqueidentifier` | برای پرس‌وجوی کارمندمحور |
| `EventType` | `string` | بله | `nvarchar(30)` | `Registered` / `Activated` / `Deactivated` / `Reactivated` / `Replaced` / `Revoked` |
| `FromStatus` | `string?` | خیر | `nvarchar(20)` | وضعیت قبل |
| `ToStatus` | `string?` | خیر | `nvarchar(20)` | وضعیت بعد |
| `ActorRole` | `string?` | خیر | `nvarchar(50)` | نقش عامل: `Employee` / `CenterManager` / `SystemAdmin` |
| `Reason` | `string?` | خیر | `nvarchar(500)` | دلیل رویداد |
| `RelatedDeviceId` | `Guid?` | خیر | `uniqueidentifier` | دستگاه مرتبط (مثلاً دستگاه جانشین) |
| `Metadata` | `string?` | خیر | `nvarchar(1000)` | جزئیات اضافی به صورت JSON کوتاه |
| `CreatedAtUtc` / `CreatedByUserId` | از `BaseEntity` | — | — | زمان رویداد و عامل انجام‌دهنده؛ بازاستفاده می‌شود |

- این جدول فقط درج می‌شود؛ به‌روزرسانی و حذف در سطح Application مجاز نیست.
- `IsDeleted` همیشه `false` است.
- FK به `TrustedDevice` با `DeleteBehavior.Restrict` است تا حذف تصادفی دستگاه، حسابرسی را از بین نبرد.

### ۲.۳ `DeviceChallenge`

مسئولیت: اثبات مالکیت کلید خصوصی دستگاه و جلوگیری از تکرار حمله (Replay) حین ثبت تردد یا فعال‌سازی دستگاه.

**ارزیابی ضرورت:** بدون ذخیره Nonce در سمت سرور، یک امضای معتبر می‌تواند تا زمان انقضای آن دوباره استفاده شود. چون پروژه Redis یا حافظه مشترک ندارد، جدول SQL ساده‌ترین گزینه سازگار با معماری فعلی است. این موجودیت از `TrustedDeviceHistory` جداست، چون ماهیت آن «چالش امنیتی کوتاه‌عمر» است، نه حسابرسی دائمی، و باید پاک‌سازی شود.

| نام ویژگی | نوع .NET | اجباری | طول / نوع ستون | توضیح |
|---|---|---|---|---|
| `Id` | `Guid` | بله | PK | از `BaseEntity` |
| `TrustedDeviceId` | `Guid` | بله | `uniqueidentifier` | FK به `TrustedDevices.Id` |
| `OrganizationId` | `Guid` | بله | `uniqueidentifier` | مالکیت سازمانی |
| `UserId` | `Guid` | بله | `uniqueidentifier` | کاربر درخواست‌کننده |
| `NonceHash` | `string` | بله | `nvarchar(64)` | SHA-256 از Nonce؛ خود Nonce ذخیره نمی‌شود |
| `Purpose` | `string` | بله | `nvarchar(30)` | `Attendance` / `DeviceActivation` |
| `ExpiresAtUtc` | `DateTime` | بله | `datetime2` | انقضای چالش (مثلاً ۶۰ ثانیه) |
| `ConsumedAtUtc` | `DateTime?` | خیر | `datetime2` | زمان مصرف یک‌باره |
| `CreatedAtUtc` | از `BaseEntity` | — | — | زمان صدور |

- چالش فقط یک بار قابل مصرف است: به‌روزرسانی شرطی `ConsumedAtUtc IS NULL AND ExpiresAtUtc > @now`.
- ردیف‌های منقضی و مصرف‌شده توسط یک Job دوره‌ای پاک می‌شوند. این جدول تاریخچه دائمی نیست.

### ۲.۴ تغییر `RefreshToken`

افزودن یک ستون:

| نام ویژگی | نوع .NET | اجباری | توضیح |
|---|---|---|---|
| `TrustedDeviceId` | `Guid?` | خیر | FK به `TrustedDevices.Id` با `DeleteBehavior.Restrict` |
| `TrustedDevice` | `TrustedDevice?` | خیر | Navigation درون همان ماژول |

- `null` برای نشست‌های غیرکارمندی (مدیر مرکز، مدیر سیستم) و نشست‌های قدیمی قبل از rollout معتبر است.
- برای نشست کارمند، هنگام ورود یا تبادل RefreshToken مقدار آن از دستگاه معتبر گرفته می‌شود، نه از بدنه درخواست.

### ۲.۵ تغییر `AttendanceRecord`

افزودن یک ستون:

| نام ویژگی | نوع .NET | اجباری | توضیح |
|---|---|---|---|
| `TrustedDeviceId` | `Guid?` | خیر | شناسه دستگاه معتمد؛ **بدون FK و بدون Navigation** (مرز ماژول Attendance → Identity) |

- `DeviceInfo` و `IPAddress` فعلی برای سازگاری و حسابرسی متنی باقی می‌مانند.
- رکوردهای قدیمی این ستون را `null` دارند.

---

## ۳. نمودار ER (Mermaid)

```mermaid
erDiagram
    Users ||--o{ TrustedDevices : "owns"
    Users ||--o{ RefreshTokens : "has"

    TrustedDevices ||--o{ TrustedDeviceHistories : "has history"
    TrustedDevices ||--o{ DeviceChallenges : "has challenges"
    TrustedDevices ||--o{ RefreshTokens : "scopes sessions"
    TrustedDevices ||--o| TrustedDevices : "replaced by"
    TrustedDevices ||--o{ AttendanceRecords : "records attendance (logical, no FK)"

    TrustedDevices {
        Guid Id PK
        Guid OrganizationId
        Guid EmployeeId
        Guid UserId FK
        string Platform
        string DeviceName
        string PublicKey
        string KeyAlgorithm
        string PublicKeyThumbprint
        string AttestationType
        datetime AttestationVerifiedAtUtc
        string Status
        datetime ActivatedAtUtc
        Guid ActivatedByUserId
        datetime DeactivatedAtUtc
        Guid DeactivatedByUserId
        string DeactivationReason
        datetime ReplacedAtUtc
        Guid ReplacedByUserId
        string ReplacementReason
        Guid ReplacedByDeviceId FK
        datetime RevokedAtUtc
        Guid RevokedByUserId
        string RevocationReason
        datetime LastSeenAtUtc
        bytearray RowVersion
        datetime CreatedAtUtc
        Guid CreatedByUserId
    }

    TrustedDeviceHistories {
        Guid Id PK
        Guid TrustedDeviceId FK
        Guid OrganizationId
        Guid EmployeeId
        string EventType
        string FromStatus
        string ToStatus
        string ActorRole
        string Reason
        Guid RelatedDeviceId
        string Metadata
        datetime CreatedAtUtc
        Guid CreatedByUserId
    }

    DeviceChallenges {
        Guid Id PK
        Guid TrustedDeviceId FK
        Guid OrganizationId
        Guid UserId
        string NonceHash
        string Purpose
        datetime ExpiresAtUtc
        datetime ConsumedAtUtc
        datetime CreatedAtUtc
    }

    RefreshTokens {
        Guid Id PK
        Guid UserId FK
        string TokenHash
        datetime ExpiresAtUtc
        bool IsRevoked
        datetime RevokedAtUtc
        string ReplacedByTokenHash
        string CreatedByIp
        Guid TrustedDeviceId FK
    }

    AttendanceRecords {
        Guid Id PK
        Guid OrganizationId
        Guid EmployeeId
        datetime CheckInTime
        datetime CheckOutTime
        string DeviceInfo
        Guid TrustedDeviceId
    }

    Users {
        Guid Id PK
        string PhoneNumber
        Guid OrganizationId
        bool IsActive
    }
```

توضیح نمودار:

- رابطه `TrustedDevices` با `TrustedDevices` برای `ReplacedByDeviceId` یک رابطه خودارجاع اختیاری است.
- رابطه `AttendanceRecords` با `TrustedDevices` منطقی است و FK دیتابیسی ندارد (مرز ماژول).
- `EmployeeId` عمداً FK ندارد، چون `Employee` در ماژول Organization است.
- رابطه `Users` با `TrustedDevices` و `RefreshTokens` درون یک ماژول است و FK دیتابیسی واقعی دارد.

---

## ۴. ایندکس‌ها و محدودیت‌ها

### ۴.۱ `TrustedDevices`

| نوع | ستون‌ها / شرط | هدف |
|---|---|---|
| PK | `Id` | شناسه |
| Unique filtered | `(OrganizationId, EmployeeId)` با فیلتر `[Status] = 'Active' AND [IsDeleted] = 0` | تضمین سیاست «یک دستگاه فعال برای هر کارمند» در سطح دیتابیس |
| Unique filtered | `(PublicKeyThumbprint)` با فیلتر `[Status] = 'Active' AND [IsDeleted] = 0` | جلوگیری از فعال شدن یک کلید روی دو دستگاه |
| Index | `(OrganizationId, EmployeeId, Status)` | لیست دستگاه‌های کارمند و بررسی وضعیت |
| Index | `(UserId)` | یافتن دستگاه‌های یک کاربر |
| Index | `(OrganizationId, Status)` | گزارش‌های سازمانی |
| Index | `(ReplacedByDeviceId)` | پیمایش زنجیره جایگزینی |
| FK | `UserId` → `Users.Id`، `DeleteBehavior.Restrict` | یکپارچگی با کاربر |
| FK خودارجاع | `ReplacedByDeviceId` → `TrustedDevices.Id`، `DeleteBehavior.Restrict` | یکپارچگی جایگزینی |

یادداشت مهم درباره ایندکس یکتای دستگاه فعال:

- این ایندکس سیاست فعلی «یک دستگاه فعال» را قطعی می‌کند و هم‌زمانی دو ثبت را ناممکن می‌سازد.
- اگر در آینده سیاست چند‌دستگاهی قابل‌پیکربندی شود، این ایندکس باید حذف و کنترل تعداد در تراکنش `Serializable` انجام شود. این موضوع در بخش ۱۰ به عنوان تصمیم باز ثبت شده است.

### ۴.۲ `TrustedDeviceHistories`

| نوع | ستون‌ها / شرط | هدف |
|---|---|---|
| PK | `Id` | شناسه |
| Index | `(TrustedDeviceId, CreatedAtUtc DESC)` | تاریخچه یک دستگاه |
| Index | `(OrganizationId, EmployeeId, CreatedAtUtc DESC)` | حسابرسی کارمند |
| FK | `TrustedDeviceId` → `TrustedDevices.Id`، `DeleteBehavior.Restrict` | حفظ حسابرسی |

### ۴.۳ `DeviceChallenges`

| نوع | ستون‌ها / شرط | هدف |
|---|---|---|
| PK | `Id` | شناسه |
| Unique | `(NonceHash)` | جلوگیری از تکرار Nonce |
| Index | `(TrustedDeviceId, ExpiresAtUtc)` | یافتن چالش‌های دستگاه و پاک‌سازی |
| Index | `(ExpiresAtUtc)` با فیلتر `[ConsumedAtUtc] IS NULL` | پاک‌سازی دوره‌ای چالش‌های منقضی |
| FK | `TrustedDeviceId` → `TrustedDevices.Id`، `DeleteBehavior.Restrict` | یکپارچگی |

### ۴.۴ `RefreshTokens`

| نوع | ستون‌ها / شرط | هدف |
|---|---|---|
| Index (جدید) | `(TrustedDeviceId)` با فیلتر `[TrustedDeviceId] IS NOT NULL` | ابطال سریع همه نشست‌های یک دستگاه |
| Index موجود | `(TokenHash)` یکتا | حفظ وضعیت فعلی |
| FK (جدید) | `TrustedDeviceId` → `TrustedDevices.Id`، `DeleteBehavior.Restrict` | یکپارچگی |

### ۴.۵ `AttendanceRecords`

| نوع | ستون‌ها / شرط | هدف |
|---|---|---|
| Index (جدید) | `(TrustedDeviceId, CheckInTime)` با فیلتر `[TrustedDeviceId] IS NOT NULL` | گزارش ترددهای یک دستگاه |
| ایندکس‌های موجود | بدون تغییر | حفظ وضعیت فعلی |

### ۴.۶ محدودیت‌های مقداری

- در پروژه فعلی CHECK Constraint برای رشته‌های وضعیت دیده نشد؛ الگو، اعتبارسنجی در Application و طول ستون در Fluent API است. برای حفظ سازگاری، همین الگو پیشنهاد می‌شود. افزودن CHECK Constraint برای `Status` و `Platform` اختیاری است و باید تصمیم گرفته شود.
- حداکثر طول‌ها با الگوی فعلی (`HasMaxLength`) تنظیم می‌شوند و ستون‌ها `nvarchar` هستند.

---

## ۵. مالکیت ماژول و مرزها

### ۵.۱ ماژول Identity (مالک)

- موجودیت‌ها: `TrustedDevice`، `TrustedDeviceHistory`، `DeviceChallenge`.
- DbContext: همان `IdentityDbContext`؛ DbSetهای جدید:
  - `TrustedDevices`
  - `TrustedDeviceHistories`
  - `DeviceChallenges`
- پیکربندی‌ها در `Modules/Identity/Infrastructure/Configurations`:
  - `TrustedDeviceConfiguration`
  - `TrustedDeviceHistoryConfiguration`
  - `DeviceChallengeConfiguration`
- Migration در `Modules/Identity/Infrastructure/Migrations` با همان تاریخچه `__EFMigrationsHistory_Identity`.
- Application:
  - قراردادهای Repository: `ITrustedDeviceRepository`، `ITrustedDeviceHistoryRepository`، `IDeviceChallengeRepository`.
  - UseCaseها: ثبت دستگاه، فعال‌سازی، غیرفعال‌سازی، جایگزینی توسط مدیر مرکز، ابطال، صدور و تأیید چالش، جست‌وجوی دستگاه.
  - سرویس داخلی برای اعتبارسنجی امضا با کلید عمومی.
- API: کنترلر مدیریت دستگاه‌ها با سیاست‌های موجود `EmployeePolicy` و `CenterManagerPolicy`.

### ۵.۲ ماژول Attendance (مصرف‌کننده)

- فقط ستون `TrustedDeviceId` را به `AttendanceRecord` اضافه می‌کند.
- هیچ DbSet یا ارجاعی به `IdentityDbContext` ندارد.
- درخواست ثبت تردد فیلدهای `DeviceId`، `ChallengeId` و `Signature` را می‌گیرد.
- دروازه اعتماد (Trust Gate) پیش از ارزیابی GPS/QR/geofence و پیش از ذخیره رکورد اجرا می‌شود.
- این دروازه باید در هر سه مسیر ثبت تردد اعمال شود: `ScanAttendanceUseCase`، `CheckInUseCase` و `CheckOutUseCase`.

### ۵.۳ قرارداد بین‌ماژولی در `AriaHR.Shared`

طبق الگوی موجود `IEmployeeLookupService` و `IWorkLocationLookupService`، یک قرارداد در `AriaHR.Shared/Services` اضافه می‌شود:

```csharp
public interface ITrustedDeviceLookupService
{
    Task<TrustedDeviceAuthResult> VerifyAttendanceDeviceAsync(
        Guid userId,
        Guid employeeId,
        Guid organizationId,
        Guid deviceId,
        Guid challengeId,
        string signature,
        CancellationToken cancellationToken = default);
}
```

- پیاده‌سازی در `Identity.Infrastructure` است و در composition root ثبت می‌شود.
- `Attendance` فقط به `AriaHR.Shared` وابسته می‌ماند و به Identity ارجاع نمی‌دهد.
- نتیجه شامل: معتبر بودن، شناسه دستگاه، دلیل خطا (`DEVICE_REQUIRED`, `DEVICE_NOT_TRUSTED`, `DEVICE_REVOKED`, `CHALLENGE_INVALID`, `SIGNATURE_INVALID`).

برای جایگزینی توسط مدیر مرکز، Identity باید سازمان کارمند را بداند. قرارداد `IEmployeeLookupService` فعلی فقط `GetEmployeeDetailsByUserIdAsync` و نام‌ها را دارد؛ افزودن متد `GetEmployeeOrganizationAsync(Guid employeeId)` به همان قرارداد پیشنهاد می‌شود (توسعه قرارداد موجود، بدون ماژول جدید).

### ۵.۴ مرزهای نقض‌نشده

- Attendance → Identity: فقط از طریق `ITrustedDeviceLookupService`.
- Identity → Organization: فقط از طریق `IEmployeeLookupService`.
- Attendance → Notification: هیچ ارتباطی؛ `UserDevice` استفاده نمی‌شود.
- `AriaHR.Shared` فقط قرارداد و DTOهای نتیجه را دارد، نه Entity یا Configuration.

---

## ۶. استراتژی یکپارچگی با RefreshToken

### ۶.۱ اتصال نشست به دستگاه

1. هنگام ورود کارمند یا تبادل RefreshToken، اگر کلاینت دستگاه معتبر معرفی کند، `TrustedDeviceId` روی رکورد RefreshToken ثبت می‌شود.
2. این مقدار از بدنه درخواست به‌عنوان مبنای مجوز پذیرفته نمی‌شود؛ سرور دستگاه را با `UserId` کاربر بررسی می‌کند.
3. برای نشست مدیران و نشست‌های قدیمی مقدار `null` می‌ماند.

### ۶.۲ ابطال هم‌زمان

- در غیرفعال‌سازی، جایگزینی یا ابطال دستگاه، در همان تراکنش همه RefreshTokenهای فعال با `TrustedDeviceId = @deviceId` به‌روزرسانی می‌شوند:
  - `IsRevoked = true`
  - `RevokedAtUtc = now`
- نکته: `RevokeAllUserTokensAsync` فعلی فقط `RevokedAtUtc` را تنظیم می‌کند. برای جلوگیری از ناسازگاری، مسیر جدید باید هر دو فیلد را با هم تنظیم کند و در صورت تأیید، رفتار متد موجود نیز یکسان‌سازی شود.

### ۶.۳ اعتبارسنجی در زمان Refresh

- در UseCase تبادل RefreshToken، اگر توکن `TrustedDeviceId` دارد، وضعیت دستگاه باید `Active` باشد.
- اگر دستگاه `Deactivated`، `Replaced` یا `Revoked` باشد، تبادل رد می‌شود و توکن باطل می‌گردد.

### ۶.۴ Access Tokenهای قبلاً صادرشده

- JWT کوتاه‌عمر است و با ابطال RefreshToken فوراً باطل نمی‌شود.
- به همین دلیل، **دروازه اعتماد Attendance باید در هر درخواست وضعیت دستگاه را از دیتابیس بخواند** و به Claim داخل JWT اکتفا نکند.
- افزودن Claim `device_id` به Access Token اختیاری و کمکی است؛ مرجع تصمیم همیشه دیتابیس است.

### ۶.۵ سناریوی نتیجه

- دستگاه غیرفعال شود → `RefreshToken`های آن باطل می‌شوند → تبادل بعدی شکست می‌خورد.
- Access Token فعلی هنوز معتبر است، اما درخواست تردد با آن به دلیل بررسی وضعیت دستگاه در دروازه اعتماد رد می‌شود.
- بنابراین الزام «جلوگیری از ثبت تردد با نشست‌های صادرشده قبلی» برآورده می‌شود.

---

## ۷. استراتژی تراکنش جایگزینی دستگاه

عملیات جایگزینی توسط مدیر مرکز مجاز انجام می‌شود.

### ۷.۱ پیش‌شرط‌ها

- کاربر جاری نقش `CenterManager` دارد (از Claims).
- `OrganizationId` مدیر با `OrganizationId` دستگاه قدیمی برابر است؛ در غیر این صورت `403`.
- دستگاه قدیمی وجود دارد و وضعیت آن `Active` یا `Deactivated` است؛ اگر `Revoked` یا `Replaced` باشد، عملیات رد می‌شود.
- دستگاه جدید هنوز ثبت نشده و کلید عمومی معتبر دارد (فرمت، الگوریتم مجاز، طول کلید).
- سیاست «یک دستگاه فعال» رعایت می‌شود.

### ۷.۲ مراحل در یک تراکنش

تراکنش روی `IdentityDbContext` با سطح `Serializable` (الگوی موجود `LeaveRequestRepository.BeginTransactionAsync`) اجرا می‌شود:

1. خواندن دستگاه قدیمی به صورت Tracked.
2. بررسی هم‌زمانی با `RowVersion` (در صورت تغییر هم‌زمان، `DbUpdateConcurrencyException` و پاسخ `409`).
3. ساخت `TrustedDevice` جدید با:
   - `Status = Active`
   - `ReplacedAtUtc = null` و `ReplacedByDeviceId = null` (این دستگاه خودش جانشین است، نه جایگزین‌شده)
   - `ActivatedAtUtc = now`، `ActivatedByUserId = managerId`
   - `CreatedAtUtc = now`، `CreatedByUserId = managerId`
4. به‌روزرسانی دستگاه قدیمی:
   - `Status = Replaced`
   - `DeactivatedAtUtc = now`، `DeactivatedByUserId = managerId`
   - `ReplacedAtUtc = now`، `ReplacedByUserId = managerId`
   - `ReplacementReason = reason`
   - `ReplacedByDeviceId = newDevice.Id`
   - `DeactivationReason = reason` (اختیاری، برای یکپارچگی)
   - `UpdatedAtUtc = now`، `UpdatedByUserId = managerId`
5. درج دو رکورد `TrustedDeviceHistory`:
   - برای دستگاه قدیمی: `EventType = Replaced`، `FromStatus = Active/Deactivated`، `ToStatus = Replaced`، `ActorRole = CenterManager`، `Reason`، `RelatedDeviceId = newDevice.Id`.
   - برای دستگاه جدید: `EventType = Registered` و سپس `Activated` (یا یک رویداد `Replaced` با `RelatedDeviceId = oldDevice.Id`؛ تصمیم در بخش ۱۰).
6. به‌روزرسانی یکجای RefreshTokenها:
   - `IsRevoked = true`، `RevokedAtUtc = now` برای همه توکن‌های فعال دستگاه قدیمی.
7. فراخوانی یک `SaveChangesAsync` و سپس `CommitAsync`.
8. در صورت هر خطا: `RollbackAsync`.

### ۷.۳ چرا یک DbContext کافی است

چون `TrustedDevice`، `TrustedDeviceHistory` و `RefreshToken` همگی در `IdentityDbContext` هستند، همه مراحل ۳ تا ۷ در یک تراکنش دیتابیسی اتمیک‌اند. هیچ قرارداد بین‌ماژولی یا تراکنش توزیع‌شده لازم نیست. این مهم‌ترین دلیل انتخاب Identity به عنوان مالک است.

### ۷.۴ قید یکتایی و هم‌زمانی

- اگر دو مدیر هم‌زمان دو دستگاه جدید بسازند، ایندکس یکتای `(OrganizationId, EmployeeId) WHERE Status = 'Active'` مانع دوم می‌شود. استثنای `SqlException` با شماره ۲۶۰۱/۲۶۲۷ (الگوی موجود `AttendanceRecordRepository`) به خطای `409` ترجمه می‌شود.
- `RowVersion` مانع به‌روزرسانی دستگاه قدیمی بر اساس داده کهنه می‌شود.

### ۷.۵ جایگزینی در حالت چند‌دستگاهی (آینده)

اگر سیاست چند‌دستگاهی فعال شود، ایندکس یکتا حذف می‌شود و کنترل «حداکثر تعداد دستگاه فعال» در همان تراکنش `Serializable` با شمارش رکوردها انجام می‌شود. ساختار تراکنش تغییری نمی‌کند.

---

## ۸. ملاحظات امنیتی و هم‌زمانی

### ۸.۱ امنیت

- **کلید خصوصی هرگز در سرور ذخیره نمی‌شود**؛ فقط کلید عمومی، الگوریتم و Thumbprint.
- **اعتبارسنجی امضا در سرور**: امضای چالش با کلید عمومی ذخیره‌شده بررسی می‌شود. الگوریتم‌های مجاز باید Allowlist باشند (مثلاً `ES256` و `RS256` با حداقل طول کلید).
- **فرمت کلید**: فقط فرمت استاندارد (SPKI/PEM) پذیرفته می‌شود؛ کلید نامعتبر یا با طول کم رد می‌شود.
- **چالش یک‌بارمصرف**: Nonce تصادفی امن (حداقل ۱۶ بایت)، فقط Hash آن ذخیره می‌شود، TTL کوتاه (مثلاً ۶۰ ثانیه)، مصرف با به‌روزرسانی شرطی. اختلاف ساعت سرور و کلاینت باید در TTL لحاظ شود.
- **جلوگیری از Replay**: چالش مصرف‌شده یا منقضی دیگر پذیرفته نمی‌شود؛ Idempotency موجود Attendance نیز مانع ثبت تکراری می‌شود، اما جایگزین امنیت امضا نیست.
- **مالکیت از Claims**: `UserId`، `EmployeeId` و `OrganizationId` از JWT و سرویس‌های Lookup گرفته می‌شوند، نه از بدنه درخواست.
- **مدیر مرکز**: فقط برای کارمندان سازمان خودش مجاز است؛ بررسی `OrganizationId` اجباری است.
- **ابطال فوری**: وضعیت دستگاه در هر درخواست از دیتابیس خوانده می‌شود.
- **عدم ثبت اطلاعات حساس**: کلید عمومی، امضا و Nonce در لاگ نوشته نمی‌شوند؛ امضا فقط در صورت نیاز برای عیب‌یابی با شناسه درخواست ثبت می‌شود.
- **Rate Limiting**: برای Endpointهای ثبت دستگاه، صدور چالش و ثبت تردد پیشنهاد می‌شود (در گزارش قبلی نیز به عنوان کار باقی‌مانده ذکر شده بود).
- **Attestation**: ذخیره `AttestationType` و `AttestationVerifiedAtUtc` آماده فاز ۲ است. تا زمانی که تأیید سمت سرور وجود ندارد، مقدار `None` ثبت می‌شود و ادعای امنیت سخت‌افزاری مطرح نمی‌شود.

### ۸.۲ هم‌زمانی

- **RowVersion** روی `TrustedDevice` برای جلوگیری از تغییر هم‌زمان وضعیت (مثلاً ابطال و جایگزینی هم‌زمان).
- **ایندکس یکتای فیلترشده** برای «یک دستگاه فعال» و Thumbprint فعال.
- **تراکنش Serializable** برای ثبت/فعال‌سازی/جایگزینی.
- **مصرف اتمیک چالش** با `ExecuteUpdateAsync` شرطی یا تراکنش:
  - شرط: `Id == challengeId AND TrustedDeviceId == deviceId AND ConsumedAtUtc == null AND ExpiresAtUtc > now`
  - اگر تعداد ردیف‌های به‌روزرسانی‌شده صفر باشد، چالش نامعتبر است.
- **ثبت History و وضعیت در یک SaveChanges** تا هیچ وضعیتی بدون رویداد ثبت نشود.
- **الگوی ترجمه خطای یکتایی** از `AttendanceRecordRepository` برای پاسخ `409` بازاستفاده می‌شود.

---

## ۹. استراتژی Migration برای کارکنان موجود

### ۹.۱ اصول

- Migrationها **افزایشی و بدون شکستن داده موجود** هستند.
- هیچ داده‌ای برای دستگاه‌های قدیمی Backfill نمی‌شود؛ چون دستگاه معتمدی وجود نداشته است.
- هیچ ستون موجودی حذف یا تغییر نوع نمی‌شود.

### ۹.۲ مراحل

1. **Migration اول (Identity)**: ایجاد جداول `TrustedDevices`، `TrustedDeviceHistories`، `DeviceChallenges` با ایندکس‌ها و FKها. جدول‌ها خالی هستند؛ ایجاد ایندکس یکتا روی جدول خالی بی‌خطر است.
2. **Migration دوم (Identity)**: افزودن ستون nullable `TrustedDeviceId` به `RefreshTokens` + FK + ایندکس فیلترشده. مقادیر موجود `null` می‌مانند.
3. **Migration سوم (Attendance)**: افزودن ستون nullable `TrustedDeviceId` به `AttendanceRecords` + ایندکس فیلترشده. رکوردهای موجود `null` می‌مانند.
4. هر Migration در تاریخچه مربوط به خود ثبت می‌شود: `__EFMigrationsHistory_Identity` و `__EFMigrationsHistory_Attendance`.

### ۹.۳ سازگاری با کارکنان و کلاینت‌های موجود

- کارکنان موجود پس از به‌روزرسانی کلاینت، اولین دستگاه خود را ثبت می‌کنند. تا آن زمان هیچ دستگاه معتمدی ندارند.
- در حالت اعمال اجباری (Enforce)، کارمند بدون دستگاه فعال نمی‌تواند تردد ثبت کند؛ بنابراین Rollout باید مرحله‌ای باشد:
  1. **Disabled**: ستون‌ها و Endpointها فعال‌اند، اما ثبت تردد بدون دستگاه پذیرفته می‌شود.
  2. **Shadow/Audit**: تردد بدون دستگاه یا با دستگاه نامعتبر پذیرفته می‌شود، اما رویداد آن ثبت می‌شود تا میزان آمادگی کاربران سنجیده شود.
  3. **Enforce**: فقط دستگاه فعال با امضای معتبر پذیرفته می‌شود.
- این حالت با گزینه پیکربندی (مانند `GpsValidationOptions` و `AttendancePolicyOptions`) کنترل می‌شود و نیاز به Migration ندارد.
- نشست‌های موجود مدیران و کارکنان با `TrustedDeviceId = null` معتبر می‌مانند. پس از Enforce، نشست کارمند بدون دستگاه در دروازه اعتماد رد می‌شود تا دوباره وارد شود.
- رکوردهای تردد قدیمی `TrustedDeviceId = null` و `DeviceInfo` متنی خود را حفظ می‌کنند.

### ۹.۴ بازگشت (Rollback)

- در صورت نیاز، Migrationها فقط ستون‌های nullable و جداول جدید را حذف می‌کنند. چون هیچ ستون موجودی تغییر نکرده، بازگشت کم‌خطر است.
- پیش از اجرا روی محیط تولید، مانند Migrationهای قبلی، پشتیبان‌گیری و بررسی اسکریپت SQL الزامی است.

### ۹.۵ چه چیزی Migration نمی‌شود

- هیچ دستگاهی به صورت پیش‌فرض برای کارکنان ساخته نمی‌شود.
- هیچ تبدیلی از `Notification.UserDevice` انجام نمی‌شود.
- هیچ داده‌ای از `AttendanceRecord.DeviceInfo` استخراج و به `TrustedDeviceId` تبدیل نمی‌شود؛ آن رشته قابل اعتماد نیست.

---

## ۱۰. ریسک‌ها و تصمیم‌های باز

| # | موضوع | ریسک / تصمیم باز | پیشنهاد |
|---|---|---|---|
| ۱ | مالکیت ماژول | جدا کردن Device به ماژول مستقل، تراکنش ابطال نشست و جایگزینی را پیچیده می‌کند | Identity به عنوان مالک؛ نیاز به تأیید معماری |
| ۲ | سیاست چند‌دستگاهی | ایندکس یکتای «یک دستگاه فعال» با سیاست قابل‌پیکربندی آینده ناسازگار است | در فاز اول ایندکس؛ هنگام فعال‌سازی چند‌دستگاهی حذف ایندکس و کنترل در تراکنش Serializable |
| ۳ | فعال‌سازی خودکار یا تأیید مدیر | مشخص نیست ثبت اولیه دستگاه توسط کارمند بلافاصله `Active` شود یا نیاز به تأیید مدیر مرکز داشته باشد | ثبت توسط کارمند → `Pending`، فعال‌سازی پس از اثبات مالکیت کلید؛ جایگزینی فقط با مدیر مرکز |
| ۴ | Attestation | بدون Play Integrity / App Attest، دستگاه فقط «ثبت‌شده» است نه «معتمد سخت‌افزاری» | فاز ۲؛ در فاز اول شفاف‌سازی نام و مستندسازی محدودیت |
| ۵ | Windows | وب‌اپلیکیشن نمی‌تواند کلید سخت‌افزاری قابل اتکا تولید کند؛ Windows Hello/TPM نیاز به کلاینت دسکتاپ یا WebAuthn دارد | تصمیم درباره کلاینت Windows و روش ذخیره کلید |
| ۶ | صدور رویداد جایگزینی | یک رویداد `Replaced` برای دستگاه جدید یا دو رویداد `Registered` و `Activated`؟ | یک رویداد `Replaced` روی دستگاه قدیمی + `Registered` و `Activated` روی دستگاه جدید برای وضوح |
| ۷ | نگهداری DeviceChallenge | رشد جدول چالش‌ها | Job پاک‌سازی دوره‌ای؛ حذف چالش‌های منقضی و مصرف‌شده قدیمی |
| ۸ | RevokeAllUserTokensAsync | فقط `RevokedAtUtc` را تنظیم می‌کند و `IsRevoked` را نه | یکسان‌سازی در صورت تأیید تغییر رفتار موجود |
| ۹ | CHECK Constraint | پروژه فعلی از آن استفاده نمی‌کند | اعتبارسنجی در Application؛ افزودن CHECK اختیاری |
| ۱۰ | مقیاس و کارایی | یک نوشتن چالش و به‌روزرسانی آن در هر ثبت تردد | TTL کوتاه و ایندکس‌های موجود؛ در صورت فشار بالا، جایگزینی با حافظه توزیع‌شده در آینده |
| ۱۱ | چرخش کلید (Key Rotation) | تغییر کلید عمومی دستگاه فعال | طراحی فعلی کلید جدید را دستگاه جدید حساب می‌کند؛ چرخش کلید درون یک دستگاه در فاز بعد |
| ۱۲ | حذف دائمی دستگاه‌ها | حفظ حسابرسی در برابر درخواست حذف | هیچ حذف فیزیکی یا نرم؛ فقط وضعیت `Revoked` |

---

## ۱۱. مقایسه با الگوهای موجود AriaHR و توجیه تصمیم‌ها

| تصمیم طراحی | الگوی موجود در AriaHR | توجیه |
|---|---|---|
| ارث‌بری از `BaseEntity` | همه Entityها مانند `AttendanceRecord`، `Employee`، `RefreshToken` | سازگاری کامل با Audit و Soft Delete موجود |
| پیکربندی Fluent API در `Infrastructure/Configurations` | `AttendanceRecordConfiguration`، `RefreshTokenConfiguration` | طبق قاعده Entity و ساختار ماژول |
| رشته برای `Status` و `Platform` | `AttendanceRecord.Status`، `QRCode.IsActive` | جلوگیری از Enum در دیتابیس و حفظ خوانایی |
| ایندکس یکتای فیلترشده | `EmployeeConfiguration` (`NationalCode` با `[IsDeleted] = 0`) و `AttendanceRecordConfiguration` | تضمین یکتایی در سطح دیتابیس در برابر هم‌زمانی |
| `RowVersion` | در پروژه فعلی وجود ندارد | الزام صریح کنترل هم‌زمانی در چرخه عمر دستگاه؛ افزودن آن محدود به جدول جدید است و به جداول موجود دست نمی‌زند |
| جدول History جدا | حسابرسی فعلی فقط از `BaseEntity` استفاده می‌کند و رویدادمحور نیست | رویدادهای چرخه عمر با دلیل و نقش عامل قابل بازاستفاده از `BaseEntity` نیستند؛ افزودن یک موجودیت لازم است |
| `DeviceChallenge` | الگوی توکن HMAC در `QrCodeTokenService` وجود دارد | توکن HMAC بدون حالت، Replay را تا انقضا جلوگیری نمی‌کند؛ جدول چالش این خلأ را پر می‌کند |
| FK درون‌ماژولی و بدون FK بین‌ماژولی | `Employee.UserId` بدون Navigation؛ `AttendanceRecord.WorkLocationId` بدون FK | رعایت جداسازی ماژول |
| قرارداد Lookup در Shared | `IEmployeeLookupService`، `IWorkLocationLookupService` | تنها مسیر مجاز ارتباط Attendance با Identity |
| تاریخچه Migration جدا | `__EFMigrationsHistory_Attendance`، `__EFMigrationsHistory_Identity` | حفظ الگوی فعلی `AddDbContext` |
| استفاده از `Serializable` و ترجمه خطای ۲۶۰۱/۲۶۲۷ | `LeaveRequestRepository` و `AttendanceRecordRepository` | الگوی اثبات‌شده در پروژه برای هم‌زمانی |

---

## ۱۲. خلاصه و درخواست تأیید

- سه موجودیت جدید در ماژول Identity پیشنهاد شد: `TrustedDevice`، `TrustedDeviceHistory`، `DeviceChallenge`.
- یک ستون nullable به `RefreshToken` و یک ستون nullable به `AttendanceRecord` اضافه می‌شود.
- `Notification.UserDevice` بدون تغییر و کاملاً جدا می‌ماند.
- هیچ فایل منبع، Entity، Configuration، DbContext یا Migration تغییر نکرده و هیچ فرمان دیتابیسی اجرا نشده است.
- منتظر تأیید این طراحی برای ورود به مرحله پیاده‌سازی هستم.
