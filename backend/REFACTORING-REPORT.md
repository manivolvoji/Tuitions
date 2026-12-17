# Refactoring report: Controller → BAL → DAL with stored procedures

Date: 2026-12-10, updated 2026-12-11. Branch: `Production` (uncommitted). Baseline for every comparison: commit `5f6e8379`.

## 1. Summary

| | Before (`5f6e8379`) | After |
|---|---|---|
| Request path | Controller → `XxxService` (BAL) → `IXxxRepository` (EF Core LINQ) + `IUnitOfWork.SaveChanges` | `XxxController` → `XxxBAL` → `XxxDAL` → `USP_Tuition_*` stored procedure |
| Database access | EF Core queries and change tracking | ADO.NET (MySqlConnector: `MySqlConnection`, `MySqlCommand`, `MySqlDataReader`, `MySqlParameter`, `MySqlDataAdapter`) calling stored procedures only; no inline SQL |
| Stored procedures | none | 145, in `TuitionCenter.DAL/StoredProcedures/01_Auth.sql` … `10_Reports.sql`, installed at start-up |
| Validation | in the services | in the `XxxBAL` classes only |
| EF Core | every request | start-up only: migrations and Development seed data |
| Tables | — | unchanged (no migration added, no column changed) |
| Routes, JSON, auth, JWT, middleware, logging | — | unchanged |

Removed: `TuitionCenter.BAL/Services/*` (21 services), `TuitionCenter.DAL/Repositories/*` (20 repositories + 20 interfaces), `UnitOfWork.cs`.

## 2. Folder structure

```
backend/
├─ TuitionCenter.API/
│  ├─ Controllers/        25 XxxController classes (+ ApiControllerBase); every action XML-documented
│  ├─ Middleware/         ErrorHandlingMiddleware, AuditMiddleware (→ AuditLogBAL)
│  ├─ Extensions/         JWT, role policies, rate limits, CORS (unchanged)
│  └─ Infrastructure/     UploadFileStore (IUploadStorage: files on disk), PasswordResetNotifier (SMTP)
├─ TuitionCenter.BAL/
│  ├─ BAL/                21 XxxBAL classes: all validation and business rules
│  ├─ Models/Requests/    XxxRequest records (Auth, People, Academic, Operations, Upload)
│  ├─ Models/Responses/   UploadedFileResponse, UploadDownloadResponse
│  ├─ Common/             ServiceResult/ApiReply, Paging, CsvReport, CentreClock
│  └─ Interfaces/         IPasswordResetNotifier, IUploadStorage (implemented in the API)
└─ TuitionCenter.DAL/
   ├─ DAL/                19 XxxDAL classes (ADO.NET → stored procedures)
   ├─ StoredProcedures/   01_Auth.sql … 10_Reports.sql (embedded, deployed at start-up)
   ├─ Common/             DbHelper, Db (parameters + reader helpers), StoredProcedureDeployer
   ├─ Models/             XxxResponse records + filter records
   ├─ Entities/           table classes (row objects; also used by EF migrations)
   └─ Data/               EF DbContext, Migrations, DatabaseSetup (start-up only)
```

See `ARCHITECTURE.md` for conventions and how to add a feature.

## 3. Modules

Execution flow is the same for every endpoint: the controller's `[Authorize]` policy checks the role →
the action passes `UserId`, `Role` and the input to one BAL method → the BAL validates, checks ownership
and computes → the DAL runs the procedure(s), in one transaction when there are several writes → the BAL
returns `ApiReply.Create/Fail` → `Respond(...)` writes `{ success, message, data, errors }` →
`AuditMiddleware` records write requests (`USP_Tuition_InsertAuditLog`).

| Module | Before (service → repositories) | After: Controller → BAL → DAL | Request models | Response models | Procedures |
|---|---|---|---|---|---|
| Auth | AuthService → User, AuthToken repos | AuthController → AuthBAL → AuthDAL | LoginRequest, RefreshTokenRequest, LogoutRequest, ForgotPasswordRequest, ResetPasswordRequest, ChangePasswordRequest | (entities: AppUser, RefreshToken, PasswordResetToken) | 01_Auth.sql |
| Students | StudentService → Student, User, Class repos | StudentController → StudentBAL → StudentDAL, UserDAL, ClassDAL | CreateStudentRequest, UpdateStudentRequest | StudentListResponse, StudentDetailsResponse | 02_People.sql |
| Teachers | TeacherService → User, TeacherAssignment repos | TeacherController → TeacherBAL → TeacherDAL, UserDAL | TeacherRequest, TeacherUpdateRequest, TeacherAssignmentRequest | TeacherListResponse, TeacherAssignmentResponse | 02_People.sql |
| Classes | ClassService | ClassController → ClassBAL → ClassDAL, TeacherDAL | ClassRequest | ClassListResponse, ClassSummaryResponse, IdNameResponse | 03_Academics.sql |
| Subjects | SubjectService | SubjectController → SubjectBAL → SubjectDAL | SubjectRequest | IdNameResponse | 03_Academics.sql |
| Timetable | TimetableService | TimetableController → TimetableBAL → TimetableDAL | TimetableRequest | TimetableResponse, StudentTimetableResponse, TeacherTimetableResponse | 03_Academics.sql |
| Exams / results | ExamService | ExamController, ResultController → ExamBAL → ExamDAL | ExamRequest, ExamSubjectRequest, MarkRequest | ExamResponse, ExamPaperResponse, StudentResultResponse | 03_Academics.sql |
| Fees | FeeService | FeeController, StudentFeeController → FeeBAL, StudentPortalBAL → FeeDAL | FeeStructureRequest, InvoiceGenerationRequest, PaymentRequest | FeeStructureResponse, InvoiceResponse, PaymentResponse, … | 04_Fees.sql |
| Notifications | NotificationService | NotificationController → NotificationBAL → NotificationDAL | — | NotificationResponse | 05_Notifications.sql |
| Enquiries / admissions | EnquiryService | EnquiryController, AdmissionController → EnquiryBAL → EnquiryDAL | EnquiryRequest, ApproveAdmissionRequest | EnquiryResponse, AdmissionResponse | 06_Communication.sql |
| Announcements | AnnouncementService | AnnouncementController → AnnouncementBAL → AnnouncementDAL | AnnouncementRequest | AnnouncementResponse | 06_Communication.sql |
| Student attendance | AttendanceService | AttendanceController → AttendanceBAL → AttendanceDAL | AttendanceRequest, AttendanceRegisterRequest | AttendanceMarkResponse, AttendanceDayResponse | 07_Attendance.sql |
| Teacher attendance | TeacherAttendanceService | TeacherAttendanceController → TeacherAttendanceBAL → TeacherAttendanceDAL | TeacherAttendanceMarkRequest | (entity TeacherAttendance) | 07_Attendance.sql |
| Online classes | OnlineClassService | OnlineClassController → OnlineClassBAL → OnlineClassDAL | OnlineClassRequest | OnlineClassResponse, OnlineClassSlotResponse | 08_OnlineClasses.sql |
| Study materials | StudyMaterialService | StudyMaterialController → StudyMaterialBAL → StudyMaterialDAL | StudyMaterialRequest | StudyMaterialResponse | 09_Learning.sql |
| Student portal | StudentPortalService → 7 repos | StudentPortalController → StudentPortalBAL → StudentDAL, ClassDAL, TimetableDAL, HomeworkDAL, ExamDAL, FeeDAL | StudentProfileUpdateRequest, HomeworkSubmissionRequest | StudentProfileResponse, StudentHomeworkResponse, … | 02, 03, 04, 09 |
| Teacher portal | TeacherPortalService → 6 repos | TeacherPortalController → TeacherPortalBAL → StudentDAL, TeacherDAL, TimetableDAL, AttendanceDAL, HomeworkDAL, NotificationDAL | HomeworkRequest, HomeworkEvaluationRequest | TeacherHomeworkResponse, SubmissionResponse, … | 02, 03, 07, 09 |
| Uploads | UploadAccessService → FileAccess repo; file checks in the API (`SafeUploadStore`) | UploadController → UploadBAL → StudentDAL, StudyMaterialDAL (+ IUploadStorage for the disk) | UploadFileRequest (built from the multipart file) | UploadedFileResponse, UploadDownloadResponse | 09_Learning.sql |
| Dashboard | DashboardService | DashboardController → DashboardBAL → Student/Teacher/Class/Fee/AttendanceDAL | — | — | 02, 03, 04, 07 |
| Reports | ReportService → Report repo | ReportController → ReportBAL → ReportDAL | — | ClassEnrollmentResponse, *ReportResponse | 10_Reports.sql |
| Audit log | AuditLogService → AuditLog repo | AuditLogController + AuditMiddleware → AuditLogBAL → AuditLogDAL | — | AuditLogResponse | 10_Reports.sql |

