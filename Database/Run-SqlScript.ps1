<#  Runs a .sql file containing GO separators (handy when sqlcmd / SSMS is not available).
    Example:  .\Database\Run-SqlScript.ps1 .\Database\01_DbFirst_Schema.sql               #>
param(
    [Parameter(Mandatory)][string]$File,
    [string]$Server = 'DESKTOP-IH7P6BT\SQLEXPRESS',
    [switch]$ShowResults
)
$ErrorActionPreference = 'Stop'
$sql = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $File).Path)
$connection = New-Object System.Data.SqlClient.SqlConnection "Data Source=$Server;Integrated Security=True;Encrypt=True;TrustServerCertificate=True"
$connection.Open()
try {
    # GO is not T-SQL: it is a batch separator understood by the client tools.
    foreach ($batch in [regex]::Split($sql, '(?im)^\s*GO\s*$')) {
        if (-not $batch.Trim()) { continue }
        $command = $connection.CreateCommand()
        $command.CommandText = $batch
        $data = New-Object System.Data.DataSet
        [void](New-Object System.Data.SqlClient.SqlDataAdapter $command).Fill($data)
        if ($ShowResults) { foreach ($t in $data.Tables) { $t | Format-Table -AutoSize | Out-String -Width 200 } }
    }
    Write-Host "OK: $File"
}
finally { $connection.Dispose() }
