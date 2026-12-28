[CmdletBinding(DefaultParameterSetName='Run')]
param(
    [Parameter(ParameterSetName='Run')][switch]$TenMinutes,
    [Parameter(Mandatory,ParameterSetName='Read')][string]$Report
)
$ErrorActionPreference='Stop'
if($PSCmdlet.ParameterSetName -eq 'Run'){
    $exe=Join-Path $PSScriptRoot 'release\FloatTranslate.exe'
    if(!(Test-Path -LiteralPath $exe)){throw '請先編譯 release\FloatTranslate.exe'}
    $mode=if($TenMinutes){'--ten-minutes'}else{'--endurance'}
    $name=if($TenMinutes){'ten'}else{'endurance'}
    $file=Join-Path $PSScriptRoot "build\$name\metrics.csv"
    Write-Host "開始測試。請保持電腦喚醒，原始數據在 $file"
    $p=Start-Process -FilePath $exe -ArgumentList "--measure $mode" -PassThru -WindowStyle Hidden -Wait
    if($p.ExitCode -eq 2){throw '目前已有一個量測程序在執行。'}
    if($p.ExitCode -ne 0){throw "耐久測試未完成，退出碼 $($p.ExitCode)"}
}else{
    $file=$Report
}
$rows=Import-Csv -LiteralPath $file
$names='CPU (%)','工作集 (MiB)','私有記憶體 (MiB)','受控記憶體 (MiB)','GDI','USER','控制代碼'
$fields='cpu_pct','working_MiB','private_MiB','managed_MiB','gdi','user','handles'
foreach($phase in 'idle','hidden'){
    $data=@($rows|Where-Object phase -eq $phase)
    if(!$data.Count){continue}
    for($i=0;$i -lt $fields.Count;$i++){
        $key=$fields[$i]
        $values=@($data|ForEach-Object {[double]::Parse($_.$key,[Globalization.CultureInfo]::InvariantCulture)})
        $summary=$values|Measure-Object -Minimum -Maximum -Average
        [PSCustomObject]@{
            '狀態' = if($phase -eq 'idle'){'待機'}else{'隱藏'}
            '項目' = $names[$i]
            '樣本' = $data.Count
            '最小' = $summary.Minimum
            '最大' = $summary.Maximum
            '平均' = [Math]::Round($summary.Average,4)
            '首末差' = [Math]::Round(($values[-1]-$values[0]),4)
        }
    }
}