**Missing procedures:** none. No stored procedures existed before; all 145 needed were written and every one
is reached from an endpoint (the audit insert from the middleware).

## 4. Behaviour changes (intended, for review)

1. **Two payments against one invoice at the same moment.** Before: the losing request failed with a
   500 (EF concurrency exception). Now: 409 "This invoice was just updated by another payment. Reload it and
   try again." Tested with 4 parallel payments: exactly one 201, three 409, invoice Paid with the right total.
2. **Two admins recording the same new teacher-attendance day at the same moment.** Before: 500. Now: 409
   "This day was just recorded by someone else. Reload and try again." (Not reproduced in a test.)
3. **Swagger grouping** follows controller names, so Swagger now shows singular groups (`Student`, not
   `Students`). Routes are unchanged.

Everything else was compared response-by-response with the baseline (section 6).

## 5. Validations per BAL method

Taken from each method's XML comment. Methods marked "—" are reads with no input rules beyond role and
ownership checks.

#### AnnouncementBAL

| Method | What it does | Validations / rules |
|---|---|---|
| `List` | Lists current (not expired) announcements the user may see: all for admins; centre-wide plus their own class for students; centre-wide plus their assigned classes for teachers. | — |
| `Publish` | Publishes an announcement and notifies its audience: the class's students and teachers, or every active student and teacher when it is centre-wide. | title 1-160 characters; message 1-5000 characters; expiry not in the past; an optional class must be active; a teacher must pick a class they are assigned to (403). |

#### AttendanceBAL

| Method | What it does | Validations / rules |
|---|---|---|
| `DateRule` | Returns why this role may not record attendance for the date, or null if it may. | no future dates; teachers only within the last `CentreClock.TeacherEditWindowDays` days. |
| `Classes` | Classes this user can take attendance for: all active classes for admins, assigned classes for teachers. | — |
| `Register` | The register for one class and day: every active student admitted by that day and their saved status. | the class must be active (404); a teacher must be assigned to it (403). |
| `SaveRegister` | Saves a whole register in one transaction. Unchanged rows are skipped. A student newly marked Absent or Leave gets a notification. | class access (404 / 403); the date rule; 1-500 entries; each status valid; each student once; every student active in the class; no date before a student's admission date. |
| `Mark` | Marks one student for one day (older single-row endpoint, same rules as the register). | status valid; the date rule; the student must be active (404) and admitted by that date; a teacher must be assigned to the student's class (403). |
| `MonthlySummary` | Per-student totals and percentage for one month; students below the low-attendance threshold are flagged. | class access (404 / 403); month in yyyy-MM form (default this month). |
| `ForStudent` | The signed-in student's own attendance (last 120 days, or one month) with totals. | the account must have a student record (404); an optional month in yyyy-MM form. |

#### AuditLogBAL

| Method | What it does | Validations / rules |
|---|---|---|
| `List` | One page of audit events (default 50, at most 200), newest first. | the action filter is trimmed and upper-cased (an HTTP method). |
| `RecordRequestAsync` | Saves one audit event for an HTTP write request. Paths are cut to 255 characters and ids to 100. | — |

#### AuthBAL

| Method | What it does | Validations / rules |
|---|---|---|
| `Login` | Signs a user in with an e-mail (or, for students, an admission number) and a password. 200 with an access token, a refresh token and the user's id, e-mail, name and role; 400 when a field is missing; 401 when the details are wrong or the account is inactive. | — |
| `Refresh` | Exchanges a valid refresh token for a new access token and a new refresh token. 200 with new tokens; 401 when the token is unknown, expired, already used (which also revokes the whole sign-in), or the account is no longer active. | — |
| `Logout` | Signs out on this device by revoking the given refresh token. | — |
| `ForgotPassword` | Creates a password reset link (valid 30 minutes) and e-mails it. The answer is the same whether or not the account exists, so the endpoint cannot be used to discover accounts. | — |
| `ResetPassword` | Sets a new password using a reset link token, then signs the user out everywhere. | — |
| `ChangePassword` | Changes the signed-in user's password after checking the current one, then signs out every other session. | — |

#### ClassBAL

| Method | What it does | Validations / rules |
|---|---|---|
| `List` | Lists active classes with their student counts. Public: the website enquiry form uses it. | — |
| `Create` | Creates a class. Validations (see `Validate`): name, section and year required; capacity 1-500; an optional class teacher must be an active teacher; the name + section + year must be unique (409). | — |
| `Update` | Edits an active class. | the class must be active (404), then the same rules as `Create`. |
| `Deactivate` | Deactivates a class. | the class must be active (404); no active student may be enrolled in it (409). |
| `ListSubjects` | Lists the active subjects taught in a class. | the class must be active (404). |
| `AddSubject` | Adds a subject to a class by name, creating the subject first when no subject has that name. | name 1-100 characters; the class must be active (404); the subject must not already be in the class (409). |

#### DashboardBAL

| Method | What it does | Validations / rules |
|---|---|---|
| `Get` | Admin: active students, teachers and classes and the last 30 days' collection. Student: attendance percentage and record count, and fees paid (404 without a student record). Teacher: number of assigned classes and of active students in them. | — |

#### EnquiryBAL

| Method | What it does | Validations / rules |
|---|---|---|
| `Create` | Saves a website enquiry. Public: called without signing in. | parent name 1-120 characters; phone 1-40 characters; an optional e-mail must contain '@' and be up to 255 characters; an optional class must be active. |
| `List` |  | — |
| `SetStatus` | Moves an enquiry to Contacted, Rejected or Closed (approval has its own action). | status must be one of those three; the enquiry must exist (404) and not be Approved (409). |
| `Approve` | Approves an enquiry: creates the student's account (with a random temporary password shown once to the admin), the student record and the admission record, all in one transaction. | the enquiry must exist (404) and not already be approved (409); first and last name 1-100 characters; e-mail with '@' up to 255 characters; the class must be active; the e-mail must be unused (409). |
| `Admissions` |  | — |

#### ExamBAL

| Method | What it does | Validations / rules |
|---|---|---|
| `List` | Lists exams by role: a student sees their class's published exams, a teacher sees their classes' exams, an admin sees all. | a student must have a student record (404). |
| `Create` | Creates an exam and notifies every active student in the class. | name 1-120 characters; the class must be active. |
| `AddSubject` | Adds a subject paper to an exam. | the exam must exist (404) and be unpublished (409); maximum marks 1-10000; the subject must be taught in the exam's class; the subject must not already be in the exam (409). |
| `Publish` | Publishes an exam so students can see its results. | the exam must exist (404) and have at least one paper (409). |
| `RecordMark` | Saves (or overwrites) a student's marks for one exam paper. | marks not negative; the paper must exist (404); marks not above the paper's maximum; the student must be active and in the exam's class; a teacher may only mark subjects they teach in that class (403). |

#### FeeBAL

| Method | What it does | Validations / rules |
|---|---|---|
| `ListStructures` | Lists active fee structures. | — |
| `CreateStructure` | Creates a fee for a class and notifies the class's active students. Validations (see `ValidateStructure`): name 1-100 characters; amount above 0 and up to 10,000,000; frequency Monthly, Term, Annual or One-time; the class must be active. | — |
| `UpdateStructure` | Edits an active fee structure. | the fee must be active (404), then the same rules as `CreateStructure`. |
| `DeactivateStructure` | Deactivates a fee structure. | the fee must be active (404). |
| `GenerateInvoices` | Raises an invoice for every active student in the fee's class who has none yet for the billing period. | the fee must be active (404); the period must match the fee's frequency (YYYY-MM monthly, YYYY-T1..T4 term, YYYY annual / one-time); at least one student must still need an invoice (409). Due date: the request's, else the fee's, else 7 days from today. |
| `ListInvoices` | Lists invoices with the amount paid and the balance left. | — |
| `PaymentHistory` | Lists payments, newest first, with their total. | — |
| `RecordPayment` | Records money received, optionally against an invoice. | amount above 0 and up to 1,000,000; month 1-40 characters; method Cash, Bank transfer, UPI, Online Payment or Card; the student must be active (404). With an invoice: it must exist (404), belong to the student, and the amount may not exceed its remaining balance. The invoice becomes Paid or Partial. If another payment changes the invoice at the same moment, nothing is saved and 409 is returned. |

#### NotificationBAL

| Method | What it does | Validations / rules |
|---|---|---|
| `List` | Lists the user's notifications, newest first, with the unread count. | — |
| `MarkRead` | Marks one notification read (an already-read one keeps its first read time). | the notification must belong to the user (404). |
| `MarkAllRead` | Marks all of the user's unread notifications read. | — |

#### OnlineClassBAL

