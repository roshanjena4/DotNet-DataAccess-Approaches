<#  End-to-end checks. All three APIs expose the same endpoints, so one script tests them all.
    1) dotnet run --project 1.EfCoreDbFirst
    2) .\Tests\smoke-test.ps1 -Port 5101 -Database EmployeeDb_DbFirst
       (5102 = EmployeeDb_CodeFirst, 5103 = EmployeeDb_Dapper)
    Rows created by the test are removed at the end.                                      #>
param([Parameter(Mandatory)][int]$Port, [Parameter(Mandatory)][string]$Database,
      [string]$Server = 'DESKTOP-IH7P6BT\SQLEXPRESS')
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$base = "http://localhost:$Port"
$tag = 'smoke' + [Guid]::NewGuid().ToString('N').Substring(0, 10)
$script:passed = 0; $script:failed = 0

function Invoke-Api($Method, $Path, $Body, $Token) {
    $p = @{ Method = $Method; Uri = "$base$Path"; UseBasicParsing = $true; Headers = @{}; TimeoutSec = 20 }
    if ($Token) { $p.Headers.Authorization = "Bearer $Token" }
    if ($null -ne $Body) { $p.Body = ($Body | ConvertTo-Json); $p.ContentType = 'application/json' }
    try { $r = Invoke-WebRequest @p; $status = [int]$r.StatusCode; $text = $r.Content; $loc = $r.Headers['Location'] }
    catch [Net.WebException] {
        if (-not $_.Exception.Response) { throw }
        $status = [int]$_.Exception.Response.StatusCode; $loc = $null
        $text = (New-Object IO.StreamReader $_.Exception.Response.GetResponseStream()).ReadToEnd()
    }
    $json = $null; if ($text -is [string] -and $text -match '^\s*[\[{]') { $json = $text | ConvertFrom-Json }
    [pscustomobject]@{ Status = $status; Json = $json; Text = $text; Location = $loc }
}
function Assert-That($Name, $Actual, $Expected) {
    if ("$Actual" -ceq "$Expected") { $script:passed++ }
    else { $script:failed++; Write-Host "  FAIL $Name : expected '$Expected', got '$Actual'" -ForegroundColor Red }
}

# The API may still be starting.
foreach ($i in 1..30) { try { $null = Invoke-WebRequest "$base/swagger/v1/swagger.json" -UseBasicParsing -TimeoutSec 3; break } catch { if ($i -eq 30) { throw "API on port $Port did not start" }; Start-Sleep -Milliseconds 500 } }

