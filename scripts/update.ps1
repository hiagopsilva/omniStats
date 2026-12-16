param([string]$Port = "COM9")
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
$serial = $null
try {
    if ((git branch --show-current) -ne 'main') { throw 'Use a branch main.' }
    if (git status --porcelain) { throw 'Existem alteracoes locais. Salve-as antes de atualizar.' }
    git fetch origin main
    if ($LASTEXITCODE -ne 0) { throw 'Falha ao consultar atualizacoes.' }
    $local = git rev-parse HEAD
    $remote = git rev-parse origin/main
    if ($local -eq $remote) { Write-Host 'OmniStats ja esta atualizado.'; return }
    git merge-base --is-ancestor HEAD origin/main
    if ($LASTEXITCODE -ne 0) { throw 'Historico divergente; atualize manualmente.' }

    $serial = New-Object System.IO.Ports.SerialPort($Port,115200)
    $serial.NewLine = [string][char]10
    $serial.WriteTimeout = 1000
    $serial.DtrEnable = $false
    $serial.RtsEnable = $false
    $serial.Open()
    Start-Sleep -Milliseconds 1500

    function Send-UpdateStatus {
        try { $serial.WriteLine('{"version":1,"status":"updating"}') }
        catch { Write-Warning "Nao foi possivel enviar o aviso: $_" }
    }
    function Invoke-UpdateStep([string]$File, [string[]]$Arguments) {
        Send-UpdateStatus
        $process = Start-Process -FilePath $File -ArgumentList $Arguments -WorkingDirectory $root -NoNewWindow -PassThru
        try {
            while (-not $process.WaitForExit(1000)) { Send-UpdateStatus }
            if ($process.ExitCode -ne 0) { throw "$File falhou: codigo $($process.ExitCode)." }
        } finally {
            if (-not $process.HasExited) { $process.WaitForExit() }
            $process.Dispose()
        }
    }
    Invoke-UpdateStep 'git' @('merge','--ff-only','origin/main')
    Invoke-UpdateStep 'dotnet' @('build','apps/desktop','-c','Release')
    Write-Host 'Atualizacao concluida. Inicie o OmniStats novamente.'
} finally {
    if ($null -ne $serial) { $serial.Dispose() }
    Pop-Location
}
