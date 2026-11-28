param(
    [string]$Servidor = '(localdb)\MSSQLLocalDB',
    [string]$Base = 'VetSurDemo',
    [string]$Destino = (Join-Path $env:LOCALAPPDATA 'VetSur\Respaldos'),
    [TimeSpan]$Hora = '19:00'
)

$ErrorActionPreference = 'Stop'
if ($Hora -lt [TimeSpan]::Zero -or $Hora -ge [TimeSpan]::FromDays(1)) {
    throw 'La hora debe estar comprendida en un dia.'
}

if ($Base -notmatch '^VetSur[A-Za-z0-9_]{0,65}$' -or $Servidor.Contains('"')) {
    throw 'Revisa el nombre del catalogo o del servidor.'
}

$tarea = 'VetSur - Respaldo diario'
$usuario = [Security.Principal.WindowsIdentity]::GetCurrent().Name
$sqlcmd = (Get-Command sqlcmd.exe -CommandType Application | Select-Object -First 1).Source
$script = Join-Path $PSScriptRoot 'Respaldo-VetSur.ps1'
$carpeta = [IO.Directory]::CreateDirectory($Destino).FullName
$registro = Join-Path $carpeta 'respaldo.log'
$powershell = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
$argumentos = '-NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -File "{0}" -Servidor "{1}" -Base "{2}" -Destino "{3}" -Sqlcmd "{4}" -Registro "{5}"' -f
    $script, $Servidor, $Base, $carpeta, $sqlcmd, $registro
$accion = New-ScheduledTaskAction -Execute $powershell -Argument $argumentos
$gatillo = New-ScheduledTaskTrigger -Daily -At ([DateTime]::Today.Add($Hora))
$principal = New-ScheduledTaskPrincipal -UserId $usuario -LogonType Interactive
$opciones = @{
    StartWhenAvailable = $true
    AllowStartIfOnBatteries = $true
    DontStopIfGoingOnBatteries = $true
    MultipleInstances = 'IgnoreNew'
    ExecutionTimeLimit = New-TimeSpan -Hours 1
    RestartCount = 2
    RestartInterval = New-TimeSpan -Minutes 15
}
$ajustes = New-ScheduledTaskSettingsSet @opciones
$registroTarea = @{
    TaskName = $tarea
    Action = $accion
    Trigger = $gatillo
    Principal = $principal
    Settings = $ajustes
    Description = 'Copia completa verificada de VetSur con retencion de 30 dias.'
    Force = $true
}
Register-ScheduledTask @registroTarea
