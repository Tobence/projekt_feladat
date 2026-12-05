$ErrorActionPreference = 'Stop'

Push-Location -LiteralPath $PSScriptRoot
$exitCode = 1

try {
    dotnet run --project .\DocReviewer.Api\DocReviewer.Api.csproj
    $exitCode = $LASTEXITCODE
}
finally {
    Pop-Location
}

exit $exitCode
