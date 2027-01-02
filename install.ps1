# Lenovo Xiaoxin Pad Pro GT 11.1 / Yoga Tab (TB710FU) One UI 9.0 (Release v2.2.1) CLI EDL Installer
# 일반 사용자는 같은 폴더의 TB710FU_OneUI9_Tool.exe (v2.2.1 그래픽 도구)를 권장합니다.
# PowerShell 명령줄 설치를 선호하는 사용자를 위한 예비 설치 스크립트입니다.
#
# ★ 주의 1: ZUXOS 1.5.04.445 / 1.5.04.470 이후 공식 정식 키 abl_a 잠금 기기는 사전 검사에서 자동 차단됩니다.
# ★ 주의 2: 순정 ZUI 및 기존 v1.0~v1.3에서 처음 넘어올 때는 반드시 초기화(기본값 WIPE)로 설치하세요!
#           (기존 v2.0/v2.1/v2.2 사용자는 -NoWipe 데이터 유지 업그레이드 가능!)
#
# 사용법 (PowerShell):
#   powershell -ExecutionPolicy Bypass -File install.ps1 -CheckOnly                      # 사전 안전 검사만 수행 (기기 변경 없음)
#   powershell -ExecutionPolicy Bypass -File install.ps1                                 # PRC + 순정(비루팅) + 첫 부팅 자동 초기화 (기본값)
#   powershell -ExecutionPolicy Bypass -File install.ps1 -NoWipe                         # 기존 v2.0/v2.1/v2.2 계열에서 데이터 유지 업그레이드 / 루팅 전환
#   powershell -ExecutionPolicy Bypass -File install.ps1 -RootMode KSU                   # KernelSU Next v3.4.2 루팅 포함 설치
#   powershell -ExecutionPolicy Bypass -File install.ps1 -Region ROW                     # 글로벌 정발판(ROW) 하드웨어
#
param(
    [string]$Port,
    [switch]$NoWipe,
    [switch]$CheckOnly,
    [ValidateSet('PRC', 'ROW')][string]$Region = 'PRC',
    [ValidateSet('NoRoot', 'KSU')][string]$RootMode = 'NoRoot'
)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$images = Join-Path $here 'images'
$work = Join-Path $here 'work'
New-Item -ItemType Directory -Force $work | Out-Null

function Say($m) { Write-Host $m }
function Fail($m) { Write-Host "중단: $m" -ForegroundColor Red; exit 1 }

# ---- 1. EDL 도구 확인 ----
$edl = Join-Path $here 'tools\edl'
$fh = "$edl\fh_loader.exe"; $sahara = "$edl\QSaharaServer.exe"; $loader = "$edl\xbl_s_devprg_ns.melf"
if (-not ((Test-Path $fh) -and (Test-Path $sahara) -and (Test-Path $loader))) {
    Fail "tools\edl 폴더에 EDL 도구가 없습니다."
}
$Region = $Region.ToUpper()
Say "=== TB710FU One UI 9.0 (Release v2.2.1 / Android 17 Base) CLI 설치 프로그램 (지역: $Region / 루팅: $RootMode) ==="

