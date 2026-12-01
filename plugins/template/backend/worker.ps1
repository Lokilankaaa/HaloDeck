param()
$ErrorActionPreference = "Stop"
[Console]::InputEncoding  = [System.Text.UTF8Encoding]::new($false)
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)

$dataDir = if ($env:HALODECK_PLUGIN_DATA_DIR) { $env:HALODECK_PLUGIN_DATA_DIR } else { Join-Path $env:TEMP "halodeck_template_data" }
New-Item -ItemType Directory -Force -Path $dataDir | Out-Null

function Send-Json([hashtable]$Payload) {
    $line = ($Payload | ConvertTo-Json -Compress -Depth 8)
    [Console]::Out.WriteLine($line)
    [Console]::Out.Flush()
}

function Send-Event([string]$Name, $Data) {
    Send-Json @{
        jsonrpc = "2.0"
        method  = "event"
        params  = @{
            name = $Name
            data = $Data
        }
    }
}

[Console]::Error.WriteLine("[template-worker] started pid=$PID dataDir=$dataDir")

while ($null -ne ($line = [Console]::In.ReadLine())) {
    $line = $line.TrimStart([char]0xFEFF).Trim()
    if ([string]::IsNullOrWhiteSpace($line)) { continue }
    $req = $null
    try {
        $req = $line | ConvertFrom-Json
        $id = $req.id
        $method = [string]$req.method
        $p = $req.params

        switch ($method) {
            "ping" {
                Send-Event "progress" @{ percent = 100; text = "pong" }
                Send-Json @{
                    jsonrpc = "2.0"
                    id      = $id
                    result  = @{
                        pong      = $true
                        workerPid = $PID
                        echo      = if ($p -and $p.message) { [string]$p.message } else { "" }
                        timestamp = (Get-Date).ToString("o")
                    }
                }
            }
            default {
                Send-Json @{
                    jsonrpc = "2.0"
                    id      = $id
                    error   = @{ code = -32601; message = "Method not found: $method" }
                }
            }
        }
    } catch {
        [Console]::Error.WriteLine("[template-worker] error: $($_.Exception.Message)")
        $errId = if ($req -and $null -ne $req.id) { $req.id } else { $null }
        Send-Json @{
            jsonrpc = "2.0"
            id      = $errId
            error   = @{ code = -32000; message = $_.Exception.Message }
        }
    }
}
