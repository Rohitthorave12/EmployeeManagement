# Employee Management

ASP.NET Core MVC application for employee registration and management, using SQL Server and Entity Framework Core.

## Prerequisites

- .NET 10 SDK
- SQL Server LocalDB or a compatible SQL Server instance
- Administrator credentials supplied through .NET user secrets during development or environment variables in deployment

## Setup

From the solution directory, initialize user secrets once and set a unique administrator username and password:

```powershell
dotnet user-secrets init --project EmployeeManagement.Web\EmployeeManagement.Web.csproj
dotnet user-secrets set "Admin:Username" "admin" --project EmployeeManagement.Web\EmployeeManagement.Web.csproj
dotnet user-secrets set "Admin:Password" "<use-a-long-unique-password>" --project EmployeeManagement.Web\EmployeeManagement.Web.csproj
```

For deployment, configure `Admin__Username` and `Admin__Password` through the host's secret manager/environment. The application refuses to start if either value is missing. At startup, it hashes the configured password with ASP.NET Core's `PasswordHasher`; the hash is held in memory and no account password is stored in the database or source code.

## Database configuration and migrations

The default connection string in `EmployeeManagement.Web\appsettings.json` targets LocalDB and `EmployeeManagementDB`. Override it with `ConnectionStrings__DefaultConnection` when needed. For remote SQL Server, enable encryption and validate the server certificate (for example, `Encrypt=True;TrustServerCertificate=False`) and configure a trusted certificate chain. Do not disable certificate validation in production.

The application does not apply EF migrations automatically. Inspect and apply reviewed migrations explicitly:

```powershell
dotnet ef migrations list --project EmployeeManagement.Web\EmployeeManagement.Web.csproj --startup-project EmployeeManagement.Web\EmployeeManagement.Web.csproj
dotnet ef database update --project EmployeeManagement.Web\EmployeeManagement.Web.csproj --startup-project EmployeeManagement.Web\EmployeeManagement.Web.csproj
```

All four migrations are currently applied, including `20261209175209_AddNotificationsAndRestrictMasterDataDeletes`. Do not reset or drop the database. Employee data is retained. The application seeds missing Department and Location master records idempotently at startup.

### Optional demo location data

To add these sample locations manually, open the script in SQL Server Management Studio and execute it against the database after applying the migrations. This script is not run automatically by the application and can be run again safely; it inserts only missing Pincode/City pairs.

```sql
USE EmployeeManagementDB;
GO

INSERT INTO Locations (Pincode, City, State, Country)
SELECT v.Pincode, v.City, v.State, 'India'
FROM (VALUES
    ('110001', 'New Delhi GPO', 'Delhi'),
    ('110002', 'Indraprastha', 'Delhi'),
    ('110003', 'Lodi Road', 'Delhi'),
    ('110004', 'Rashtrapati Bhawan', 'Delhi'),
    ('110005', 'Karol Bagh', 'Delhi'),
    ('400001', 'Mumbai GPO', 'Maharashtra'),
    ('400002', 'Kalbadevi', 'Maharashtra'),
    ('400003', 'Mandvi', 'Maharashtra'),
    ('400004', 'Girgaon', 'Maharashtra'),
    ('400005', 'Colaba', 'Maharashtra')
) AS v(Pincode, City, State)
WHERE NOT EXISTS (
    SELECT 1
    FROM Locations l
    WHERE l.Pincode = v.Pincode
      AND l.City = v.City
);
GO

SELECT * FROM Locations
ORDER BY Pincode, City;
GO
```

## Run the application

```powershell
dotnet restore EmployeeManagement.slnx
dotnet build EmployeeManagement.slnx
dotnet run --project EmployeeManagement.Web\EmployeeManagement.Web.csproj
```

Open the displayed local URL and sign in with the configured administrator credentials; the Employee List is the default landing page after sign-in. Employee and Notifications routes redirect unauthenticated users to the login page. Logout is a POST protected by an anti-forgery token.

## Features

- Employee registration, edit, details, and delete with server-side validation and unique-email enforcement.
- Pincode-based city/locality lookup; State and Country are resolved from the selected database Location.
- Multiple previous-employment records with Job Description and date validation.
- JPG/JPEG/PNG photo uploads, maximum 2 MB, with generated names and signature checks.
- Employee listing with name/email search, department filtering, and pagination.
- Department and Location seed data, inserted without duplicating existing records.
- Cookie authentication for one configured administrator; no role-management system or database user table.
- Persistent administrator login lockout after 5 failed attempts for 15 minutes.

The lockout state is stored outside `wwwroot` at `App_Data/admin-login-lockout.json` by default and survives application restarts. Override it with `Admin__LockoutStoragePath` if the default directory is not on persistent storage. The configured path must remain outside the web root. This file-backed lockout is intended for a single application instance; multi-instance deployments need a shared atomic lockout store.

### Employee photo privacy

New employee photos are stored outside `wwwroot` at `App_Data/employee-photos` by default. Override with `EmployeePhotos__StoragePath`, ensuring the configured directory remains outside the web root and is writable by the application. Photos are served through the authorized `Employee/Photo/{id}` action. On startup, files in the legacy `wwwroot/uploads/employees` directory are moved to private storage; resolve any filename collision reported during startup rather than deleting either copy.

## Notifications

Employee events are dispatched through separate in-app and SMTP notification providers. In-app event records are stored in SQL Server and can be marked read. Email status/failure is recorded independently; notification delivery failure does not roll back an employee save. SMTP is optional and not configured by default.

Configure these environment variables to enable email:

- `Notifications__Smtp__Host`
- `Notifications__Smtp__Port` (default `587`)
- `Notifications__Smtp__EnableSsl` (default `true`)
- `Notifications__Smtp__UserName`
- `Notifications__Smtp__Password`
- `Notifications__Smtp__SenderEmail`

Keep SMTP credentials in a secret manager, not source control. Configure a password when SMTP authentication requires it. A `NotConfigured` or `Failed` status means email delivery was not successful.

## Known limitations and verification

- There is one environment-configured administrator account; there is no user registration, password reset, or database-backed account store.
- Login lockout is file-backed and single-instance; use a shared store if deploying multiple application instances.
- SMTP delivery requires deployment-specific configuration and must be tested against the actual mail server.
- Run `dotnet test EmployeeManagement.slnx` to execute the automated administrator lockout tests. Also run manual CRUD, authorization, location, upload, notification, and failure-path checks against a non-production database before deployment.
- `System.Security.Cryptography.Pkcs` is pinned to 9.0.23 to replace vulnerable transitive version 9.0.4 while keeping the same major version expected by the current dependency graph. This patched release is compatible with `net10.0`; it addresses [GHSA-2fmv-rv2c-59x7](https://github.com/advisories/GHSA-2fmv-rv2c-59x7) and [GHSA-846f-f764-76mx](https://github.com/advisories/GHSA-846f-f764-76mx).