| Method | What it does | Validations / rules |
|---|---|---|
| `List` | One page of upcoming (default) or past classes for the signed-in user. Students see their class's classes without meeting links (they get those through Join); teachers see classes they host or teach. | a student must have an active student record (404). |
| `Create` | Schedules a class and notifies the class's students. | see `Validate`. |
| `Update` | Edits a class. When the start time or class changes, the class's students are told. | the class must exist (404) and the caller must be its host or an admin (403); it must not be cancelled; then `Validate`. |
| `Cancel` | Cancels a class and tells the class's students. Cancelling twice is harmless. | the class must exist (404), the caller must be its host or an admin (403), and it must not have finished. |
| `Join` | A student joins a live class: attendance is recorded once and the meeting details are returned. | active student record (404); the class must belong to the student's class (404); it must be Live (not cancelled, not more than 15 minutes early, not ended). A repeated join is ignored. |
| `Attendees` | The class roster with who joined and when. | the class must exist (404) and the caller must be its host or an admin (403). |

#### ReportBAL

| Method | What it does | Validations / rules |
|---|---|---|
| `Summary` | Active students and classes, this calendar month's collections, and enrolment per class. | — |
| `StudentRoster` |  | — |
| `FeePayments` |  | — |
| `TeacherRoster` |  | — |
| `AttendanceReport` |  | — |
| `ExaminationReport` |  | — |
| `ClassPerformanceReport` | class-performance.csv: per active class, how many students have published marks and their average percentage (a student's percentage = total marks / total maximum marks across their papers). | — |

#### StudentBAL

| Method | What it does | Validations / rules |
|---|---|---|
| `List` | Lists active students one page at a time. | — |
| `Create` | Admits a student: creates the login account and the student record in one transaction. | first and last name required; e-mail required and must contain '@'; password 10-128 characters; the e-mail must not already be registered (409); the class must be active. |
| `Get` | Returns one student's full details (any status). | — |
| `Update` | Edits an active student's account and student details. | the student must be active (404); first and last name required; e-mail required with '@'; the e-mail must not belong to another account (409); the class must be active. |
| `Deactivate` | Deactivates a student: the record becomes Inactive and the account can no longer sign in. | the student must be active (404). |

#### StudentPortalBAL

| Method | What it does | Validations / rules |
|---|---|---|
| `Profile` |  | — |
| `UpdateProfile` | Students may change their contact and parent details, not their name or class. Values are trimmed. | the account must have a student record (404). |
| `Subjects` |  | — |
| `Timetable` |  | — |
| `HomeworkList` | The class's homework with this student's submission and a Submitted / Overdue / Pending status. | — |
| `SubmitHomework` | Submits (or re-submits) an answer. | student record (404); the homework must belong to the student's class (404); not already evaluated (409); an answer or an attachment is required (400). |
| `ValidateHomeworkForSubmission` | Checks a homework can still be submitted, before an attachment is uploaded for it. | active student record (404); homework of the student's class (404); not evaluated (409). |
| `SubmitHomeworkAttachment` | Uploads a file and submits it as the answer. The homework is checked first (see `ValidateHomeworkForSubmission`) so no orphan file is stored; then the file is checked and stored (see `UploadBAL.Store`, 400 with the reason); then it is submitted with the file's link as the attachment and its original name as the remarks (see `SubmitHomework`). | — |
| `Results` | Marks from published exams with percentage and grade. | — |
| `Fees` | Fee summary. With invoices, the amount due and pending come from the invoices; without any, they fall back to the class's fee structures minus everything paid. | — |

#### StudyMaterialBAL

| Method | What it does | Validations / rules |
|---|---|---|
| `List` | One page of active material visible to the user, newest first, optionally for one class and/or subject. | a student must have an active student record (404). |
| `Create` | Publishes material for a class + subject. | title (up to 160), description (up to 4000), a supported type and a resource link (up to 1000) are required; the link must be http(s); class and subject active; the subject taught in the class; a teacher must be assigned to the class + subject (403). |
| `Deactivate` | Hides material. | it must be active (404); a teacher may remove only material they uploaded for a subject they still teach (403). |

#### SubjectBAL

| Method | What it does | Validations / rules |
|---|---|---|
| `List` | Lists active subjects by name. | — |
| `Create` | Creates a subject. | name 1-100 characters; no other active subject may have the same name (409). |
| `Update` | Renames an active subject. | the subject must be active (404); name 1-100 characters; the name must be unique among active subjects (409). |
| `Deactivate` | Deactivates a subject. | the subject must be active (404); no class or teacher assignment may still use it (409). |

#### TeacherAttendanceBAL

| Method | What it does | Validations / rules |
|---|---|---|
| `Today` | Today's record for the check-in card, and whether the teacher can check in or out now. | — |
| `CheckIn` | Checks the teacher in for today; Present, or Late after the cut-off time. | the teacher must be active (403); not already checked in today (409); not marked Leave or Absent today. A second check-in at the same moment is rejected by the unique (teacher, date) index (409). |
| `CheckOut` | Checks the teacher out for today. | must have checked in today (400); not already checked out (409). |
| `Mine` | The teacher's own records for a month (default: this month) with a summary. | month in yyyy-MM form. |
| `Register` | Admin register: every active teacher and their record for the day (default today). | — |
| `Mark` | Admin sets a teacher's status for a day (insert or update). | status valid; only Leave for a future date, and at most 90 days ahead; remarks up to 300 characters; the teacher must be active (404). |
| `MonthlySummary` | Admin monthly summary for every active teacher. | month in yyyy-MM form. |

#### TeacherBAL

| Method | What it does | Validations / rules |
|---|---|---|
| `List` | Lists every teacher, active or not. | — |
| `Create` | Creates a teacher account. | first and last name required; e-mail required with '@'; password 10-128 characters; the e-mail must not already be registered (409). |
| `Update` | Edits a teacher's profile. | the teacher must exist (404); first and last name required; e-mail required with '@'; the e-mail must not belong to another account (409). |
| `SetActive` | Activates or deactivates a teacher account. | the teacher must exist (404). |
| `GetAssignments` | Lists a teacher's class + subject assignments. | the teacher must exist (404). |
| `AddAssignment` | Assigns a teacher to a class + subject. | the teacher must be active (404); the class must be active; a subject is required and must be active; the subject must already be taught in that class; the same assignment must not exist (409). |
| `RemoveAssignment` | Removes one of a teacher's assignments. | the assignment must exist for this teacher (404). |

#### TeacherPortalBAL

| Method | What it does | Validations / rules |
|---|---|---|
| `Classes` |  | — |
| `AllStudents` |  | — |
| `Students` | A class's active students by last name. | the teacher must be assigned to the class (403). |
| `Timetable` |  | — |
| `AttendanceRoster` | A class's students with any attendance already saved for the day. | the teacher must be assigned to the class (403). |
| `HomeworkList` |  | — |
| `CreateHomework` | Sets homework for a class + subject the teacher teaches and notifies the class's active students. | title (up to 160) and instructions required; due date today (UTC) or later; the teacher must be assigned to the class + subject (403). |
| `Submissions` | A homework's submissions. | the homework must exist (404); the teacher must teach its class + subject (403). |
| `Evaluate` | Gives marks and feedback. The submission becomes Evaluated and can no longer be resubmitted. | the submission must exist (404); the teacher must teach the homework's class + subject (403); marks 0-100 (400). |

#### TimetableBAL

| Method | What it does | Validations / rules |
|---|---|---|
| `List` | Lists timetable periods, all or one class's. | — |
| `Create` | Adds a period. | day 0-6, start before end, period number 1 or more; class and subject active; the teacher must be assigned to that class + subject; neither the class nor the teacher may already have an overlapping period that day (409). |
| `Delete` | Removes a period. | the period must exist (404). |

#### UploadBAL

| Method | What it does | Validations / rules |
|---|---|---|
| `Upload` | Accepts and stores a file (admins and teachers; the controller's policy checks the role). | see `Store`. |
| `Download` | Decides whether a stored file may be downloaded. Rules, in order: the name must look like a stored name (404); the user must be allowed to read it, see `CanReadAsync` (403); the file must exist (404). | — |
| `CanReadAsync` | True when the user may download the file. | admins always; students need an active student record and the file linked from their class's active material or homework, or from their own submission; teachers need it linked from material, homework or a submission for a class + subject they teach. |
| `FileUrl` |  | — |

## 6. Endpoint → BAL → DAL → stored procedure

Generated from the code: 106 endpoints (the first version of this report missed `POST /api/student/homework/{id}/attachment`).

#### AdmissionController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `GET /api/admissions` | `EnquiryBAL.Admissions` | `EnquiryDAL.ListAdmissions` | `USP_Tuition_ListAdmissions` |

#### AnnouncementController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `GET /api/announcements` | `AnnouncementBAL.List` | `AnnouncementDAL.ListCurrentAnnouncementsForClass`<br>`StudentDAL.GetStudentByUserId`<br>`AnnouncementDAL.ListCurrentAnnouncementsForTeacher`<br>`AnnouncementDAL.ListCurrentAnnouncements` | `USP_Tuition_ListCurrentAnnouncements`<br>`USP_Tuition_GetStudentByUserId` |
| `POST /api/announcements` | `AnnouncementBAL.Publish` | `ClassDAL.IsClassActive`<br>`TeacherDAL.IsAssignedToClass`<br>`AnnouncementDAL.InsertAnnouncement`<br>`StudentDAL.ListActiveStudentUserIdsInClass`<br>`TeacherDAL.ListTeacherIdsForClass`<br>`UserDAL.ListActiveStudentAndTeacherIds`<br>`UserDAL.ListUserRoles`<br>`NotificationDAL.InsertNotifications` | `USP_Tuition_GetActiveClassById`<br>`USP_Tuition_IsTeacherAssigned`<br>`USP_Tuition_InsertAnnouncement`<br>`USP_Tuition_ListActiveStudentsInClass`<br>`USP_Tuition_ListTeacherIdsForClass`<br>`USP_Tuition_ListActiveStudentAndTeacherIds`<br>`USP_Tuition_ListUserRoles`<br>`USP_Tuition_InsertNotifications` |

#### AttendanceController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `GET /api/attendance/me` | `AttendanceBAL.ForStudent` | `StudentDAL.GetStudentByUserId`<br>`AttendanceDAL.ListStudentAttendance` | `USP_Tuition_GetStudentByUserId`<br>`USP_Tuition_ListStudentAttendance` |
| `POST /api/attendance/mark` | `AttendanceBAL.Mark` | `StudentDAL.GetActiveStudentById`<br>`TeacherDAL.IsAssignedToClass`<br>`AttendanceDAL.SaveAttendance` | `USP_Tuition_GetActiveStudentById`<br>`USP_Tuition_IsTeacherAssigned`<br>`USP_Tuition_SaveAttendance`<br>`USP_Tuition_InsertNotifications` |
| `GET /api/attendance/classes` | `AttendanceBAL.Classes` | `ClassDAL.ListActiveClassSummaries` | `USP_Tuition_ListActiveClassSummaries` |
| `GET /api/attendance/register` | `AttendanceBAL.Register` | `StudentDAL.ListActiveStudentsInClass`<br>`AttendanceDAL.ListAttendanceForDay`<br>`ClassDAL.IsClassActive`<br>`TeacherDAL.IsAssignedToClass` | `USP_Tuition_ListActiveStudentsInClass`<br>`USP_Tuition_ListAttendanceForDay`<br>`USP_Tuition_GetActiveClassById`<br>`USP_Tuition_IsTeacherAssigned` |
| `POST /api/attendance/register` | `AttendanceBAL.SaveRegister` | `StudentDAL.ListActiveStudentsInClass`<br>`AttendanceDAL.ListAttendanceForDay`<br>`AttendanceDAL.SaveAttendanceRegister`<br>`ClassDAL.IsClassActive`<br>`TeacherDAL.IsAssignedToClass` | `USP_Tuition_ListActiveStudentsInClass`<br>`USP_Tuition_ListAttendanceForDay`<br>`USP_Tuition_SaveAttendance`<br>`USP_Tuition_InsertNotifications`<br>`USP_Tuition_GetActiveClassById`<br>`USP_Tuition_IsTeacherAssigned` |
| `GET /api/attendance/summary` | `AttendanceBAL.MonthlySummary` | `StudentDAL.ListActiveStudentsInClass`<br>`AttendanceDAL.ListAttendanceForStudents`<br>`ClassDAL.IsClassActive`<br>`TeacherDAL.IsAssignedToClass` | `USP_Tuition_ListActiveStudentsInClass`<br>`USP_Tuition_ListAttendanceForStudents`<br>`USP_Tuition_GetActiveClassById`<br>`USP_Tuition_IsTeacherAssigned` |

#### AuditLogController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `GET /api/audit-logs` | `AuditLogBAL.List` | `AuditLogDAL.ListAuditLogs` | `USP_Tuition_ListAuditLogs` |

#### AuthController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `POST /api/auth/login` | `AuthBAL.Login` | `AuthDAL.GetActiveUserByEmail`<br>`AuthDAL.GetActiveStudentUserByAdmissionNumber`<br>`AuthDAL.InsertRefreshToken` | `USP_Tuition_GetActiveUserByEmail`<br>`USP_Tuition_GetActiveStudentUserByAdmissionNumber`<br>`USP_Tuition_InsertRefreshToken` |
| `POST /api/auth/refresh-token` | `AuthBAL.Refresh` | `AuthDAL.GetRefreshTokenByHash`<br>`AuthDAL.RevokeRefreshTokenFamily`<br>`AuthDAL.RevokeRefreshToken`<br>`AuthDAL.GetActiveUserById`<br>`AuthDAL.RotateRefreshToken` | `USP_Tuition_GetRefreshTokenByHash`<br>`USP_Tuition_RevokeRefreshTokenFamily`<br>`USP_Tuition_RevokeRefreshToken`<br>`USP_Tuition_GetActiveUserById`<br>`USP_Tuition_InsertRefreshToken` |
| `POST /api/auth/forgot-password` | `AuthBAL.ForgotPassword` | `AuthDAL.GetActiveUserByEmail`<br>`AuthDAL.InsertPasswordResetToken` | `USP_Tuition_GetActiveUserByEmail`<br>`USP_Tuition_ExpireUnusedResetTokens`<br>`USP_Tuition_InsertPasswordResetToken` |
| `POST /api/auth/reset-password` | `AuthBAL.ResetPassword` | `AuthDAL.GetPasswordResetTokenByHash`<br>`AuthDAL.GetActiveUserById`<br>`AuthDAL.UpdatePassword` | `USP_Tuition_GetPasswordResetTokenByHash`<br>`USP_Tuition_GetActiveUserById`<br>`USP_Tuition_UpdateUserPassword`<br>`USP_Tuition_MarkPasswordResetTokenUsed`<br>`USP_Tuition_RevokeUserRefreshTokens` |
| `POST /api/auth/change-password` | `AuthBAL.ChangePassword` | `AuthDAL.GetActiveUserById`<br>`AuthDAL.UpdatePassword` | `USP_Tuition_GetActiveUserById`<br>`USP_Tuition_UpdateUserPassword`<br>`USP_Tuition_MarkPasswordResetTokenUsed`<br>`USP_Tuition_RevokeUserRefreshTokens` |
| `POST /api/auth/logout` | `AuthBAL.Logout` | `AuthDAL.RevokeActiveRefreshToken` | `USP_Tuition_RevokeActiveRefreshToken` |

#### ClassController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `GET /api/classes` | `ClassBAL.List` | `ClassDAL.ListActiveClasses` | `USP_Tuition_ListActiveClasses` |
| `GET /api/classes/{classId:int}/subjects` | `ClassBAL.ListSubjects` | `ClassDAL.IsClassActive`<br>`ClassDAL.ListClassSubjects` | `USP_Tuition_GetActiveClassById`<br>`USP_Tuition_ListClassSubjects` |
| `POST /api/classes/{classId:int}/subjects` | `ClassBAL.AddSubject` | `ClassDAL.IsClassActive`<br>`SubjectDAL.GetSubjectByName`<br>`SubjectDAL.InsertSubject`<br>`ClassDAL.ClassHasSubject`<br>`ClassDAL.InsertClassSubject` | `USP_Tuition_GetActiveClassById`<br>`USP_Tuition_GetSubjectByName`<br>`USP_Tuition_InsertSubject`<br>`USP_Tuition_ClassHasSubject`<br>`USP_Tuition_InsertClassSubject` |
| `POST /api/classes` | `ClassBAL.Create` | `ClassDAL.InsertClass`<br>`TeacherDAL.TeacherExists`<br>`ClassDAL.ClassExists` | `USP_Tuition_InsertClass`<br>`USP_Tuition_GetTeacherById`<br>`USP_Tuition_ClassExists` |
| `PUT /api/classes/{id:int}` | `ClassBAL.Update` | `ClassDAL.GetActiveClassById`<br>`ClassDAL.UpdateClass`<br>`TeacherDAL.TeacherExists`<br>`ClassDAL.ClassExists` | `USP_Tuition_GetActiveClassById`<br>`USP_Tuition_UpdateClass`<br>`USP_Tuition_GetTeacherById`<br>`USP_Tuition_ClassExists` |
| `DELETE /api/classes/{id:int}` | `ClassBAL.Deactivate` | `ClassDAL.GetActiveClassById`<br>`StudentDAL.CountActiveStudents`<br>`ClassDAL.DeactivateClass` | `USP_Tuition_GetActiveClassById`<br>`USP_Tuition_CountActiveStudents`<br>`USP_Tuition_DeactivateClass` |

#### DashboardController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `GET /api/dashboard/{role}` | `DashboardBAL.Get` | `StudentDAL.CountActiveStudents`<br>`TeacherDAL.CountActiveTeachers`<br>`ClassDAL.CountActiveClasses`<br>`FeeDAL.SumPaidSince`<br>`StudentDAL.GetStudentByUserId`<br>`AttendanceDAL.ListStudentAttendanceStatuses`<br>`FeeDAL.SumPaidByStudent`<br>`TeacherDAL.CountTeacherClasses` | `USP_Tuition_CountActiveStudents`<br>`USP_Tuition_CountActiveTeachers`<br>`USP_Tuition_CountActiveClasses`<br>`USP_Tuition_SumPayments`<br>`USP_Tuition_GetStudentByUserId`<br>`USP_Tuition_ListStudentAttendanceStatuses`<br>`USP_Tuition_CountTeacherClasses` |

#### EnquiryController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `POST /api/enquiries` | `EnquiryBAL.Create` | `ClassDAL.IsClassActive`<br>`EnquiryDAL.InsertEnquiry` | `USP_Tuition_GetActiveClassById`<br>`USP_Tuition_InsertEnquiry` |
| `GET /api/enquiries` | `EnquiryBAL.List` | `EnquiryDAL.ListEnquiries` | `USP_Tuition_ListEnquiries` |
| `PATCH /api/enquiries/{id:int}/status` | `EnquiryBAL.SetStatus` | `EnquiryDAL.GetEnquiryById`<br>`EnquiryDAL.UpdateEnquiryStatus` | `USP_Tuition_GetEnquiryById`<br>`USP_Tuition_UpdateEnquiryStatus` |
| `POST /api/enquiries/{id:int}/approve` | `EnquiryBAL.Approve` | `EnquiryDAL.GetEnquiryById`<br>`EnquiryDAL.EnquiryHasAdmission`<br>`ClassDAL.IsClassActive`<br>`UserDAL.EmailExists`<br>`EnquiryDAL.ApproveEnquiry` | `USP_Tuition_GetEnquiryById`<br>`USP_Tuition_EnquiryHasAdmission`<br>`USP_Tuition_GetActiveClassById`<br>`USP_Tuition_UserEmailExists`<br>`USP_Tuition_InsertAdmission`<br>`USP_Tuition_UpdateEnquiryStatus`<br>`USP_Tuition_InsertUser`<br>`USP_Tuition_InsertStudent` |

#### ExamController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `GET /api/exams` | `ExamBAL.List` | `StudentDAL.GetStudentByUserId`<br>`ExamDAL.ListExams` | `USP_Tuition_GetStudentByUserId`<br>`USP_Tuition_ListExams` |
| `POST /api/exams` | `ExamBAL.Create` | `ClassDAL.IsClassActive`<br>`ExamDAL.InsertExam`<br>`StudentDAL.ListActiveStudentUserIdsInClass`<br>`NotificationDAL.InsertNotifications` | `USP_Tuition_GetActiveClassById`<br>`USP_Tuition_InsertExam`<br>`USP_Tuition_ListActiveStudentsInClass`<br>`USP_Tuition_InsertNotifications` |
| `POST /api/exams/{id:int}/subjects` | `ExamBAL.AddSubject` | `ExamDAL.GetExamById`<br>`ClassDAL.ClassHasSubject`<br>`ExamDAL.ExamHasPaper`<br>`ExamDAL.InsertExamPaper` | `USP_Tuition_GetExamById`<br>`USP_Tuition_ClassHasSubject`<br>`USP_Tuition_ExamHasPaper`<br>`USP_Tuition_InsertExamPaper` |
| `PUT /api/exams/{id:int}/publish` | `ExamBAL.Publish` | `ExamDAL.GetExamById`<br>`ExamDAL.ExamHasPaper`<br>`ExamDAL.PublishExam` | `USP_Tuition_GetExamById`<br>`USP_Tuition_ExamHasPaper`<br>`USP_Tuition_PublishExam` |

#### FeeController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `GET /api/fees/structures` | `FeeBAL.ListStructures` | `FeeDAL.ListActiveFeeStructures` | `USP_Tuition_ListActiveFeeStructures` |
| `POST /api/fees/structures` | `FeeBAL.CreateStructure` | `FeeDAL.InsertFeeStructure`<br>`StudentDAL.ListActiveStudentUserIdsInClass`<br>`NotificationDAL.InsertNotifications`<br>`ClassDAL.IsClassActive` | `USP_Tuition_InsertFeeStructure`<br>`USP_Tuition_ListActiveStudentsInClass`<br>`USP_Tuition_InsertNotifications`<br>`USP_Tuition_GetActiveClassById` |
| `PUT /api/fees/structures/{id:int}` | `FeeBAL.UpdateStructure` | `FeeDAL.GetActiveFeeStructureById`<br>`FeeDAL.UpdateFeeStructure`<br>`ClassDAL.IsClassActive` | `USP_Tuition_GetActiveFeeStructureById`<br>`USP_Tuition_UpdateFeeStructure`<br>`USP_Tuition_GetActiveClassById` |
| `DELETE /api/fees/structures/{id:int}` | `FeeBAL.DeactivateStructure` | `FeeDAL.GetActiveFeeStructureById`<br>`FeeDAL.DeactivateFeeStructure` | `USP_Tuition_GetActiveFeeStructureById`<br>`USP_Tuition_DeactivateFeeStructure` |
| `POST /api/fees/invoices/generate` | `FeeBAL.GenerateInvoices` | `FeeDAL.GetActiveFeeStructureById`<br>`StudentDAL.ListActiveStudentsInClass`<br>`FeeDAL.ListInvoicedStudentIds`<br>`FeeDAL.InsertInvoices` | `USP_Tuition_GetActiveFeeStructureById`<br>`USP_Tuition_ListActiveStudentsInClass`<br>`USP_Tuition_ListInvoicedStudentIds`<br>`USP_Tuition_InsertInvoice` |
| `GET /api/fees/invoices` | `FeeBAL.ListInvoices` | `FeeDAL.ListInvoices`<br>`FeeDAL.ListPaidTotalsByInvoice` | `USP_Tuition_ListInvoices`<br>`USP_Tuition_ListPaidTotalsByInvoice` |
| `GET /api/fees/payments` | `FeeBAL.PaymentHistory` | `FeeDAL.ListPayments` | `USP_Tuition_ListPayments` |
| `POST /api/fees/payments` | `FeeBAL.RecordPayment` | `StudentDAL.GetActiveStudentById`<br>`FeeDAL.GetInvoiceById`<br>`FeeDAL.SumPaidForInvoice`<br>`FeeDAL.InsertPayment` | `USP_Tuition_GetActiveStudentById`<br>`USP_Tuition_GetInvoiceById`<br>`USP_Tuition_SumPayments`<br>`USP_Tuition_UpdateInvoiceStatus`<br>`USP_Tuition_InsertPayment` |

#### NotificationController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `GET /api/notifications` | `NotificationBAL.List` | `NotificationDAL.ListNotifications`<br>`NotificationDAL.CountUnreadNotifications` | `USP_Tuition_ListNotifications`<br>`USP_Tuition_CountUnreadNotifications` |
| `PUT /api/notifications/{id:long}/read` | `NotificationBAL.MarkRead` | `NotificationDAL.GetNotification`<br>`NotificationDAL.MarkNotificationRead` | `USP_Tuition_GetNotification`<br>`USP_Tuition_MarkNotificationRead` |
| `PUT /api/notifications/read-all` | `NotificationBAL.MarkAllRead` | `NotificationDAL.MarkAllNotificationsRead` | `USP_Tuition_MarkAllNotificationsRead` |

#### OnlineClassController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `GET /api/online-classes` | `OnlineClassBAL.List` | `StudentDAL.GetStudentByUserId`<br>`OnlineClassDAL.ListOnlineClasses`<br>`OnlineClassDAL.CountOnlineClassJoins`<br>`OnlineClassDAL.ListOnlineClassesJoinedByStudent` | `USP_Tuition_GetStudentByUserId`<br>`USP_Tuition_ListOnlineClasses`<br>`USP_Tuition_ListOnlineClassJoins` |
| `POST /api/online-classes` | `OnlineClassBAL.Create` | `OnlineClassDAL.InsertOnlineClass`<br>`ClassDAL.IsClassActive`<br>`SubjectDAL.IsSubjectActive`<br>`ClassDAL.ClassHasSubject`<br>`TeacherDAL.TeacherExists`<br>`TeacherDAL.IsAssignedToSubject`<br>`OnlineClassDAL.ListNearbyOnlineClasses`<br>`StudentDAL.ListActiveStudentUserIdsInClass` | `USP_Tuition_InsertOnlineClass`<br>`USP_Tuition_InsertNotifications`<br>`USP_Tuition_GetActiveClassById`<br>`USP_Tuition_GetActiveSubjectById`<br>`USP_Tuition_ClassHasSubject`<br>`USP_Tuition_GetTeacherById`<br>`USP_Tuition_IsTeacherAssigned`<br>`USP_Tuition_ListNearbyOnlineClasses`<br>`USP_Tuition_ListActiveStudentsInClass` |
| `PUT /api/online-classes/{id:long}` | `OnlineClassBAL.Update` | `OnlineClassDAL.UpdateOnlineClass`<br>`OnlineClassDAL.GetOnlineClassById`<br>`ClassDAL.IsClassActive`<br>`SubjectDAL.IsSubjectActive`<br>`ClassDAL.ClassHasSubject`<br>`TeacherDAL.TeacherExists`<br>`TeacherDAL.IsAssignedToSubject`<br>`OnlineClassDAL.ListNearbyOnlineClasses`<br>`StudentDAL.ListActiveStudentUserIdsInClass` | `USP_Tuition_UpdateOnlineClass`<br>`USP_Tuition_InsertNotifications`<br>`USP_Tuition_GetOnlineClassById`<br>`USP_Tuition_GetActiveClassById`<br>`USP_Tuition_GetActiveSubjectById`<br>`USP_Tuition_ClassHasSubject`<br>`USP_Tuition_GetTeacherById`<br>`USP_Tuition_IsTeacherAssigned`<br>`USP_Tuition_ListNearbyOnlineClasses`<br>`USP_Tuition_ListActiveStudentsInClass` |
| `POST /api/online-classes/{id:long}/cancel` | `OnlineClassBAL.Cancel` | `OnlineClassDAL.UpdateOnlineClass`<br>`OnlineClassDAL.GetOnlineClassById`<br>`StudentDAL.ListActiveStudentUserIdsInClass` | `USP_Tuition_UpdateOnlineClass`<br>`USP_Tuition_InsertNotifications`<br>`USP_Tuition_GetOnlineClassById`<br>`USP_Tuition_ListActiveStudentsInClass` |
| `POST /api/online-classes/{id:long}/join` | `OnlineClassBAL.Join` | `StudentDAL.GetStudentByUserId`<br>`OnlineClassDAL.GetOnlineClassById`<br>`OnlineClassDAL.InsertOnlineClassJoin` | `USP_Tuition_GetStudentByUserId`<br>`USP_Tuition_GetOnlineClassById`<br>`USP_Tuition_InsertOnlineClassJoin` |
| `GET /api/online-classes/{id:long}/attendees` | `OnlineClassBAL.Attendees` | `OnlineClassDAL.GetOnlineClassJoinTimes`<br>`StudentDAL.ListActiveStudentsInClass`<br>`OnlineClassDAL.GetOnlineClassById` | `USP_Tuition_ListOnlineClassJoins`<br>`USP_Tuition_ListActiveStudentsInClass`<br>`USP_Tuition_GetOnlineClassById` |

#### ReportController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `GET /api/reports/summary` | `ReportBAL.Summary` | `ReportDAL.ListEnrollmentByClass`<br>`StudentDAL.CountActiveStudents`<br>`FeeDAL.SumPaidSince` | `USP_Tuition_ReportEnrollmentByClass`<br>`USP_Tuition_CountActiveStudents`<br>`USP_Tuition_SumPayments` |
| `GET /api/reports/students.csv` | `ReportBAL.StudentRoster` | `ReportDAL.ListActiveStudents` | `USP_Tuition_ReportActiveStudents` |
| `GET /api/reports/payments.csv` | `ReportBAL.FeePayments` | `ReportDAL.ListPayments` | `USP_Tuition_ReportPayments` |
| `GET /api/reports/teachers.csv` | `ReportBAL.TeacherRoster` | `ReportDAL.ListTeachers` | `USP_Tuition_ReportTeachers` |
| `GET /api/reports/attendance.csv` | `ReportBAL.AttendanceReport` | `ReportDAL.ListAttendance` | `USP_Tuition_ReportAttendance` |
| `GET /api/reports/examinations.csv` | `ReportBAL.ExaminationReport` | `ReportDAL.ListExamMarks` | `USP_Tuition_ReportExamMarks` |
| `GET /api/reports/class-performance.csv` | `ReportBAL.ClassPerformanceReport` | `ReportDAL.ListPublishedMarks`<br>`ClassDAL.ListActiveClassSummaries` | `USP_Tuition_ReportPublishedMarks`<br>`USP_Tuition_ListActiveClassSummaries` |

#### ResultController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `POST /api/results/marks` | `ExamBAL.RecordMark` | `ExamDAL.GetExamPaper`<br>`StudentDAL.GetActiveStudentById`<br>`TeacherDAL.IsAssignedToSubject`<br>`ExamDAL.SaveStudentMark` | `USP_Tuition_GetExamPaper`<br>`USP_Tuition_GetActiveStudentById`<br>`USP_Tuition_IsTeacherAssigned`<br>`USP_Tuition_SaveStudentMark` |

#### StudentController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `GET /api/students` | `StudentBAL.List` | `StudentDAL.SearchActiveStudents` | `USP_Tuition_SearchActiveStudents` |
| `POST /api/students` | `StudentBAL.Create` | `UserDAL.EmailExists`<br>`ClassDAL.IsClassActive`<br>`StudentDAL.InsertStudentWithAccount` | `USP_Tuition_UserEmailExists`<br>`USP_Tuition_GetActiveClassById`<br>`USP_Tuition_InsertUser`<br>`USP_Tuition_InsertStudent` |
| `GET /api/students/{id:int}` | `StudentBAL.Get` | `StudentDAL.GetStudentById` | `USP_Tuition_GetStudentById` |
| `PUT /api/students/{id:int}` | `StudentBAL.Update` | `StudentDAL.GetActiveStudentById`<br>`UserDAL.EmailExists`<br>`ClassDAL.IsClassActive`<br>`StudentDAL.UpdateStudent` | `USP_Tuition_GetActiveStudentById`<br>`USP_Tuition_UserEmailExists`<br>`USP_Tuition_GetActiveClassById`<br>`USP_Tuition_UpdateStudent` |
| `DELETE /api/students/{id:int}` | `StudentBAL.Deactivate` | `StudentDAL.GetActiveStudentById`<br>`StudentDAL.DeactivateStudent` | `USP_Tuition_GetActiveStudentById`<br>`USP_Tuition_DeactivateStudent` |

#### StudentFeeController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `GET /api/fees/me` | `StudentPortalBAL.Fees` | `StudentDAL.GetStudentByUserId`<br>`FeeDAL.ListClassFeeStructures`<br>`FeeDAL.ListStudentPayments`<br>`FeeDAL.ListStudentInvoices` | `USP_Tuition_GetStudentByUserId`<br>`USP_Tuition_ListClassFeeStructures`<br>`USP_Tuition_ListPayments`<br>`USP_Tuition_ListStudentInvoices` |

#### StudentPortalController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `GET /api/student/profile` | `StudentPortalBAL.Profile` | `StudentDAL.GetStudentProfileByUserId` | `USP_Tuition_GetStudentProfileByUserId` |
| `PUT /api/student/profile` | `StudentPortalBAL.UpdateProfile` | `StudentDAL.GetStudentByUserId`<br>`StudentDAL.UpdateStudentOwnProfile` | `USP_Tuition_GetStudentByUserId`<br>`USP_Tuition_UpdateStudentOwnProfile` |
| `GET /api/student/subjects` | `StudentPortalBAL.Subjects` | `StudentDAL.GetStudentByUserId`<br>`ClassDAL.ListClassSubjects` | `USP_Tuition_GetStudentByUserId`<br>`USP_Tuition_ListClassSubjects` |
| `GET /api/student/timetable` | `StudentPortalBAL.Timetable` | `StudentDAL.GetStudentByUserId`<br>`TimetableDAL.ListClassTimetable` | `USP_Tuition_GetStudentByUserId`<br>`USP_Tuition_ListClassTimetable` |
| `GET /api/student/homework` | `StudentPortalBAL.HomeworkList` | `StudentDAL.GetStudentByUserId`<br>`HomeworkDAL.ListStudentHomework` | `USP_Tuition_GetStudentByUserId`<br>`USP_Tuition_ListStudentHomework` |
| `POST /api/student/homework/{id:int}/submit` | `StudentPortalBAL.SubmitHomework` | `StudentDAL.GetStudentByUserId`<br>`HomeworkDAL.GetHomeworkForClass`<br>`HomeworkDAL.GetStudentSubmission`<br>`HomeworkDAL.SaveSubmission` | `USP_Tuition_GetStudentByUserId`<br>`USP_Tuition_GetHomeworkById`<br>`USP_Tuition_GetHomeworkSubmission`<br>`USP_Tuition_SaveHomeworkSubmission` |
| `POST /api/student/homework/{id:int}/attachment` | — | — | — |
| `GET /api/student/results` | `StudentPortalBAL.Results` | `StudentDAL.GetStudentByUserId`<br>`ExamDAL.ListStudentPublishedResults` | `USP_Tuition_GetStudentByUserId`<br>`USP_Tuition_ListStudentPublishedResults` |
| `GET /api/student/fees` | `StudentPortalBAL.Fees` | `StudentDAL.GetStudentByUserId`<br>`FeeDAL.ListClassFeeStructures`<br>`FeeDAL.ListStudentPayments`<br>`FeeDAL.ListStudentInvoices` | `USP_Tuition_GetStudentByUserId`<br>`USP_Tuition_ListClassFeeStructures`<br>`USP_Tuition_ListPayments`<br>`USP_Tuition_ListStudentInvoices` |

#### StudyMaterialController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `GET /api/study-materials` | `StudyMaterialBAL.List` | `StudentDAL.GetStudentByUserId`<br>`StudyMaterialDAL.ListStudyMaterials` | `USP_Tuition_GetStudentByUserId`<br>`USP_Tuition_ListStudyMaterials` |
| `POST /api/study-materials` | `StudyMaterialBAL.Create` | `ClassDAL.IsClassActive`<br>`SubjectDAL.IsSubjectActive`<br>`ClassDAL.ClassHasSubject`<br>`TeacherDAL.IsAssignedToSubject`<br>`StudyMaterialDAL.InsertStudyMaterial` | `USP_Tuition_GetActiveClassById`<br>`USP_Tuition_GetActiveSubjectById`<br>`USP_Tuition_ClassHasSubject`<br>`USP_Tuition_IsTeacherAssigned`<br>`USP_Tuition_InsertStudyMaterial` |
| `DELETE /api/study-materials/{id:long}` | `StudyMaterialBAL.Deactivate` | `StudyMaterialDAL.GetActiveStudyMaterialById`<br>`TeacherDAL.IsAssignedToSubject`<br>`StudyMaterialDAL.DeactivateStudyMaterial` | `USP_Tuition_GetActiveStudyMaterialById`<br>`USP_Tuition_IsTeacherAssigned`<br>`USP_Tuition_DeactivateStudyMaterial` |

#### SubjectController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `GET /api/subjects` | `SubjectBAL.List` | `SubjectDAL.ListActiveSubjects` | `USP_Tuition_ListActiveSubjects` |
| `POST /api/subjects` | `SubjectBAL.Create` | `SubjectDAL.ActiveSubjectNameExists`<br>`SubjectDAL.InsertSubject` | `USP_Tuition_ActiveSubjectNameExists`<br>`USP_Tuition_InsertSubject` |
| `PUT /api/subjects/{id:int}` | `SubjectBAL.Update` | `SubjectDAL.GetActiveSubjectById`<br>`SubjectDAL.ActiveSubjectNameExists`<br>`SubjectDAL.UpdateSubject` | `USP_Tuition_GetActiveSubjectById`<br>`USP_Tuition_ActiveSubjectNameExists`<br>`USP_Tuition_UpdateSubject` |
| `DELETE /api/subjects/{id:int}` | `SubjectBAL.Deactivate` | `SubjectDAL.GetActiveSubjectById`<br>`SubjectDAL.SubjectIsInUse`<br>`SubjectDAL.DeactivateSubject` | `USP_Tuition_GetActiveSubjectById`<br>`USP_Tuition_SubjectIsInUse`<br>`USP_Tuition_DeactivateSubject` |

#### TeacherAttendanceController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `GET /api/teacher-attendance/today` | `TeacherAttendanceBAL.Today` | `TeacherAttendanceDAL.GetTeacherAttendance` | `USP_Tuition_ListTeacherAttendance` |
| `POST /api/teacher-attendance/check-in` | `TeacherAttendanceBAL.CheckIn` | `TeacherDAL.TeacherExists`<br>`TeacherAttendanceDAL.GetTeacherAttendance`<br>`TeacherAttendanceDAL.InsertTeacherAttendance`<br>`TeacherAttendanceDAL.UpdateTeacherAttendance` | `USP_Tuition_GetTeacherById`<br>`USP_Tuition_ListTeacherAttendance`<br>`USP_Tuition_InsertTeacherAttendance`<br>`USP_Tuition_UpdateTeacherAttendance` |
| `POST /api/teacher-attendance/check-out` | `TeacherAttendanceBAL.CheckOut` | `TeacherAttendanceDAL.GetTeacherAttendance`<br>`TeacherAttendanceDAL.UpdateTeacherAttendance` | `USP_Tuition_ListTeacherAttendance`<br>`USP_Tuition_UpdateTeacherAttendance` |
| `GET /api/teacher-attendance/me` | `TeacherAttendanceBAL.Mine` | `TeacherAttendanceDAL.ListTeacherAttendance` | `USP_Tuition_ListTeacherAttendance` |
| `GET /api/teacher-attendance` | `TeacherAttendanceBAL.Register` | `TeacherDAL.ListActiveTeacherNames`<br>`TeacherAttendanceDAL.ListTeacherAttendanceForDay` | `USP_Tuition_ListActiveTeacherNames`<br>`USP_Tuition_ListTeacherAttendance` |
| `POST /api/teacher-attendance/mark` | `TeacherAttendanceBAL.Mark` | `TeacherDAL.TeacherExists`<br>`TeacherAttendanceDAL.GetTeacherAttendance`<br>`TeacherAttendanceDAL.InsertTeacherAttendance`<br>`TeacherAttendanceDAL.UpdateTeacherAttendance` | `USP_Tuition_GetTeacherById`<br>`USP_Tuition_ListTeacherAttendance`<br>`USP_Tuition_InsertTeacherAttendance`<br>`USP_Tuition_UpdateTeacherAttendance` |
| `GET /api/teacher-attendance/summary` | `TeacherAttendanceBAL.MonthlySummary` | `TeacherDAL.ListActiveTeacherNames`<br>`TeacherAttendanceDAL.ListTeacherAttendanceBetween` | `USP_Tuition_ListActiveTeacherNames`<br>`USP_Tuition_ListTeacherAttendance` |

#### TeacherController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `GET /api/teachers` | `TeacherBAL.List` | `TeacherDAL.ListTeachers` | `USP_Tuition_ListTeachers` |
| `POST /api/teachers` | `TeacherBAL.Create` | `UserDAL.EmailExists`<br>`TeacherDAL.InsertTeacher` | `USP_Tuition_UserEmailExists` |
| `PUT /api/teachers/{id:int}` | `TeacherBAL.Update` | `TeacherDAL.GetTeacherById`<br>`UserDAL.EmailExists`<br>`TeacherDAL.UpdateTeacher` | `USP_Tuition_GetTeacherById`<br>`USP_Tuition_UserEmailExists`<br>`USP_Tuition_UpdateTeacher` |
| `PATCH /api/teachers/{id:int}/active` | `TeacherBAL.SetActive` | `TeacherDAL.GetTeacherById`<br>`TeacherDAL.SetTeacherActive` | `USP_Tuition_GetTeacherById`<br>`USP_Tuition_SetTeacherActive` |
| `GET /api/teachers/{id:int}/assignments` | `TeacherBAL.GetAssignments` | `TeacherDAL.TeacherExists`<br>`TeacherDAL.ListTeacherAssignments` | `USP_Tuition_GetTeacherById`<br>`USP_Tuition_ListTeacherAssignments` |
| `POST /api/teachers/{id:int}/assignments` | `TeacherBAL.AddAssignment` | `TeacherDAL.TeacherExists`<br>`ClassDAL.IsClassActive`<br>`SubjectDAL.IsSubjectActive`<br>`ClassDAL.ClassHasSubject`<br>`TeacherDAL.IsAssignedToSubject`<br>`TeacherDAL.InsertTeacherAssignment` | `USP_Tuition_GetTeacherById`<br>`USP_Tuition_GetActiveClassById`<br>`USP_Tuition_GetActiveSubjectById`<br>`USP_Tuition_ClassHasSubject`<br>`USP_Tuition_IsTeacherAssigned`<br>`USP_Tuition_InsertTeacherAssignment` |
| `DELETE /api/teachers/{id:int}/assignments/{assignmentId:int}` | `TeacherBAL.RemoveAssignment` | `TeacherDAL.DeleteTeacherAssignment` | `USP_Tuition_DeleteTeacherAssignment` |

#### TeacherPortalController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `GET /api/teacher/students` | `TeacherPortalBAL.AllStudents` | `StudentDAL.SearchActiveStudents` | `USP_Tuition_SearchActiveStudents` |
| `GET /api/teacher/classes` | `TeacherPortalBAL.Classes` | `TeacherDAL.ListTeacherClasses` | `USP_Tuition_ListTeacherClasses` |
| `GET /api/teacher/classes/{classId:int}/students` | `TeacherPortalBAL.Students` | `TeacherDAL.IsAssignedToClass`<br>`StudentDAL.ListActiveStudentsInClass` | `USP_Tuition_IsTeacherAssigned`<br>`USP_Tuition_ListActiveStudentsInClass` |
| `GET /api/teacher/attendance` | `TeacherPortalBAL.AttendanceRoster` | `TeacherDAL.IsAssignedToClass`<br>`StudentDAL.ListActiveStudentsInClass`<br>`AttendanceDAL.ListAttendanceForDay` | `USP_Tuition_IsTeacherAssigned`<br>`USP_Tuition_ListActiveStudentsInClass`<br>`USP_Tuition_ListAttendanceForDay` |
| `GET /api/teacher/timetable` | `TeacherPortalBAL.Timetable` | `TimetableDAL.ListTeacherTimetable` | `USP_Tuition_ListTeacherTimetable` |
| `GET /api/teacher/homework` | `TeacherPortalBAL.HomeworkList` | `HomeworkDAL.ListTeacherHomework` | `USP_Tuition_ListTeacherHomework` |
| `POST /api/teacher/homework` | `TeacherPortalBAL.CreateHomework` | `TeacherDAL.IsAssignedToSubject`<br>`HomeworkDAL.InsertHomework`<br>`StudentDAL.ListActiveStudentUserIdsInClass`<br>`NotificationDAL.InsertNotifications` | `USP_Tuition_IsTeacherAssigned`<br>`USP_Tuition_InsertHomework`<br>`USP_Tuition_ListActiveStudentsInClass`<br>`USP_Tuition_InsertNotifications` |
| `GET /api/teacher/homework/{id:int}/submissions` | `TeacherPortalBAL.Submissions` | `HomeworkDAL.GetHomeworkById`<br>`TeacherDAL.IsAssignedToSubject`<br>`HomeworkDAL.ListHomeworkSubmissions` | `USP_Tuition_GetHomeworkById`<br>`USP_Tuition_IsTeacherAssigned`<br>`USP_Tuition_ListHomeworkSubmissions` |
| `PUT /api/teacher/submissions/{id:int}/evaluate` | `TeacherPortalBAL.Evaluate` | `HomeworkDAL.GetSubmissionById`<br>`HomeworkDAL.GetHomeworkById`<br>`TeacherDAL.IsAssignedToSubject`<br>`HomeworkDAL.EvaluateSubmission` | `USP_Tuition_GetHomeworkSubmission`<br>`USP_Tuition_GetHomeworkById`<br>`USP_Tuition_IsTeacherAssigned`<br>`USP_Tuition_EvaluateHomeworkSubmission` |

#### TimetableController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `GET /api/timetable` | `TimetableBAL.List` | `TimetableDAL.ListTimetable` | `USP_Tuition_ListTimetable` |
| `POST /api/timetable` | `TimetableBAL.Create` | `ClassDAL.IsClassActive`<br>`SubjectDAL.IsSubjectActive`<br>`TeacherDAL.IsAssignedToSubject`<br>`TimetableDAL.TimetableHasClash`<br>`TimetableDAL.InsertTimetableEntry` | `USP_Tuition_GetActiveClassById`<br>`USP_Tuition_GetActiveSubjectById`<br>`USP_Tuition_IsTeacherAssigned`<br>`USP_Tuition_TimetableHasClash`<br>`USP_Tuition_InsertTimetableEntry` |
| `DELETE /api/timetable/{id:int}` | `TimetableBAL.Delete` | `TimetableDAL.DeleteTimetableEntry` | `USP_Tuition_DeleteTimetableEntry` |

#### UploadController

| Endpoint | BAL method | DAL methods | Stored procedures |
|---|---|---|---|
| `POST /api/uploads` | `UploadBAL.Upload` | — | — |
| `GET /api/uploads/{name}` | `UploadBAL.Download` | `StudentDAL.GetStudentByUserId`<br>`StudyMaterialDAL.IsFileVisibleToStudent`<br>`StudyMaterialDAL.IsFileVisibleToTeacher` | `USP_Tuition_GetStudentByUserId`<br>`USP_Tuition_IsFileVisibleToStudent`<br>`USP_Tuition_IsFileVisibleToTeacher` |

## 7. Verification

All runs compared the new build (port 5081) with the baseline commit `5f6e8379` built from a separate
worktree (port 5082), against the same database.

| Check | Result |
|---|---|
| Solution build | 0 errors, 0 warnings (built to a separate output folder; see note below) |
| GET snapshot: GET responses across all roles | 154 / 154 identical; after the follow-up (section 9) 166 / 166 identical (more rows exist by then) |
| CSV exports (6 reports): status, headers, bytes | all identical |
| Write scenarios, run on both builds and diffed: People + Academics + Notifications (66 steps), Fees + Enquiries + Announcements, Portals + Homework + Study materials + Uploads + Audit (58 steps) | identical status codes, messages and bodies; only differences were per-run values (test tags, new ids, lists one item longer from the previous run) |
| Uploads (30 steps, added in the follow-up): accepted and rejected files, error messages, download 200/401/403/404, homework attachment flow | identical on both builds |
| Attendance suite (38 checks) | all passed |
| Online classes suite (25 checks) | all passed |
| Auth suite (16 checks) | all passed; a real e-mailed reset was also tested earlier |
| Concurrency: double teacher check-in, 4 parallel payments | one success + 409s, data correct |
| Stored procedure deployment at start-up | 145 procedures deployed |
| After the follow-up and the reformatting (section 9) | every check above was run again: all identical / all passed |

## 8. Not verified / notes

- **Solution build into `bin\Debug`:** the copy step fails while your API on port 5080 is running (it locks
  `TuitionCenter.API.exe`). All projects compile; restart that API on the new code to pick it up.
- **Port 5080 still runs the old code** (an EF build from before the online-classes work). It shares the
  database and is unaffected by the new procedures.
- **Database privileges:** start-up now drops and creates procedures, so the app's MySQL user needs
  `CREATE ROUTINE` and `ALTER ROUTINE` on `tuition_management` in every environment.
- **Not reproduced:** the concurrent admin teacher-attendance insert (change 2 above); load or performance
  testing; clicking through the Angular UI (the API responses it uses are identical, but the screens were not
  re-checked in a browser for this step).
- **Test data left in the database:** classes "Class T…", "Fee T…", "Race …" (deactivated); teachers
  "Tess…", "Race …" (deactivated); inactive test students; subjects "Sub T… B" and "Brand T…"; test exams,
  fee structures, invoices and payments; an enquiry and admission; announcements; homework "HW L…"
  with submissions; removed study materials "M L…"; cancelled "Test - …" online classes; teacher
  attendance rows for the race-test teachers; and the uploaded test PDFs in `App_Data/uploads`.

## 9. Follow-up: remaining gaps closed (2026-12-11)

| Gap | What changed |
|---|---|
| Upload checks were in the API layer (`SafeUploadStore`) | Moved to `UploadBAL`: size (1 byte-10 MB), extension + content type (PDF, DOC, DOCX, PNG, JPG), file signature, the GUID stored name, and the download rules (name format → 404, access → 403, missing file → 404). The API only implements `IUploadStorage` (`UploadFileStore`: save / locate files). `UploadAccessBAL` was merged into `UploadBAL`. The homework attachment action now goes through `StudentPortalBAL.SubmitHomeworkAttachment` (homework checked first, then the file, then the submission). Same messages, status codes and order as before. |
| Type names | `AttendanceRegisterEntry` → `AttendanceRegisterEntryRequest`; new `UploadFileRequest`, `UploadedFileResponse`, `UploadDownloadResponse`. All request records now end in `Request`. |
| XML documentation incomplete | Every public method in controllers, middleware, BAL, DAL, helpers and interfaces now has `<summary>`, a `<param>` per parameter and `<returns>` (controllers 108, BAL 111, DAL 166, helpers 42, middleware/infrastructure 9). Request and response records have a summary. |
| DAL methods returning table entities | Kept, and the rule is written down in `ARCHITECTURE.md` (Entities row): single rows the BAL checks or updates, and rows to insert. Renaming them would change the EF migration model; none is sent to the client as is. |
| Code layout | Added `backend/.editorconfig` and reformatted all hand-written C# (migrations excluded): 4-space indent, LF, Allman braces; lines over 140 characters split with one parameter / argument / initializer member per line, `=>` bodies, `if` bodies, `||`/`&&` chains and `? :` on their own lines. Done with a syntax-tree tool that checked every file kept exactly the same tokens and comments; then `dotnet format whitespace`. Two lines stay longer than 140: single string literals. |

Still open (needs you):
- Restart your API on port 5080 so it runs the new code.
- Review the two intended 409 changes in section 4.

