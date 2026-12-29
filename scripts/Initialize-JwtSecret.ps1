$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '../PracticumEventManagement/PracticumEventManagement.csproj'

$exists = dotnet user-secrets list --project $project | Select-String -Pattern '^\s*Jwt:Secret\s*=' | Measure-Object
if ($LASTEXITCODE -ne 0) { throw 'Unable to read User Secrets.' }
if ($exists.Count -gt 0) {
    Write-Host 'Jwt:Secret already exists. No changes made.'
    return
}

$bytes = New-Object byte[] 32
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
try {
    $rng.GetBytes($bytes)
    @{ 'Jwt:Secret' = [Convert]::ToBase64String($bytes) } |
        ConvertTo-Json -Compress |
        dotnet user-secrets set --project $project
    if ($LASTEXITCODE -ne 0) { throw 'Unable to save Jwt:Secret.' }
    Write-Host 'Jwt:Secret saved for Development.'
}
finally {
    $rng.Dispose()
    [Array]::Clear($bytes, 0, $bytes.Length)
}