try {
    # --- Authentication
    Assert-That 'no token = 401' (Invoke-Api GET '/api/employees').Status 401
    Assert-That 'garbage token = 401' (Invoke-Api GET '/api/employees' $null 'a.b.c').Status 401
    $userLogin = @{ email = "$tag@example.com"; password = 'Passw0rd!' }
    Assert-That 'register' (Invoke-Api POST '/api/auth/register' $userLogin).Status 201
    Assert-That 'register duplicate = 409' (Invoke-Api POST '/api/auth/register' $userLogin).Status 409
    Assert-That 'weak password = 400' (Invoke-Api POST '/api/auth/register' @{ email = 'x@example.com'; password = '123' }).Status 400
    Assert-That 'wrong password = 401' (Invoke-Api POST '/api/auth/login' @{ email = $userLogin.email; password = 'wrong-password' }).Status 401
    $user = (Invoke-Api POST '/api/auth/login' $userLogin).Json
    Assert-That 'register cannot choose role' $user.role 'User'
    $admin = (Invoke-Api POST '/api/auth/login' @{ email = 'admin@example.com'; password = 'Admin@12345' }).Json
    Assert-That 'admin role' $admin.role 'Admin'
    $a = $admin.accessToken; $u = $user.accessToken

    $parts = $u.Split('.'); $sig = $parts[2]; $first = if ($sig[0] -ceq 'A') { 'B' } else { 'A' }
    Assert-That 'tampered signature = 401' (Invoke-Api GET '/api/employees' $null "$($parts[0]).$($parts[1]).$first$($sig.Substring(1))").Status 401

    # --- Refresh token rotation and reuse detection
    $r1 = Invoke-Api POST '/api/auth/refresh' @{ refreshToken = $user.refreshToken }
    Assert-That 'refresh' $r1.Status 200
    Assert-That 'old refresh token reused = 401' (Invoke-Api POST '/api/auth/refresh' @{ refreshToken = $user.refreshToken }).Status 401
    Assert-That 'reuse revokes the whole session' (Invoke-Api POST '/api/auth/refresh' @{ refreshToken = $r1.Json.refreshToken }).Status 401
    $again = (Invoke-Api POST '/api/auth/login' $userLogin).Json
    Assert-That 'logout' (Invoke-Api POST '/api/auth/logout' @{ refreshToken = $again.refreshToken }).Status 204
    Assert-That 'refresh after logout = 401' (Invoke-Api POST '/api/auth/refresh' @{ refreshToken = $again.refreshToken }).Status 401

    # --- Departments
    $deptBody = @{ name = "$tag dept"; location = 'Surat' }
    Assert-That 'user cannot create = 403' (Invoke-Api POST '/api/departments' $deptBody $u).Status 403
    $d = Invoke-Api POST '/api/departments' $deptBody $a
    Assert-That 'create department' $d.Status 201
    $deptId = $d.Json.id
    Assert-That 'duplicate department = 409' (Invoke-Api POST '/api/departments' $deptBody $a).Status 409
    $e0 = Invoke-Api GET "/api/departments/$deptId" $null $u
    Assert-That 'empty department' "$($e0.Status) $(@($e0.Json.employees).Count)" '200 0'
    Assert-That 'update department' (Invoke-Api PUT "/api/departments/$deptId" @{ name = "$tag dept"; location = 'Vadodara' } $a).Status 204
    Assert-That 'missing department = 404' (Invoke-Api GET '/api/departments/999999' $null $u).Status 404

    # --- Employees CRUD
    $new = @{ firstName = 'Test'; lastName = '100%_Real'; email = "$tag.a@example.com"; salary = 1000.55; hireDate = '2024-02-29'; departmentId = $deptId; managerId = 1 }
    $c = Invoke-Api POST '/api/employees' $new $a
    Assert-That 'create employee' $c.Status 201
    $id = $c.Json.id
    Assert-That 'Location header' ($c.Location -like "*/api/employees/$id") $true
    Assert-That 'joined names' "$($c.Json.departmentName)|$($c.Json.managerName)|$($c.Json.hireDate)" "$tag dept|Asha Mehta|2024-02-29"
    Assert-That 'duplicate email = 409' (Invoke-Api POST '/api/employees' $new $a).Status 409
    Assert-That 'invalid body = 400' (Invoke-Api POST '/api/employees' @{ firstName = '' } $a).Status 400
    $bad = $new.Clone(); $bad.email = "$tag.z@example.com"; $bad.departmentId = 999999
    Assert-That 'unknown department = 400' (Invoke-Api POST '/api/employees' $bad $a).Status 400

    $put = @{ firstName = 'Changed'; lastName = '100%_Real'; email = $new.email; hireDate = '2024-03-01'; departmentId = $deptId; managerId = $null; rowVersion = $c.Json.rowVersion }
    $p1 = Invoke-Api PUT "/api/employees/$id" $put $a
    Assert-That 'update' "$($p1.Status) $($p1.Json.firstName) $($p1.Json.hireDate) [$($p1.Json.managerId)]" '200 Changed 2024-03-01 []'
    Assert-That 'stale rowVersion = 409' (Invoke-Api PUT "/api/employees/$id" $put $a).Status 409
    $self = $put.Clone(); $self.rowVersion = $p1.Json.rowVersion; $self.managerId = $id
    Assert-That 'own manager = 400' (Invoke-Api PUT "/api/employees/$id" $self $a).Status 400

    # --- Salary change + history
    $s = Invoke-Api PATCH "/api/employees/$id/salary" @{ newSalary = 2000.33; rowVersion = $p1.Json.rowVersion } $a
    Assert-That 'change salary' "$($s.Status) $($s.Json.salary)" '200 2000.33'
    Assert-That 'stale salary change = 409' (Invoke-Api PATCH "/api/employees/$id/salary" @{ newSalary = 5; rowVersion = $p1.Json.rowVersion } $a).Status 409
    $h = Invoke-Api GET "/api/employees/$id/salary-history" $null $a
    Assert-That 'history (stale change left nothing)' "$(@($h.Json).Count) $($h.Json[0].oldSalary) $($h.Json[0].newSalary) $($h.Json[0].changedBy)" '1 1000.55 2000.33 admin@example.com'
    Assert-That 'history is UTC' ($h.Text -match '"changedAtUtc":"[^"]+Z"') $true

    # --- Bulk raise in a transaction: 5.55% of 2000.33 = 111.018... -> 111.02
    $second = $new.Clone(); $second.email = "$tag.b@example.com"; $second.firstName = 'Second'; $second.managerId = $id; $second.salary = 3000
    $c2 = Invoke-Api POST '/api/employees' $second $a
    Assert-That 'raise' (Invoke-Api POST "/api/departments/$deptId/salary-raise" @{ percent = 5.55 } $a).Json.employeesUpdated 2
    $after = (Invoke-Api GET "/api/employees/$id" $null $u).Json
    Assert-That 'raised salary' $after.salary '2111.35'
    Assert-That 'raise history = salary' (Invoke-Api GET "/api/employees/$id/salary-history" $null $a).Json[0].newSalary '2111.35'
    Assert-That 'raise with 3 decimals = 400' (Invoke-Api POST "/api/departments/$deptId/salary-raise" @{ percent = 1.234 } $a).Status 400

    # --- Search, sort, paging
    $q = Invoke-Api GET "/api/employees?departmentId=$deptId&sortBy=salary&sortDescending=true&page=1&pageSize=1" $null $u
    Assert-That 'paging' "$($q.Json.totalCount) $($q.Json.totalPages) $(@($q.Json.items).Count) $($q.Json.items[0].firstName)" '2 2 1 Second'
    Assert-That 'page 2' (Invoke-Api GET "/api/employees?departmentId=$deptId&sortBy=salary&sortDescending=true&page=2&pageSize=1" $null $u).Json.items[0].firstName 'Changed'
    Assert-That 'LIKE wildcards are escaped' (Invoke-Api GET "/api/employees?departmentId=$deptId&search=0%25_R" $null $u).Json.totalCount 2
    Assert-That 'wildcard is literal' (Invoke-Api GET "/api/employees?departmentId=$deptId&search=T%25t" $null $u).Json.totalCount 0
    Assert-That 'salary range' (Invoke-Api GET "/api/employees?departmentId=$deptId&minSalary=2111.35&maxSalary=2111.35" $null $u).Json.totalCount 1
    Assert-That 'SQL injection is harmless' (Invoke-Api GET "/api/employees?search=%27%3B%20DROP%20TABLE%20Users--&sortBy=Id%3BDROP" $null $u).Status 200
    Assert-That 'pageSize limit = 400' (Invoke-Api GET '/api/employees?pageSize=1000' $null $u).Status 400
    Assert-That 'one-to-many' (@((Invoke-Api GET "/api/departments/$deptId" $null $u).Json.employees.fullName) -join ',') 'Second 100%_Real,Changed 100%_Real'

    # --- Reports (seed data: 250000, 190000, 180000 x2 ...)
    $n = Invoke-Api GET '/api/reports/nth-highest-salary?n=3' $null $u
    Assert-That 'third highest with tie' (@($n.Json.fullName) -join ',') 'Vikram Rao,Neha Sharma'
    Assert-That 'n too large = empty' (Invoke-Api GET '/api/reports/nth-highest-salary?n=900' $null $u).Text '[]'
    $t = Invoke-Api GET '/api/reports/top-earners?perDepartment=2' $null $u
    Assert-That 'top earners keep ties' (@($t.Json | Where-Object departmentName -eq 'Sales' | ForEach-Object { "$($_.fullName):$($_.salaryRank)" }) -join ',') 'Dev Kapoor:1,Isha Verma:2,Manish Kumar:2'
    $sum = Invoke-Api GET '/api/reports/department-summary' $null $u
    $sales = $sum.Json | Where-Object departmentName -eq 'Sales'; $res = $sum.Json | Where-Object departmentName -eq 'Research'
    Assert-That 'summary' "$($sales.employeeCount) $([double]$sales.totalSalary) $([math]::Round($sales.averageSalary,2)) $([double]$sales.highestSalary) / $($res.employeeCount)" "3 280000 $([math]::Round(93333.33,2)) 130000 / 0"

    # --- Deletes
    Assert-That 'manager with reports = 409' (Invoke-Api DELETE "/api/employees/$id" $null $a).Status 409
    Assert-That 'user cannot delete = 403' (Invoke-Api DELETE "/api/employees/$($c2.Json.id)" $null $u).Status 403
    Assert-That 'soft delete' (Invoke-Api DELETE "/api/employees/$($c2.Json.id)" $null $a).Status 204
    Assert-That 'deleted = 404' (Invoke-Api GET "/api/employees/$($c2.Json.id)" $null $u).Status 404
    Assert-That 'email reusable after delete' (Invoke-Api POST '/api/employees' $second $a).Status 201
    Assert-That 'department with employees = 409' (Invoke-Api DELETE "/api/departments/$deptId" $null $a).Status 409
    $tmp = Invoke-Api POST '/api/departments' @{ name = "$tag empty"; location = 'X' } $a
    Assert-That 'delete empty department' (Invoke-Api DELETE "/api/departments/$($tmp.Json.id)" $null $a).Status 204
}
finally {
    # Remove only rows carrying this run's unique tag.
    $cn = New-Object System.Data.SqlClient.SqlConnection "Data Source=$Server;Initial Catalog=$Database;Integrated Security=True;Encrypt=True;TrustServerCertificate=True"
    $cn.Open(); $cmd = $cn.CreateCommand()
    $cmd.CommandText = @'
SET QUOTED_IDENTIFIER ON;
DELETE h FROM dbo.SalaryHistories h JOIN dbo.Employees e ON e.Id = h.EmployeeId WHERE e.Email LIKE @t + '.%';
SELECT COUNT(*) FROM dbo.Employees WHERE Email LIKE @t + '.%' AND IsDeleted = 1;
UPDATE dbo.Employees SET ManagerId = NULL WHERE Email LIKE @t + '.%';
DELETE FROM dbo.Employees WHERE Email LIKE @t + '.%';
DELETE FROM dbo.Departments WHERE Name LIKE @t + ' %';
DELETE FROM dbo.Users WHERE Email = @t + '@example.com';
'@
    [void]$cmd.Parameters.AddWithValue('@t', $tag); $soft = $cmd.ExecuteScalar(); $cn.Dispose()
}
Assert-That 'soft-deleted row was kept' $soft 1
Write-Host "$Database : $script:passed passed, $script:failed failed"
exit [int]($script:failed -gt 0)
