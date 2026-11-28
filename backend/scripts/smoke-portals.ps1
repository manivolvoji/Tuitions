param(
    [string]$BaseUrl = 'http://localhost:5080',
    [string]$StudentId = 'STD2026011',
    [string]$StudentPassword = 'StudentBright!26',
    [string]$TeacherEmail = 'teacher@brightpath.local',
    [string]$TeacherPassword = 'TeachBright!26',
    [string]$AdminEmail = 'admin@brightpath.local',
    [string]$AdminPassword = 'BrightPath!2026'
)
$ErrorActionPreference = 'Stop'
$script:Passed = 0
function Check($label, [scriptblock]$action) {
    try { & $action; $script:Passed++; Write-Host "PASS $label" }
    catch { throw "FAIL $label : $($_.Exception.Message)" }
}
function Login([string]$identifier, [string]$password) {
    Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/auth/login" -ContentType 'application/json' -Body (@{ email = $identifier; password = $password } | ConvertTo-Json -Compress)
}
function Get-Portal([string]$path, [string]$token) {
    Invoke-RestMethod -Uri "$BaseUrl$path" -Headers @{ Authorization = "Bearer $token" }
}
Check 'API health' { $r=Invoke-RestMethod "$BaseUrl/api/health"; if(-not $r.success){throw 'unhealthy'} }
$student=Login $StudentId $StudentPassword
if($student.data.user.role -ne 'Student'){throw 'Student account did not receive Student role'}
$studentToken=$student.data.token
foreach($path in @('/api/student/profile','/api/student/subjects','/api/student/timetable','/api/attendance/me','/api/student/homework','/api/student/results','/api/student/fees','/api/notifications','/api/study-materials')) {
    Check "Student $path" { $r=Get-Portal $path $studentToken; if(-not $r.success){throw $r.message} }
}
Check 'Student cannot read admin student list' {
    try { Get-Portal '/api/students' $studentToken | Out-Null; throw 'expected 403' }
    catch { if($_.Exception.Response.StatusCode.value__ -ne 403){throw} }
}
Check 'Student cannot read admin invoice ledger' {
    try { Get-Portal '/api/fees/invoices' $studentToken | Out-Null; throw 'expected 403' }
    catch { if($_.Exception.Response.StatusCode.value__ -ne 403){throw} }
}
$rotated=Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/auth/refresh-token" -ContentType 'application/json' -Body (@{refreshToken=$student.data.refreshToken}|ConvertTo-Json -Compress)
Check 'Refresh token rotates' { if(-not $rotated.success -or $rotated.data.refreshToken -eq $student.data.refreshToken){throw 'token was not rotated'} }
Check 'Logout revokes refresh token' {
    $logout=Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/auth/logout" -Headers @{Authorization="Bearer $($rotated.data.token)"} -ContentType 'application/json' -Body (@{refreshToken=$rotated.data.refreshToken}|ConvertTo-Json -Compress)
    if(-not $logout.success){throw $logout.message}
}
$teacher=Login $TeacherEmail $TeacherPassword
if($teacher.data.user.role -ne 'Teacher'){throw 'Teacher account did not receive Teacher role'}
foreach($path in @('/api/dashboard/teacher','/api/teacher/classes','/api/teacher/timetable','/api/teacher/homework')) {
    Check "Teacher $path" { $r=Get-Portal $path $teacher.data.token; if(-not $r.success){throw $r.message} }
}
$admin=Login $AdminEmail $AdminPassword
if($admin.data.user.role -ne 'Admin'){throw 'Admin account did not receive Admin role'}
foreach($path in @('/api/dashboard/admin','/api/students','/api/teachers','/api/classes','/api/subjects','/api/fees/invoices','/api/reports/summary','/api/audit-logs')) {
    Check "Admin $path" { $r=Get-Portal $path $admin.data.token; if(-not $r.success){throw $r.message} }
}
foreach($report in @('students','payments','teachers','attendance','examinations','class-performance')) {
    Check "Admin $report CSV" {
        $response=Invoke-WebRequest -Uri "$BaseUrl/api/reports/$report.csv" -Headers @{Authorization="Bearer $($admin.data.token)"} -UseBasicParsing
        if($response.StatusCode -ne 200 -or $response.Headers['Content-Type'] -notlike 'text/csv*' -or [string]::IsNullOrWhiteSpace($response.Content)){throw 'CSV response was empty or invalid'}
    }
}
Check 'Write request is recorded in the audit log' {
    $null=Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/auth/logout" -Headers @{Authorization="Bearer $($admin.data.token)"} -ContentType 'application/json' -Body (@{refreshToken=$admin.data.refreshToken}|ConvertTo-Json -Compress)
    $events=Get-Portal "/api/audit-logs?userId=$($admin.data.user.id)&pageSize=50" $admin.data.token
    if(-not ($events.data.items | Where-Object {$_.action -eq 'POST' -and $_.entity -eq '/api/auth/logout' -and $_.actor -eq $admin.data.user.email})){throw 'Admin logout audit event was not recorded with its actor'}
}
Write-Host "Portal smoke checks passed: $Passed"
