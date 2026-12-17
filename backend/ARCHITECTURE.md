# Backend architecture

The API is split into three projects, one per layer. Each layer only talks to the layer below it.

```
 HTTP request
     │
     ▼
┌──────────────────────────┐   XxxController: reads the request, checks the role policy,
│  TuitionCenter.API       │   calls ONE XxxBAL method and sends its result back.
│  (Controller layer)      │   No business rules, no database code.
└────────────┬─────────────┘
             ▼
┌──────────────────────────┐   XxxBAL: ALL validation, permissions ("is this teacher
│  TuitionCenter.BAL       │   assigned to this class?"), calculations and messages.
│  (Business layer)        │   Returns a ServiceResult (status code + JSON body). No SQL.
└────────────┬─────────────┘
             ▼
┌──────────────────────────┐   XxxDAL: ADO.NET (MySqlConnector) calls to stored
│  TuitionCenter.DAL       │   procedures. No inline SQL, no business rules.
│  (Data access layer)     │
└────────────┬─────────────┘
             ▼
   USP_Tuition_* stored procedures  →  MySQL 8 (tuition_* tables)
```

Project references follow the arrows: `API → BAL → DAL`. The API also references the DAL,
but only to register it at startup (`AddDataAccessLayer`), apply migrations and install the procedures.

## Naming

| Kind | Name | Example |
|---|---|---|
| Controller | `XxxController` | `StudentController` (route `api/students`) |
| Business class | `XxxBAL` | `StudentBAL` |
| Data access class | `XxxDAL` | `StudentDAL` |
| Request body | `XxxRequest` | `CreateStudentRequest` |
| Query result | `XxxResponse` | `StudentListResponse`, `PagedResponse<T>` |
| Stored procedure | `USP_Tuition_<Verb><Noun>` | `USP_Tuition_SearchActiveStudents` |
| Procedure parameter | `p_<Name>` | `p_ClassRoomId` |

Routes are fixed by each controller's `[Route("api/...")]` attribute, so a controller's class name
never changes a URL. Type names never change the JSON either: only property names do.

## Folder guide

### TuitionCenter.API

| Folder / file | What it holds |
|---|---|
| `Program.cs` | Startup: registers the layers, builds the HTTP pipeline, applies migrations, installs the stored procedures. |
| `Controllers/` | One `XxxController` per area. All inherit `ApiControllerBase`, which provides `UserId`, `Role` and `Respond(...)`. Every action has an XML comment naming its route and BAL method. |
| `Middleware/` | `ErrorHandlingMiddleware` (any crash → 500 JSON without exception details) and `AuditMiddleware` (records every write request through `AuditLogBAL`). |
| `Extensions/SecuritySetup.cs` | JWT authentication, role policies (`Admin`, `Teacher`, `Student`, `AdminOrTeacher`), rate limits and CORS. |
| `Infrastructure/` | Implementations of BAL interfaces that touch the outside world: `UploadFileStore` (`IUploadStorage`: saves and finds files in `App_Data/uploads`) and `PasswordResetNotifier` (`IPasswordResetNotifier`: SMTP email). They hold no rules; the upload checks (size, type, content signature, who may download) are in `UploadBAL`. |

### TuitionCenter.BAL

| Folder | What it holds |
|---|---|
| `BAL/` | One `XxxBAL` class per feature (`StudentBAL`, `FeeBAL`, `AttendanceBAL`, ...). Each public method's XML comment lists its validations and the DAL methods / procedures it uses. |
| `Models/Requests/` | Request bodies the API accepts (`CreateStudentRequest`, `PaymentRequest`, ...), grouped as Auth, People, Academic, Operations and Upload. Every name ends in `Request`. `UploadFileRequest` carries an uploaded file without depending on ASP.NET (`ApiControllerBase.ToUploadRequest` builds it). |
| `Models/Responses/` | BAL results that are not JSON bodies by themselves: `UploadedFileResponse` (a stored file) and `UploadDownloadResponse` (status + path for a download). |
| `Common/` | Shared helpers: `ServiceResult`/`ApiReply` (the response envelope), `Paging`, `CsvReport`, `CentreClock` (centre-local date and time). |
| `Interfaces/` | Abstractions the BAL needs but the API implements: `IPasswordResetNotifier` and `IUploadStorage`. |
| `DependencyInjection.cs` | `AddBusinessLayer()` registers every BAL class (scoped). |

