# Only exercise local parsing and preview commands. No UI, user credentials or network.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Executable)
$ErrorActionPreference='Stop'
$saved=$env:SKYDIVE_LANG
$inputText='Read order 007 / 주문 번호 007과 이모지 🙂'
try {
    $outputs=@{}
    foreach ($lang in 'en','ko') {
        $env:SKYDIVE_LANG=$lang
        $help=(& $Executable --help | ConvertFrom-Json)
        if ($LASTEXITCODE -ne 0 -or !$help.usage -or !$help.note) {throw "Help failed for $lang"}
        $err=(& $Executable run --timeout invalid | ConvertFrom-Json)
        if ($LASTEXITCODE -ne 1 -or $err.kind -ne 'usage' -or !$err.error -or $err.submitted -ne $false) {
            throw "Unexpected invalid argument result for $lang"
        }
        foreach($text in $help.note,$help.frame,$help.plan,$help.file,$help.capture_only,$err.error){
            if (($text -match '[가-힣]') -ne ($lang -eq 'ko')) {throw "Language mismatch for $lang"}
        }
        $reply=& $Executable run --format json --dry-run $inputText | ConvertFrom-Json
        if ($LASTEXITCODE -ne 0 -or $reply.submitted -ne $false -or !$reply.request.StartsWith($inputText)) {
            throw "Wrong preview for $lang"
        }
        $outputs[$lang]=$reply.request
        $preview=& $Executable frame --capture-only --dry-run vmconnect | ConvertFrom-Json
        if ($LASTEXITCODE -ne 0 -or $preview.submitted -ne $false -or !$preview.capture_only -or $preview.request -or $preview.path) {
            throw "Unexpected capture-only preview for $lang"
        }
    }
    if ($outputs.en -cne $outputs.ko) { throw 'The language changed the submitted instructions.' }
    Write-Output 'PASS: English and Korean help, errors, and identical bilingual previews.'
} finally {
    $env:SKYDIVE_LANG=$saved
}
