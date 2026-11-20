param(
    [string]$Servidor = '(localdb)\MSSQLLocalDB',
    [string]$Base = 'VetSurDemo',
    [Parameter(Mandatory)][string]$Destino
)

$ErrorActionPreference = 'Stop'
if ($Base -notmatch '^VetSur[A-Za-z0-9_]{0,65}$') {
    throw 'Usa el nombre del catálogo VetSur indicado en la configuración.'
}
$directorio = [System.IO.Directory]::CreateDirectory($Destino).FullName
$nombre = '{0}-{1}.bak' -f $Base, (Get-Date -Format yyyyMMdd-HHmmssfff)
$ruta = Join-Path $directorio $nombre
$rutaSql = $ruta.Replace("'", "''")
$sql = "BACKUP DATABASE [$Base] TO DISK=N'$rutaSql' WITH COPY_ONLY, CHECKSUM; RESTORE VERIFYONLY FROM DISK=N'$rutaSql' WITH CHECKSUM;"
& sqlcmd -S $Servidor -E -b -Q $sql
if ($LASTEXITCODE -ne 0) { throw "Falló el respaldo o su verificación para $Base." }
$patron = '^' + [regex]::Escape($Base) + '-\d{8}-\d{9}\.bak$'
Get-ChildItem -LiteralPath $directorio -File -Filter "$Base-*.bak" |
    Where-Object { $_.Name -match $patron -and $_.LastWriteTimeUtc -lt [DateTime]::UtcNow.AddDays(-30) } |
    ForEach-Object { Remove-Item -LiteralPath $_.FullName }
Write-Output $ruta