### TuitionCenter.DAL

| Folder / file | What it holds |
|---|---|
| `DAL/` | One `XxxDAL` class per area. Each method calls one stored procedure (or several inside one transaction) and maps the rows. |
| `StoredProcedures/NN_Module.sql` | Every procedure, grouped by module (see the table below). Embedded in the DLL and dropped + re-created at each start-up by `StoredProcedureDeployer`. |
| `Common/DbHelper.cs` | ADO.NET helper: `QueryAsync`, `QuerySingleAsync`, `QueryPageAsync` (total + page), `ScalarAsync`, `ExecuteAsync`, `GetDataTableAsync`, and `InTransactionAsync` for multi-step writes. |
| `Common/Db.cs` | `Db.In` / `Db.Out` parameters, `Db.IdList` (CSV id lists for `FIND_IN_SET`), `Db.IsDuplicateKey`, and typed reader helpers (`r.Int("Id")`, `r.NullableStr(...)`, ...). |
| `Common/StoredProcedureDeployer.cs` | Installs the `.sql` files at start-up. |
| `Models/` | Response records filled from procedure result sets, plus filter records. Their property names become the JSON field names. |
| `Entities/` | The tables as C# classes. EF migrations are built from them, and the DAL uses them as row objects in two cases only: a single row the BAL checks or changes before writing it back (`GetStudentById`, `GetInvoiceById`, ...), and a new row the BAL fills in for an insert. They are never sent to the client as they are; everything returned to the client is an `XxxResponse` record or an anonymous object built in the BAL. They keep their table names (not `XxxResponse`) because renaming them would change the EF migration model. |
| `Data/` | EF Core: `TuitionDbContext` (mapping), `Migrations/` and `DatabaseSetup` (migrate + Development demo data). **Only used at start-up**; no request goes through EF. |
| `DependencyInjection.cs` | `AddDataAccessLayer(connectionString)` registers `DbHelper`, every DAL class and the migration-only DbContext. |

### Stored procedure files

| File | Module | DAL classes |
|---|---|---|
| `01_Auth.sql` | Sign-in, refresh tokens, password reset | `AuthDAL` |
| `02_People.sql` | Users, students, teachers, teacher assignments | `UserDAL`, `StudentDAL`, `TeacherDAL` |
| `03_Academics.sql` | Classes, subjects, timetable, exams, marks | `ClassDAL`, `SubjectDAL`, `TimetableDAL`, `ExamDAL` |
| `04_Fees.sql` | Fee structures, invoices, payments | `FeeDAL` |
| `05_Notifications.sql` | In-app notifications | `NotificationDAL` |
| `06_Communication.sql` | Enquiries, admissions, announcements | `EnquiryDAL`, `AnnouncementDAL` |
| `07_Attendance.sql` | Student and teacher attendance | `AttendanceDAL`, `TeacherAttendanceDAL` |
| `08_OnlineClasses.sql` | Online classes and joins | `OnlineClassDAL` |
| `09_Learning.sql` | Homework, submissions, study materials, upload access | `HomeworkDAL`, `StudyMaterialDAL` |
| `10_Reports.sql` | Report summary, CSV exports, audit log | `ReportDAL`, `AuditLogDAL` |

## How a request flows

Example: an admin records a fee payment, `POST /api/fees/payments`.

1. **`FeeController.RecordPayment`** — `[Authorize(Policy = "Admin")]` has already rejected anyone
   who is not an admin. The controller passes the body on: `Respond(await fees.RecordPayment(request, ct))`.
2. **`FeeBAL.RecordPayment`** — validates amount, month and method; checks the student is active
   (`StudentDAL.GetActiveStudentById`); loads the invoice (`FeeDAL.GetInvoiceById`), checks it belongs
   to the student and that the payment does not exceed the balance (`FeeDAL.SumPaidForInvoice`), and
   works out the new invoice status. Then it calls `FeeDAL.InsertPayment`.
