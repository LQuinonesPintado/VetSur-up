param(
    [string]$Servidor = '(localdb)\MSSQLLocalDB',
    [string]$Base = 'VetSurDemo',
    [Parameter(Mandatory)][string]$Destino,
    [string]$Sqlcmd = 'sqlcmd',
    [string]$Registro
)

$ErrorActionPreference = 'Stop'
if ($Base -notmatch '^VetSur[A-Za-z0-9_]{0,65}$') {
    throw 'Usa el nombre del catálogo VetSur indicado en la configuración.'
}
$directorio = [System.IO.Directory]::CreateDirectory($Destino).FullName
$nombre = '{0}-{1}.bak' -f $Base, (Get-Date -Format yyyyMMdd-HHmmssfff)
$ruta = Join-Path $directorio $nombre
$temporal = "$ruta.partial"
$rutaSql = $temporal.Replace("'", "''")
$sql = "BACKUP DATABASE [$Base] TO DISK=N'$rutaSql' WITH COPY_ONLY, CHECKSUM; RESTORE VERIFYONLY FROM DISK=N'$rutaSql' WITH CHECKSUM;"

function EscribirRegistro([string]$Mensaje) {
    if ($Registro) {
        Add-Content -LiteralPath $Registro -Encoding UTF8 -Value ('{0:o} {1}' -f [DateTimeOffset]::Now, $Mensaje)
    }
}

try {
    $salida = & $Sqlcmd -S $Servidor -E -b -l 15 -Q $sql 2>&1
    $codigo = $LASTEXITCODE
    $salida | Write-Output
    if ($codigo -ne 0) { throw "Fallo el respaldo o su verificacion para $Base. $($salida -join ' ')" }
    Move-Item -LiteralPath $temporal -Destination $ruta

    $patron = '^' + [regex]::Escape($Base) + '-\d{8}-\d{9}\.bak$'
    Get-ChildItem -LiteralPath $directorio -File -Filter "$Base-*.bak" |
        Where-Object { $_.Name -match $patron -and $_.LastWriteTimeUtc -lt [DateTime]::UtcNow.AddDays(-30) } |
        ForEach-Object { Remove-Item -LiteralPath $_.FullName }

    EscribirRegistro "OK $Base $ruta"
    Write-Output $ruta
}
catch {
    if (Test-Path -LiteralPath $temporal -PathType Leaf) {
        Remove-Item -LiteralPath $temporal -ErrorAction SilentlyContinue
    }
    EscribirRegistro "ERROR ${Base}: $($_.Exception.Message)"
    throw
}
