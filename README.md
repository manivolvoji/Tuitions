# BrightPath Tuition Centre

Angular + ASP.NET Core 8 + MySQL application for a Nursery to Class 10 tuition centre. The current workspace has working student, teacher, and admin routes with the workflows listed below. It is an actively developed prototype and does not yet meet every item in the supplied production system specification.

## Stack and layout

- `frontend`: Angular standalone app with guarded role routes, an auth interceptor, reactive HTTP flows, and responsive portal UI.
- `backend`: three layers, each its own project. A request flows XxxController → XxxBAL → XxxDAL → stored procedure → MySQL. See [backend/ARCHITECTURE.md](backend/ARCHITECTURE.md) for the folder guide, conventions and how to add a feature.
  - `TuitionCenter.API` (Controller layer): thin controllers, middleware (errors, audit log), JWT auth, rate limits, file uploads, Swagger in Development.
  - `TuitionCenter.BAL` (Business layer): one `XxxBAL` class per feature holding all validation and business rules, the `XxxRequest` models, and the response envelope.
  - `TuitionCenter.DAL` (Data access layer): `XxxDAL` classes that call `USP_Tuition_*` stored procedures through ADO.NET (MySqlConnector), the procedure scripts, `XxxResponse` models, and EF Core used only for migrations and demo seed data.

## Available workflows

- Admin, teacher, and student sign-in; student sign-in accepts their admission number or email.
- Student and teacher account CRUD; student profile, subjects, timetable, attendance, assignments, results, and fee history.
- Teacher class rosters, attendance, timetable, homework creation, submissions, evaluation, and examination marks.
- Admin classes, subjects, teacher assignments, exams, fees, payments, timetable, admission enquiries, announcements, and CSV reports.
- Student attendance: admins and assigned teachers (class-level or subject assignments) mark a whole class register at once (Present, Late, Absent, Leave, with "mark all present"), and see a monthly class summary that flags students below 75%. Teachers can record or change only the last 7 days; admins can correct any date. Attendance is never recorded for future dates or before a student's admission date. Students see their own record by month with a low-attendance warning and are notified of absence or leave.
- Teacher attendance: teachers check in and out each day (check-ins after `Centre:TeacherLateAfter`, default 09:15, are marked late) and see their monthly summary. Admins see a daily teacher register with check-in/out times, set Present, Late, Half day, Absent or Leave with remarks (leave can be planned up to 90 days ahead), and view a monthly summary with hours worked. Days follow the centre's time zone, `Centre:TimeZone` (default Asia/Kolkata).
- Online classes: admins and assigned teachers schedule live classes (Google Meet, Zoom, Teams, Jitsi or any https link) for a class and subject, with clash checks, rescheduling, cancellation and recording links. Students in that class are notified, can join from 15 minutes before the start (the link and passcode are only released on join), and teachers see who joined.
- JWT access tokens, refresh rotation/revocation, password reset/change, role policies, server-side class ownership checks, rate limiting, notification inbox, and private attachment storage.
- PDF, DOC/DOCX, PNG and JPG attachments are limited to 10 MB and checked by extension, MIME type and file signature. Students upload answers through their own assignment submission route; downloads check the related class or submission.

## Local setup

Requirements: .NET 8 SDK, Node.js 20.11+, npm, and MySQL 8.

1. Create a local MySQL database and set the `ConnectionStrings__Tuition` and `Jwt__Key` environment variables. `.env.example` is a reference file; ASP.NET does not load it automatically. Use `dotnet user-secrets` or your shell's environment variable commands. Keep production secrets out of source control.
2. Start the API:

   ```powershell
   cd backend
   dotnet restore TuitionCenter.sln
   dotnet run --project TuitionCenter.API --urls http://localhost:5080
   ```

   Startup applies EF migrations, installs the stored procedures, and (in Development) creates sample data when needed. Swagger is at `http://localhost:5080/swagger`.
3. Start Angular in another terminal:

   ```powershell
   cd frontend
   npm ci
   npm start
   ```

   Open `http://localhost:4200`.

To run the role and portal smoke checks against the local API:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File backend/scripts/smoke-portals.ps1
```

## Development accounts

| Role | Login | Password |
| --- | --- | --- |
| Admin | `admin@brightpath.local` | `BrightPath!2026` |
| Teacher | `teacher@brightpath.local` | `TeachBright!26` |
| Teacher | `teacher2@brightpath.local` | `TeachBright!26` |
| Teacher | `teacher3@brightpath.local` | `TeachBright!26` |
| Sample student | `STD2026011` or `student11@brightpath.local` | `StudentBright!26` |

Development seed accounts must never be used in a deployed environment. The API only seeds them when `ASPNETCORE_ENVIRONMENT=Development`.

## Known requirements still open

This is not production complete. The supplied prompt asks for 30 normalized entities; the current schema still combines or omits parent accounts, teacher profiles, sections, academic years, student enrollments, assignment-attachment records, and student-fee invoice records. Admission approval creates a student and admission record, but admission document upload and enrollment history remain open. The UI is still concentrated in one component and does not yet have the requested feature-module/lazy-loaded page structure or complete public About/Courses/Faculty/Facilities pages. Student profile photos, admin settings, parent accounts, online payment configuration, PDF/Excel exports, a production deployment guide, and automated coverage of the 12 requested end-to-end workflows remain to be completed. Write requests now log actor, route, method, status, and UTC time without request payloads. SMTP password recovery requires deployment email settings. External payment gateway credentials are not configured.

The current Angular production build and four-project .NET solution have been verified. Run the app-specific checks after changing code; the repository does not yet contain the requested automated integration test suite.
