# Agent hook. Never evaluate the submitted command. Native git pre-commit checks the final index.
$ErrorActionPreference='Stop'
try {
    $event=[Console]::In.ReadToEnd() | ConvertFrom-Json -Depth 30
    if ($event.hook_event_name -and $event.hook_event_name -ne 'PreToolUse') {exit 0}
    if ($event.tool_name -notin @('Bash','PowerShell','exec_command','shell_command')) {exit 0}
    $command=[string]$event.tool_input.command
    if (!$command) {$command=[string]$event.tool_input.cmd}
    # Accept git.exe, git -C <path>, git -c name=value and compound shell commands.
    $pattern='(?im)(?:^|[\s;&|()])(?:["'']?(?:[^\r\n;&|]*[\\/])?git(?:\.exe)?["'']?)\s+(?:(?:-C|-c|--git-dir|--work-tree|--config-env)(?:=|\s+)(?:"[^"]*"|''[^'']*''|[^\s;&|]+)\s+|--[a-z-]+\s+)*commit(?=\s|$|[;&|])'
    if (![regex]::IsMatch($command,$pattern,[Text.RegularExpressions.RegexOptions]::None,[TimeSpan]::FromMilliseconds(300))) {exit 0}
    & "$PSScriptRoot/check-staged.ps1" -Source Agent | ForEach-Object {[Console]::Error.WriteLine($_)}
    exit 0
} catch {
    [Console]::Error.WriteLine("Commit blocked. $($_.Exception.Message)")
    exit 2
}