3. **`FeeDAL.InsertPayment`** — in one transaction runs `USP_Tuition_UpdateInvoiceStatus` (guarded by
   the invoice's `Version`) and `USP_Tuition_InsertPayment`. If another payment changed the invoice first,
   it rolls back and returns false, and the BAL answers 409.
4. **`AuditMiddleware`** — after the response, `AuditLogBAL.RecordRequestAsync` writes an audit row
   through `USP_Tuition_InsertAuditLog`.

## Conventions

- **Response envelope.** Every endpoint returns `{ success, message, data, errors }`.
  Build it with `ApiReply.Create(status, message, data)` or `ApiReply.Fail(status, message)`;
  never by hand in a controller.
- **Errors are results, not exceptions.** A BAL method returns `ApiReply.Fail(404, "Student not found")`
  for expected problems. Exceptions are only for real failures; the error middleware logs them and
  returns a generic 500 without database details.
- **Validation lives in the BAL.** Controllers do not validate; DAL classes and procedures do not
  enforce business rules (only keys and unique indexes).
- **Multi-step writes are transactions.** Use `db.InTransactionAsync(async tx => { ...; return true; }, ct)`;
  return false to roll back. Notifications sent with a change go in the same transaction.
- **Expected races.** Unique indexes catch double submits; catch them with
  `catch (MySqlException ex) when (Db.IsDuplicateKey(ex))` and return false, and let the BAL answer 409.
  Invoices use optimistic concurrency: `WHERE Version = p_Version`, then check `ROW_COUNT()`.
- **Procedure patterns.** New ids come back in an `OUT p_NewId`; changed-row counts as
  `SELECT ROW_COUNT() AS Affected`; paged lists return two result sets (`Total`, then the page);
  id lists are passed as CSV and matched with `FIND_IN_SET`; `SUM` of no rows is mapped to 0.
- **Who is calling.** Controllers pass `UserId` and `Role` into the BAL, which does the ownership
  checks (a teacher only touches classes they are assigned to; a student only their own records).
- **Documentation.** Every public method in the BAL, DAL, controllers and helpers has an XML comment with `<summary>`, a `<param>` per parameter and `<returns>`. BAL comments list the validations and the DAL methods / procedures used; DAL comments name the procedure.
- **Layout.** `backend/.editorconfig` sets the code style: 4-space indent, LF line endings, Allman braces, one parameter / argument / initializer member per line when a line would pass 140 characters. Run `dotnet format whitespace TuitionCenter.sln --exclude TuitionCenter.DAL/Data/Migrations` before committing.
- **Dates.** "Today" for attendance means the centre's local date: use `CentreClock.Today`,
  not `DateTime.Today`. Times are stored in UTC.

## Adding a feature

Say you want parents' meeting slots.

1. **Database**
   - Add the entity in `DAL/Entities/` and a `DbSet` + mapping in `TuitionDbContext`, then create a
     migration from the `backend` folder:
     `dotnet ef migrations add AddMeetingSlots --project TuitionCenter.DAL --startup-project TuitionCenter.API --output-dir Data/Migrations`
   - Add the procedures (`USP_Tuition_ListMeetingSlots`, `USP_Tuition_InsertMeetingSlot`, ...) to a
     new `StoredProcedures/11_Meetings.sql`, using the `DELIMITER $$` / `DROP PROCEDURE IF EXISTS` layout
     of the other files. They are installed at the next start-up.
2. **DAL**
   - Add `MeetingSlotDAL` in `DAL/` with one method per procedure, any `XxxResponse` records in
     `Models/`, and register it in `DAL/DependencyInjection.cs`.
3. **BAL**
   - Add `XxxRequest` records to `Models/Requests/`.
   - Add `MeetingSlotBAL` in `BAL/` with the validations and rules, documenting each public method.
   - Register it in `BAL/DependencyInjection.cs`.
4. **API**
   - Add `MeetingSlotController : ApiControllerBase` with a `[Route]`, an `[Authorize]` policy, and
     one-line actions that call the BAL and `Respond(...)`.

## Useful commands

Run these from the `backend` folder.

```powershell
dotnet build TuitionCenter.sln
dotnet run --project TuitionCenter.API                  # API on http://localhost:5080, Swagger at /swagger
dotnet run --project TuitionCenter.API -- --inspect-db  # list the database tables and exit
.\scripts\smoke-portals.ps1                             # sign-in, portal and report checks against a running API
```
