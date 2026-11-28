# BrightPath Tuition Centre

Angular + ASP.NET Core 8 + MySQL application for a Nursery to Class 10 tuition centre. The current workspace has working student, teacher, and admin routes with the workflows listed below. It is an actively developed prototype and does not yet meet every item in the supplied production system specification.

## Stack and layout

- `frontend`: Angular standalone app with guarded role routes, an auth interceptor, reactive HTTP flows, and responsive portal UI.
- `backend/TuitionCenter.API`: .NET 8 controllers, JWT auth, Swagger in Development.
- `backend/TuitionCenter.Application`: DTOs, services (BAL), and repository abstractions.
- `backend/TuitionCenter.Domain`: entities.
- `backend/TuitionCenter.Infrastructure`: EF Core MySQL context, migrations, EF repository (DAL), and email notifier.

## Available workflows

- Admin, teacher, and student sign-in; student sign-in accepts their admission number or email.
- Student and teacher account CRUD; student profile, subjects, timetable, attendance, assignments, results, and fee history.
- Teacher class rosters, attendance, timetable, homework creation, submissions, evaluation, and examination marks.
- Admin classes, subjects, teacher assignments, exams, fees, payments, timetable, admission enquiries, announcements, and CSV reports.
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

   Development startup applies EF migrations and creates sample data when needed. Swagger is at `http://localhost:5080/swagger`.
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