# ---- 2. 부팅 변형(NoRoot / KSU) 준비 및 이미지 무결성 검사 (SHA256) ----
$sums = @{}
foreach ($line in Get-Content (Join-Path $here 'SHA256SUMS.txt')) {
    if ($line -match '^([0-9a-fA-F]{64})\s+\*?(.+)$') {
        $sums[$Matches[2].Trim().Replace('\', '/')] = $Matches[1].ToUpper()
    }
}

$bootFolder = if ($RootMode -eq 'KSU') { 'images_ksu' } else { 'images_noroot' }
$bootVariantDir = Join-Path $here $bootFolder
if (-not (Test-Path $bootVariantDir)) { Fail "$bootFolder 폴더가 없습니다. 패키지를 확인해 주세요." }
foreach ($bf in 'init_boot_a.img', 'vbmeta_a.img', 'vbmeta_a-prc.img') {
    $src = Join-Path $bootVariantDir $bf
    if (-not (Test-Path $src)) { Fail "부팅 파일 없음: $bootFolder\$bf" }
    Copy-Item $src (Join-Path $images $bf) -Force
    $k = "$bootFolder/$bf"
    if ($sums.ContainsKey($k)) { $sums[$bf] = $sums[$k] }
}
Say "부팅 모드 적용됨: $RootMode ($bootFolder)"

foreach ($t in 'fh_loader.exe', 'QSaharaServer.exe', 'xbl_s_devprg_ns.melf') {
    if ((Get-FileHash "$edl\$t" -Algorithm SHA256).Hash -ne $sums["tools/edl/$t"]) { Fail "EDL 도구 손상: tools\edl\$t" }
}
$planFile = Join-Path $here 'rawprogram-tb710-oneui9.xml'
[xml]$plan = Get-Content $planFile
if ($Region -eq 'PRC') {
    $swap = @{
        'dtbo_a.img' = 'dtbo_a-prc.img'
        'vendor_boot_a.img' = 'vendor_boot_a-prc.img'
        'vbmeta_a.img' = 'vbmeta_a-prc.img'
    }
    $n = 0
    foreach ($item in $plan.data.program) { if ($swap.ContainsKey($item.filename)) { $item.filename = $swap[$item.filename]; $n++ } }
    if ($n -ne 3) { Fail "rawprogram-tb710-oneui9.xml 에서 PRC 부팅 파일 3종 치환에 실패했습니다." }
    $planFile = Join-Path $work "rawprogram-prc-$($RootMode.ToLower()).xml"
    [IO.File]::WriteAllText($planFile, (($plan.OuterXml -replace '><', ">`n<") + "`n"), (New-Object Text.UTF8Encoding $false))
    Say "내수판 하드웨어(PRC)용 dtbo_a-prc.img / vendor_boot_a-prc.img / vbmeta_a-prc.img 적용됨."
}
if (-not $CheckOnly) {
    Say "16개 이미지 파일 무결성 확인 중 (1~2분 걸립니다)..."
    foreach ($item in $plan.data.program) {
        $f = Join-Path $images $item.filename
        if (-not (Test-Path $f)) { Fail "파일 없음: $($item.filename)" }
        $len = (Get-Item $f).Length
        if ($len -ne [int64]$item.num_partition_sectors * 4096) { Fail "크기 불일치: $($item.filename)" }
        $h = (Get-FileHash $f -Algorithm SHA256).Hash
        if ($h -ne $sums[$item.filename]) { Fail "파일 손상(SHA256 불일치): $($item.filename)" }
        Say ("  OK  {0}" -f $item.filename)
    }
} else {
    Say "사전 안전 검사 모드(-CheckOnly): EDL 도구 3종만 빠르게 확인했습니다."
}

# ---- 3. 9008 (EDL) 기기 연결 ----
function Install-EdlDriver {
    $inf = Join-Path $here 'tools\driver\Lenovo_ser.inf'
    if (-not (Test-Path $inf)) { Fail "9008 드라이버가 없습니다. tools\driver 폴더를 확인하세요." }
    Say "Qualcomm 9008 USB 드라이버를 설치합니다 (관리자 권한 창이 뜨면 '예')..."
    $p = Start-Process pnputil.exe -ArgumentList "/add-driver `"$inf`" /install" -Verb RunAs -Wait -PassThru -WindowStyle Hidden
    if ($p.ExitCode -ne 0 -and $p.ExitCode -ne 3010) { Fail "드라이버 설치 실패 (pnputil $($p.ExitCode))." }
    Say "드라이버 설치 완료."
}
if (-not $Port) {
    Say "태블릿을 9008(EDL) 모드로 연결하세요. 기다리는 중..."
    $driverTried = $false
    for ($k = 0; $k -lt 300 -and -not $Port; $k++) {
        $all = Get-CimInstance Win32_PnPEntity | Where-Object { $_.DeviceID -match 'VID_05C6&PID_9008' }
        $d = $all | Where-Object { $_.Name -match '\((COM\d+)\)' }
        if ($d) { $Port = [regex]::Match(@($d)[0].Name, 'COM\d+').Value; break }
        if ($all -and -not $driverTried) { $driverTried = $true; Install-EdlDriver; continue }
        Start-Sleep 2
    }
    if (-not $Port) { Fail "9008 장치가 COM 포트로 인식되지 않았습니다. 케이블과 USB 포트를 확인하세요." }
}
$ComPort = "\\.\$Port"
Say "연결 포트: $Port"
Set-Location $images
$s = & $sahara -p $ComPort -s "13:$loader" 2>&1 | Out-String
if ($s -notmatch 'Sahara protocol completed') {
    $nop = Join-Path $work 'ping.xml'
    [IO.File]::WriteAllText($nop, "<?xml version=`"1.0`" ?>`n<data>`n  <getsha256digest SECTOR_SIZE_IN_BYTES=`"4096`" num_partition_sectors=`"1`" physical_partition_number=`"0`" start_sector=`"9096`" />`n</data>`n", (New-Object Text.UTF8Encoding $false))
    $o = & $fh "--port=$ComPort" "--sendxml=$nop" "--search_path=$images" '--memoryname=ufs' '--noprompt' '--zlpawarehost=1' 2>&1 | Out-String
    if ($o -notmatch 'All Finished Successfully') { Fail "Sahara(로더 전송) 실패. 태블릿 전원을 완전히 끄고 볼륨(+)만 누른 채 다시 9008로 진입하세요." }
    Say "로더가 이미 실행 중입니다. 계속합니다."
}

function Send-Xml([string]$xml, [switch]$Read) {
    $a = @("--port=$ComPort", "--sendxml=$xml", "--search_path=$images", '--memoryname=ufs', '--noprompt', '--zlpawarehost=1')
    if ($Read) { $a += '--convertprogram2read' }
    $out = & $fh @a 2>&1 | Out-String
    if ($out -notmatch 'All Finished Successfully') { $out | Set-Content (Join-Path $work 'last-error.txt'); Fail "fh_loader 실패 ($xml). work\last-error.txt 참고." }
    return $out
}
function New-Xml([string]$name, [string[]]$lines) {
    $x = "<?xml version=`"1.0`" ?>`n<data>`n" + ($lines -join "`n") + "`n</data>`n"
    [IO.File]::WriteAllText((Join-Path $work $name), $x, (New-Object Text.UTF8Encoding $false))
    return (Join-Path $work $name)
}

# ---- 4. 기기 파티션 표 · 활성 슬롯 · 서명 키(abl_a 호환) · 롤백 인덱스 사전 안전 검사 ----
Remove-Item (Join-Path $images 'gpt-lun0.bin'), (Join-Path $images 'gpt-lun4.bin'), (Join-Path $images 'dev-vbmeta-sys.bin'), (Join-Path $images 'dev-vbmeta-main.bin'), (Join-Path $images 'dev-boot-tail.bin'), (Join-Path $images 'dev-boot-vb.bin') -ErrorAction SilentlyContinue
$x = New-Xml 'read-check.xml' @(
    '  <read SECTOR_SIZE_IN_BYTES="4096" file_sector_offset="0" filename="gpt-lun0.bin" num_partition_sectors="8" physical_partition_number="0" start_sector="0" />',
    '  <read SECTOR_SIZE_IN_BYTES="4096" file_sector_offset="0" filename="gpt-lun4.bin" num_partition_sectors="8" physical_partition_number="4" start_sector="0" />',
    '  <read SECTOR_SIZE_IN_BYTES="4096" file_sector_offset="0" filename="dev-vbmeta-sys.bin" num_partition_sectors="16" physical_partition_number="0" start_sector="4990344" />',
    '  <read SECTOR_SIZE_IN_BYTES="4096" file_sector_offset="0" filename="dev-vbmeta-main.bin" num_partition_sectors="16" physical_partition_number="4" start_sector="136634" />',
    '  <read SECTOR_SIZE_IN_BYTES="4096" file_sector_offset="0" filename="dev-boot-tail.bin" num_partition_sectors="1" physical_partition_number="4" start_sector="136581" />')
Send-Xml $x -Read | Out-Null

function Get-Gpt([string]$file) {
    $b = [IO.File]::ReadAllBytes($file)
    if ([Text.Encoding]::ASCII.GetString($b, 4096, 8) -ne 'EFI PART') { Fail "파티션 표를 읽지 못했습니다: $file" }
    $entLba = [BitConverter]::ToInt64($b, 4096 + 72); $n = [BitConverter]::ToUInt32($b, 4096 + 80); $sz = [BitConverter]::ToUInt32($b, 4096 + 84)
    $t = @{}
    for ($i = 0; $i -lt $n; $i++) {
        $o = [int]($entLba * 4096 + $i * $sz)
        if ($o + 128 -gt $b.Length) { break }
        $first = [BitConverter]::ToInt64($b, $o + 32); if ($first -eq 0) { continue }
        $name = [Text.Encoding]::Unicode.GetString($b, $o + 56, 72).TrimEnd([char]0)
        $t[$name] = [pscustomobject]@{ First = $first; Last = [BitConverter]::ToInt64($b, $o + 40); Attr = [BitConverter]::ToUInt64($b, $o + 48) }
    }
    return $t
}
function Read-U64BE([byte[]]$b, [int]$off) {
    $slice = $b[$off..($off + 7)]; [Array]::Reverse($slice)
    return [BitConverter]::ToUInt64($slice, 0)
}
function Get-AvbRollbackIndex([string]$file) {
    $b = [IO.File]::ReadAllBytes($file)
    if ($b.Length -lt 128 -or [Text.Encoding]::ASCII.GetString($b, 0, 4) -ne 'AVB0') { return -1 }
    return Read-U64BE $b 112
}
function Get-AvbPublicKeySha1([string]$file) {
    $b = [IO.File]::ReadAllBytes($file)
    if ($b.Length -lt 256 -or [Text.Encoding]::ASCII.GetString($b, 0, 4) -ne 'AVB0') { return '' }
    $authSz = [int64](Read-U64BE $b 12)
    $auxSz  = [int64](Read-U64BE $b 20)
    $pkOff  = [int64](Read-U64BE $b 64)
    $pkSz   = [int64](Read-U64BE $b 72)
    $absOff = 256 + $authSz + $pkOff
    if ($pkSz -le 0 -or ($absOff + $pkSz) -gt $b.Length) { return '' }
    $sha1 = [Security.Cryptography.SHA1]::Create()
    try {
        $h = $sha1.ComputeHash($b, [int]$absOff, [int]$pkSz)
        return ([BitConverter]::ToString($h) -replace '-', '').ToUpperInvariant()
    } finally { $sha1.Dispose() }
}

$g0 = Get-Gpt (Join-Path $images 'gpt-lun0.bin'); $g4 = Get-Gpt (Join-Path $images 'gpt-lun4.bin')
$devRI = Get-AvbRollbackIndex (Join-Path $images 'dev-vbmeta-sys.bin')
$devMainRI = Get-AvbRollbackIndex (Join-Path $images 'dev-vbmeta-main.bin')
$devMainKeySha1 = Get-AvbPublicKeySha1 (Join-Path $images 'dev-vbmeta-main.bin')
$devBootRI = [uint64]0
$btBytes = [IO.File]::ReadAllBytes((Join-Path $images 'dev-boot-tail.bin'))
if ($btBytes.Length -ge 64 -and [Text.Encoding]::ASCII.GetString($btBytes, $btBytes.Length - 64, 4) -eq 'AVBf') {
    $bVbOff = Read-U64BE $btBytes ($btBytes.Length - 64 + 20)
    if ($bVbOff -lt 100663296) {
        $bStartSec = 112006 + [int64][math]::Floor($bVbOff / 4096)
        $xb = New-Xml 'read-boot-vb.xml' @("  <read SECTOR_SIZE_IN_BYTES=`"4096`" file_sector_offset=`"0`" filename=`"dev-boot-vb.bin`" num_partition_sectors=`"2`" physical_partition_number=`"4`" start_sector=`"$bStartSec`" />")
        Send-Xml $xb -Read | Out-Null
        $bvb = [IO.File]::ReadAllBytes((Join-Path $images 'dev-boot-vb.bin'))
        $bRel = [int]($bVbOff % 4096)
        if ($bvb.Length -ge ($bRel + 128) -and [Text.Encoding]::ASCII.GetString($bvb, $bRel, 4) -eq 'AVB0') {
            $devBootRI = Read-U64BE $bvb ($bRel + 112)
        }
    }
}
$romRI = Get-AvbRollbackIndex (Join-Path $images 'vbmeta_system_a.img')
$romMainRI = Get-AvbRollbackIndex (Join-Path $images $(if ($Region -eq 'PRC') { 'vbmeta_a-prc.img' } else { 'vbmeta_a.img' }))
$romBootRI = [uint64]1736035200
Remove-Item (Join-Path $images 'gpt-lun0.bin'), (Join-Path $images 'gpt-lun4.bin'), (Join-Path $images 'dev-vbmeta-sys.bin'), (Join-Path $images 'dev-vbmeta-main.bin'), (Join-Path $images 'dev-boot-tail.bin'), (Join-Path $images 'dev-boot-vb.bin') -ErrorAction SilentlyContinue

$expect = @(
    @(0, 'super', 9608, 4990343), @(0, 'misc', 9096, 9351), @(0, 'vbmeta_system_a', 4990344, 4990359),
    @(4, 'boot_a', 112006, 136581), @(4, 'vbmeta_a', 136634, 136649), @(4, 'dtbo_a', 136650, 142793),
    @(4, 'vendor_boot_a', 281670, 306245), @(4, 'recovery_a', 313990, 339589), @(4, 'init_boot_a', 340102, 342149))
foreach ($e in $expect) {
    $t = if ($e[0] -eq 0) { $g0 } else { $g4 }
    $r = $t[$e[1]]
    if (-not $r) { Fail "파티션 $($e[1]) 이(가) 없습니다. TB710FU가 아닙니다." }
    if ($r.First -ne $e[2] -or $r.Last -ne $e[3]) { Fail "파티션 $($e[1]) 위치 불일치($($r.First)-$($r.Last)). 설치를 중단합니다." }
}
$aAct = ($g4['boot_a'].Attr -shr 50) -band 1; $bAct = if ($g4['boot_b']) { ($g4['boot_b'].Attr -shr 50) -band 1 } else { 0 }
Say "슬롯 상태: A active=$aAct, B active=$bAct"
if ($aAct -ne 1 -or $bAct -eq 1) { Fail "현재 B 슬롯이 활성입니다. A 슬롯 상태에서만 설치해야 합니다." }

$expectedTestKey = '2597C218AAE470A130F61162FEAAE70AFD97F011'
$lenovoProdKey   = '8FCB864F11F53ED11284615FB67685522085D3A2'
Say "vbmeta_a 서명 키 검사: 기기=$devMainKeySha1"
if ($devMainKeySha1 -ne $expectedTestKey) {
    try { Send-Xml (New-Xml 'reset.xml' @('  <power value="reset" />')) | Out-Null } catch {}
    if ($devMainKeySha1 -eq $lenovoProdKey) {
        Fail "ZUXOS 1.5.04.445/470+ 레노버 공식 정식 키 전용 abl_a가 감지되어 설치를 차단했습니다 (Corrupt 방지, 태블릿 자동 재부팅 완료). 1.5.04.428 이하 / 글로벌 .025 / LTBox 경유 등 테스트키 호환 abl_a 환경에서만 설치 가능합니다."
    }
    Fail "기기의 vbmeta_a 서명 키($devMainKeySha1)가 기준 테스트키($expectedTestKey)와 일치하지 않아 안전을 위해 차단했습니다 (태블릿 자동 재부팅 완료)."
}

Say "보안 버전(롤백 인덱스): vbmeta_a(기기=$devMainRI / 롬=$romMainRI), vbmeta_system_a(기기=$devRI / 롬=$romRI), boot_a(기기=$devBootRI / 롬=$romBootRI)"
if ($devMainRI -gt $romMainRI) {
    Fail "기기의 메인 vbmeta_a 롤백 인덱스($devMainRI)가 기준값($romMainRI)보다 높습니다! 안전을 위해 중단합니다."
}
if ($devRI -gt $romRI -or $devBootRI -gt $romBootRI) {
    Fail "기기의 롤백 인덱스(vbmeta_system_a=$devRI, boot_a=$devBootRI)가 기본값(vbmeta_system_a=$romRI, boot_a=$romBootRI)보다 높습니다! 자동 맞춤 서명이 지원되는 TB710FU_OneUI9_Tool.exe (v2.2.1) GUI 도구를 사용해 주세요."
}
Say "[OK] 기기 검증 완료 (TB710FU, A 슬롯, 테스트키 abl_a 호환, 롤백 안전, pvmfw_a 일괄 포함, 지역=$Region, 루팅=$RootMode)."
if ($CheckOnly) {
    try {
        Send-Xml (New-Xml 'reset.xml' @('  <power value="reset" />')) | Out-Null
        Say "사전 검사(-CheckOnly)만 완료했습니다. 기기에 아무것도 쓰지 않았으며 태블릿이 자동으로 재부팅됩니다."
    } catch {
        Say "사전 검사(-CheckOnly)만 완료했습니다. 기기에 아무것도 쓰지 않았습니다. (화면이 꺼져 있으면 케이블 분리 후 전원 15초 이상 눌러 재부팅하세요.)"
    }
    exit 0
}

# ---- 5. 이미지 기록 (16개 파티션) ----
Say "태블릿에 16개 파티션 기록 중 (약 8~10분 소요, 절대 케이블을 뽑지 마세요)..."
Send-Xml $planFile | Out-Null

# ---- 6. 기록 검증 (SHA256) ----
Say "기록된 16개 파티션 재검사 중..."
$lines = foreach ($item in $plan.data.program) {
    "  <getsha256digest SECTOR_SIZE_IN_BYTES=`"4096`" num_partition_sectors=`"$($item.num_partition_sectors)`" physical_partition_number=`"$($item.physical_partition_number)`" start_sector=`"$($item.start_sector)`" />"
}
$out = Send-Xml (New-Xml 'verify.xml' $lines)
$got = [regex]::Matches($out, "Digest ([0-9A-Fa-f]{64})") | ForEach-Object { $_.Groups[1].Value.ToUpper() }
$i = 0; $bad = 0
foreach ($item in $plan.data.program) {
    $ok = $got[$i] -eq $sums[$item.filename]
    if (-not $ok) { $bad++ }
    Say ("  {0}  {1}" -f $(if ($ok) { 'OK ' } else { 'BAD' }), $item.filename); $i++
}
if ($bad -or $got.Count -ne $plan.data.program.Count) { Fail "기록 검증 실패 $bad 개. 다시 실행하거나 레노버 공식 도구로 복구하세요." }

# ---- 7. 첫 부팅 자동 초기화 예약 ----
if (-not $NoWipe) {
    Remove-Item (Join-Path $images 'misc0.bin') -ErrorAction SilentlyContinue
    $x = New-Xml 'read-misc.xml' @('  <read SECTOR_SIZE_IN_BYTES="4096" file_sector_offset="0" filename="misc0.bin" num_partition_sectors="1" physical_partition_number="0" start_sector="9096" />')
    Send-Xml $x -Read | Out-Null
    $m = [IO.File]::ReadAllBytes((Join-Path $images 'misc0.bin'))
    for ($j = 0; $j -lt 2048; $j++) { $m[$j] = 0 }
    $cmd = [Text.Encoding]::ASCII.GetBytes('boot-recovery'); [Array]::Copy($cmd, 0, $m, 0, $cmd.Length)
    $rec = [Text.Encoding]::ASCII.GetBytes("recovery`n--wipe_data`n--reason=TB710FU_OneUI9_Release_v2.2.1`n"); [Array]::Copy($rec, 0, $m, 64, $rec.Length)
    [IO.File]::WriteAllBytes((Join-Path $images 'misc-wipe.bin'), $m)
    $x = New-Xml 'write-misc.xml' @('  <program SECTOR_SIZE_IN_BYTES="4096" num_partition_sectors="1" physical_partition_number="0" start_sector="9096" file_sector_offset="0" filename="misc-wipe.bin" sparse="false" />')
    Send-Xml $x | Out-Null
    Remove-Item (Join-Path $images 'misc0.bin'), (Join-Path $images 'misc-wipe.bin') -ErrorAction SilentlyContinue
    Say "첫 부팅 때 자동 초기화가 진행됩니다."
}

# ---- 8. 재부팅 ----
$x = New-Xml 'reset.xml' @('  <power value="reset" />')
Send-Xml $x | Out-Null
Say "설치 완료! 태블릿이 자동으로 재부팅됩니다. 첫 부팅은 약 3~5분 정도 걸릴 수 있습니다."
