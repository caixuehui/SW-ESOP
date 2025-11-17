Param(
    [string]$ProcessTypePreference = "SJ" # 可选: SJ/HJ/DPH
)

$ErrorActionPreference = 'Stop'
$base = "http://localhost:5000"

function PostJson($path, $obj) {
    $json = $obj | ConvertTo-Json -Depth 6
    return Invoke-RestMethod -Uri ($base + $path) -Method Post -ContentType 'application/json' -Body $json
}
function GetJson($path) {
    return Invoke-RestMethod -Uri ($base + $path) -Method Get
}

Write-Host "[seed] 获取设备列表..." -ForegroundColor Cyan
$devices = GetJson "/api/admin/devices"
if (-not $devices -or $devices.Count -eq 0) { throw "没有设备可用，请先在注册页或数据库中创建设备" }
$device = $devices | Where-Object { $_.processType -eq $ProcessTypePreference } | Select-Object -First 1
if (-not $device) { $device = $devices | Select-Object -First 1 }
$deviceCode = $device.deviceCode
Write-Host "[seed] 选择设备: $($device.processType) $deviceCode" -ForegroundColor Green

# 文档与版本准备
$now = Get-Date
$suffix = $now.ToString('yyyyMMddHHmmss')
$docDefs = @(
    @{ Type='SOP';        Code=("SOP-" + $suffix);        Name='SOP 标准作业指导书';     Path='/content/docs/SOP/sample.pdf' },
    @{ Type='TECH_CARD';  Code=("TC-" + $suffix);         Name='工艺卡';                  Path='/content/docs/TECH_CARD/sample.pdf' },
    @{ Type='MOULD_CARD'; Code=("MC-" + $suffix);         Name='成型工艺卡';              Path='/content/docs/MOULD_CARD/sample.pdf' },
    @{ Type='INSPECT';    Code=("INSP-" + $suffix);       Name='设备点检表';              Path='/content/docs/INSPECT/sample.pdf' }
)

$docIds = @{}
foreach ($d in $docDefs) {
    Write-Host "[seed] 创建文档: $($d.Type) $($d.Code)" -ForegroundColor Cyan
    $docId = PostJson "/api/admin/documents" @{ docType=$d.Type; code=$d.Code; name=$d.Name; currentVersion=1 }
    $docIds[$d.Type] = $docId
    # 计算文件大小
    $filePath = Join-Path $PSScriptRoot ($d.Path -replace '^/content','Content')
    $size = (Get-Item $filePath).Length
    Write-Host "[seed] 添加版本 V1 -> $($d.Path) ($size bytes)" -ForegroundColor DarkCyan
    $versionId = PostJson ("/api/admin/documents/" + $docId + "/versions") @{ documentId=$docId; version=1; sha256=''; filePath=$d.Path; fileSize=$size; eTag='' }
}

# 创建今日工单
$wo1Code = "MO-" + $now.ToString('yyyyMMdd') + "-0001"
$wo2Code = "MO-" + $now.ToString('yyyyMMdd') + "-0002"
Write-Host "[seed] 创建工单: $wo1Code (producing)" -ForegroundColor Cyan
$wo1 = PostJson "/api/admin/workorders" @{
    code=$wo1Code; scheduleTime=([DateTime]::Today.AddHours(8)).ToString('o');
    productCode='P-10001'; productName='演示产品 A'; productModel='M-100'; moldModel='MD-20';
    planQty=300; status='producing'; deviceCode=$deviceCode
}
Write-Host "[seed] 创建工单: $wo2Code (planned)" -ForegroundColor Cyan
$wo2 = PostJson "/api/admin/workorders" @{
    code=$wo2Code; scheduleTime=([DateTime]::Today.AddHours(10)).ToString('o');
    productCode='P-20002'; productName='演示产品 B'; productModel='M-200'; moldModel='MD-30';
    planQty=180; status='planned'; deviceCode=$deviceCode
}

# 关联文档（SOP/TECH_CARD）
Write-Host "[seed] 关联工单文档 (WO1)" -ForegroundColor Cyan
PostJson ("/api/admin/workorders/" + $wo1 + "/documents") @{ documentId=$docIds['SOP']; docType='SOP'; versionRequired=1 } | Out-Null
PostJson ("/api/admin/workorders/" + $wo1 + "/documents") @{ documentId=$docIds['TECH_CARD']; docType='TECH_CARD'; versionRequired=1 } | Out-Null

Write-Host "[seed] 关联工单文档 (WO2)" -ForegroundColor Cyan
PostJson ("/api/admin/workorders/" + $wo2 + "/documents") @{ documentId=$docIds['SOP']; docType='SOP'; versionRequired=1 } | Out-Null
PostJson ("/api/admin/workorders/" + $wo2 + "/documents") @{ documentId=$docIds['INSPECT']; docType='INSPECT'; versionRequired=1 } | Out-Null

Write-Host "[seed] 完成。设备: $deviceCode, 工单: $wo1, $wo2, 文档: $($docIds.Values -join ', ')" -ForegroundColor Green
