param([string]$Skill = (Join-Path (Split-Path -Parent $PSScriptRoot) 'umbrella-lua'))

$ErrorActionPreference = 'Stop'
$tool = (Resolve-Path -LiteralPath (Join-Path $Skill 'scripts\luatool.exe')).Path
$utf8 = New-Object Text.UTF8Encoding($false)
$originalEncoding = [Console]::OutputEncoding
$previousRoaming = $env:APPDATA
$previousUpdate = $env:UMBRELLA_LUA_NO_UPDATE
$tempBase = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$testName = 'umbrella-tests-' + [Guid]::NewGuid().ToString('N')
$sandbox = Join-Path $tempBase $testName
$script:passed = 0

function Assert-Condition([bool]$Condition, [string]$Hint) {
    if (-not $Condition) { throw $Hint }
    $script:passed++
}

function Invoke-LuaTool([int]$ExpectedCode, [string[]]$Arguments) {
    $result = & $tool @Arguments
    $code = $LASTEXITCODE
    $text = $result -join [Environment]::NewLine
    Assert-Condition ($code -eq $ExpectedCode) "luatool $Arguments returned $code, expected $ExpectedCode. $text"
    return $text
}

function Write-Fixture([string]$File, [string]$Text) {
    [IO.File]::WriteAllText($File, $Text, $utf8)
}

function New-Installation([string]$Name) {
    $root = Join-Path $env:APPDATA $Name
    $data = Join-Path $root 'assets\data'
    [IO.Directory]::CreateDirectory($data) | Out-Null
    [IO.Directory]::CreateDirectory((Join-Path $root 'scripts')) | Out-Null
    Write-Fixture (Join-Path $data 'npc_abilities.json') '{"DOTAAbilities":{"spell_a":{"AbilityValues":{"radius":1}},"spell_b":{"AbilityValues":{"height":2}}}}'
    Write-Fixture (Join-Path $data 'items.json') '{"DOTAAbilities":{"item_demo":{}}}'
    Write-Fixture (Join-Path $data 'npc_units.json') '{"DOTAUnits":{}}'
    Write-Fixture (Join-Path $data 'npc_heroes.json') '{"DOTAHeroes":{}}'
    Write-Fixture (Join-Path $data 'neutral_items.json') '{"neutral_items":{}}'
    return $root
}

function Assert-Warning([string]$Text, [string]$Pattern) {
    Write-Fixture $bad $Text
    $report = Invoke-LuaTool 1 @('check', $bad, '--strict', '--json', '--explain') | ConvertFrom-Json
    Assert-Condition ($report.syntaxOk -and $report.exitCode -eq 1 -and ($report.warnings.message -match $Pattern)) "Missing diagnostic $Pattern"
}

function Assert-MigrationStops([string]$Text) {
    Write-Fixture $bad $Text
    $hash = (Get-FileHash -LiteralPath $bad).Hash
    $output = Invoke-LuaTool 1 @('migrate', $bad, '--backup', '--prefix', 'xx')
    Assert-Condition ($output -match 'STOPPED' -and (Get-FileHash -LiteralPath $bad).Hash -eq $hash -and !(Test-Path -LiteralPath "$bad.bak")) 'Rejected migration changed the input'
}

$required = @(
    'SKILL.md', 'references\api\db.md', 'references\api\Menu.md', 'references\api\Enums.md', 'references\api\Callbacks.md',
    'references\guides\luatool.md', 'references\guides\menu.md', 'references\guides\localization.md',
    'references\guides\game-data.md', 'references\guides\style.md', 'references\guides\pill.md', 'references\guides\runtime.md',
    'references\extended\README.md'
)
foreach ($file in $required) {
    if (!(Test-Path -LiteralPath (Join-Path $Skill $file) -PathType Leaf)) { throw "Incomplete package, missing $file" }
}

$references = (Resolve-Path -LiteralPath (Join-Path $Skill 'references')).Path
$signatures = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
$names = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
foreach ($doc in Get-ChildItem -LiteralPath (Join-Path $references 'api') -Filter '*.md' -File) {
    $inCode = $false
    foreach ($line in [IO.File]::ReadLines($doc.FullName)) {
        if ($line -match '^(```|~~~)') { $inCode = !$inCode; continue }
        if ($inCode -or $line -cnotmatch '^([\w.:]+)\(.*\)(?: -> .*)?$') { continue }
        if (!$signatures.Add($line)) { throw "Duplicate API signature in $($doc.Name): $line" }
        $null = $names.Add($Matches[1].Replace(':','.'))
    }
}
foreach ($section in Get-ChildItem -LiteralPath (Join-Path $references 'extended') -Filter '*.tsv' -File) {
    foreach ($line in [IO.File]::ReadLines($section.FullName)) {
        if ($line -cnotmatch '^(function|deprecated|instance-call|constructor|overload)\t(([\w.:]+)\(.*?)\t') { continue }
        $name = $Matches[3].Replace(':','.')
        if (!$signatures.Add($Matches[2])) { throw "Duplicate signature in $($section.Name): $name" }
        if ($Matches[1] -eq 'overload') {
            if (!$names.Contains($name)) { throw "Unknown overload target: $name" }
        } elseif (!$names.Add($name)) { throw "Duplicate API name in $($section.Name): $name" }
    }
}

[IO.Directory]::CreateDirectory($sandbox) | Out-Null
Push-Location -LiteralPath $sandbox
try {
    [Console]::OutputEncoding = $utf8
    $env:APPDATA = Join-Path $sandbox 'Roaming'
    $env:UMBRELLA_LUA_NO_UPDATE = '1'
    $bad = Join-Path $sandbox 'case.lua'
    $file = Join-Path $sandbox 'sample.lua'
    Invoke-LuaTool 2 @('locate') | Out-Null
    $first = New-Installation 'random folder'
    Assert-Condition ((Invoke-LuaTool 0 @('locate')) -eq $first) 'Auto detection failed'
    $health = Invoke-LuaTool 0 @('doctor')
    Assert-Condition ($health -match 'EXTENDED: .*2582 additional functions') 'Unexpected extended API coverage'
    $custom = Join-Path $sandbox 'custom\api'
    [IO.Directory]::CreateDirectory($custom) | Out-Null
    Copy-Item -Path (Join-Path $references 'api\*.md') -Destination $custom
    $onlyBase = Invoke-LuaTool 0 @('doctor','--api',$custom)
    Assert-Condition ($onlyBase.Contains('base API only')) 'Missing optional directory broke the base API'
    Invoke-LuaTool 2 @('api','search','XHelpers','--source','extended','--api',$custom) | Out-Null
    $partial = Join-Path $sandbox 'custom\extended'
    [IO.Directory]::CreateDirectory($partial) | Out-Null
    Write-Fixture (Join-Path $partial 'framework.tsv') 'invalid header'
    Invoke-LuaTool 2 @('doctor','--api',$custom) | Out-Null
    $timers = Invoke-LuaTool 0 @('api','search','XHelpers.Timers.CreateTimer','--source','extended')
    Assert-Condition (($timers -split '\r?\n').Count -eq 4 -and $timers.Contains('XHelpers.Timers:CreateTimer') -and $timers.Contains('Timers.lua:19')) 'Timer overloads missing'
    $limited = Invoke-LuaTool 0 @('api','search','XHelpers','--limit','2')
    Assert-Condition ($limited -match 'Showing 2 of' -and ($limited -split '\r?\n').Count -eq 3) 'Unbounded API output'
    foreach ($symbol in @('Steam.GetGameLanguage','table.Find','GameRules.GetGoodScanCharges','NPC.GetPaddedCollisionRadius','Ability.IsInIndefinateCooldown')) {
        $single = Invoke-LuaTool 0 @('api','search',$symbol)
        Assert-Condition ($single.StartsWith('[base]') -and ($single -split '\r?\n').Count -eq 1) "Duplicate: $symbol"
    }
    Invoke-LuaTool 1 @('api','search','Steam.GetGameLanguage','--source','extended') | Out-Null
    $lower = Invoke-LuaTool 0 @('api','search','table.find')
    Assert-Condition ($lower.StartsWith('[extended]') -and !$lower.Contains('table.Find(')) 'Case-sensitive symbols were merged'
    $overloads = Invoke-LuaTool 0 @('api','search','MiniMap.SendLine')
    Assert-Condition (($overloads -split '\r?\n').Count -eq 2) 'Distinct overloads were merged'
    $base = Invoke-LuaTool 0 @('api','search','table.Find','--source','base')
    Assert-Condition (!$base.Contains('[extended]')) 'Base filter ignored'
    $types = Invoke-LuaTool 0 @('api','search','__HeroData:__call')
    Assert-Condition ($types.Contains('instance-call') -and !$types.Contains('constructor')) 'Instance mistaken for a constructor'
    Invoke-LuaTool 1 @('api','search','XHelpers.Timers','--source','base') | Out-Null
    Invoke-LuaTool 2 @('api','search','Timers','--source','other') | Out-Null
    Invoke-LuaTool 2 @('api','search','Timers','--limit','0') | Out-Null
    Invoke-LuaTool 0 @('api','search','db:to_table') | Out-Null
    Invoke-LuaTool 0 @('data','ability','spell_a') | Out-Null
    Invoke-LuaTool 1 @('data','ability','spell_unknown') | Out-Null
    Invoke-LuaTool 0 @('new',$file,'--prefix','tc','--title','HUD\Overlay','--storage','team_clock') | Out-Null
    $source = [IO.File]::ReadAllText($file)
    Assert-Condition ($source.Contains('team_clock') -and !$source.Contains('Config.') -and $source -notmatch '(?m)^\s*--') 'Unexpected storage template or code comments'
    Assert-Condition ($source -notmatch '\b(?:x?pcall|print)\s*\(') 'Unexpected protected call or console output'
    Assert-Condition ($source -notmatch 'ui\.\w+:ToolTip\(|tc_\w+_tip\s*=') 'Redundant template tooltip or translation'
    Assert-Condition ($source.Contains('Switch("tc_debug", false') -and $source -match 'if ui\.debug:Get\(\) then\s+Log\.Write\(' -and [regex]::Matches($source, 'Log\.Write\(').Count -eq 1) 'Expected a single opt-in debug log'
    $report = Invoke-LuaTool 0 @('check',$file,'--strict','--json') | ConvertFrom-Json
    Assert-Condition ($report.syntaxOk -and $report.warnings.Count -eq 0 -and $report.languages.Count -eq 2) 'Generated script is invalid'
    Invoke-LuaTool 2 @('new',$file) | Out-Null
    Invoke-LuaTool 2 @('check',$file,'--against') | Out-Null
    Invoke-LuaTool 2 @('check',$file,'--api','missing') | Out-Null
    Invoke-LuaTool 2 @('check',$file,'--data','missing') | Out-Null
    Invoke-LuaTool 2 @('new',$bad,'--storage','12') | Out-Null
    Assert-Condition (!(Test-Path -LiteralPath $bad)) 'Invalid argument wrote a file'

    $checks = @(
        @('local C = Config C.WriteInt("x","y",1)', 'legacy'),
        @('db = {}', 'global db'),
        @('XHelpers.IsFirstLaod()', 'IsFirstLoad'),
        @('XHelpers:IsFirstLoad()', 'extra argument'),
        @('XHelpers.Timers:CreatTimer(function() end)', 'CreateTimer'),
        @('local t = XHelpers and XHelpers.Timers t:RemoveTimer()', 'RemoveTimer takes 1'),
        @('XHelpers.JSON.decode("[]")', 'needs self'),
        @('local get = XHelpers.IsFirstLoad get(1)', 'takes 0'),
        @('XHelpers.BaseScript(script)', 'deprecated.*WrapCallbacks'),
        @('ScriptWidget:down()', 'ScriptWidget is read'),
        @('local hero = LIB_HEROES_DATA.init_hero(nil) hero:aghanim(1)', 'aghanim takes 0'),
        @('math.clamp(1,2)', 'clamp takes 3'),
        @('CursorCaster(1)', 'CursorCaster takes 2'),
        @('NPC.GetMana(HudOverlayManager:GetInventorySlotBounds(1))', 'got 2'),
        @('local hero = LIB_HEROES_DATA.init_hero(nil) hero(1)', '__call takes 0'),
        @('NPC.GetMana(table.Find({},1))', 'got 2'),
        @('db.tc.fn = function() end', 'cannot persist'),
        @('db.tc.to_table()', ':to_table'),
        @('local N = NPC N.GetMnaa(1)', 'GetMnaa'),
        @('NPC.GetAbility(Heroes.GetLocal())', 'arguments'),
        @('ui.enable:IsPressed()', 'CMenuSwitch'),
        @('NPC.GetMnaa(1) if NPC.GetMnaa then print(1) end', 'GetMnaa'),
        @('local a = NPC.GetAbility(nil, "spell_a") Ability.GetLevelSpecialValueFor(a,"height")', 'spell_a'),
        @('local combo = UI.Create("A","B","C","D","tc_group_main"):Combo("tc_key", {"tc_key"},0) combo:Update({"tc_missing"})', 'tc_missing')
    )
    foreach ($case in $checks) { Assert-Warning ($source.Replace('return script', $case[0] + [Environment]::NewLine + 'return script')) $case[1] }
    $examples = @(
        'local t = XHelpers and XHelpers.Timers',
        'if t and type(t.CreateTimer) == "function" then',
        'local id = t:CreateTimer(0.5, function() end)',
        't.RemoveTimer(t, id)',
        't:CreateTimer(function() end)',
        't:CreateTimer({})',
        'end',
        'XHelpers.JSON:decode("[]")',
        'HudOverlayManager:GetInventorySlotBounds(1, true)',
        'XHelpers.EmitCallback("test", 1, 2, 3)',
        'math.floor(3.2) string.upper("a") table.insert({}, 1) utf8.len("a")',
        'local XHelpers = {} XHelpers:IsFirstLoad("local")',
        'return script'
    ) -join [Environment]::NewLine
    Write-Fixture $bad ($source.Replace('return script', $examples))
    $extendedReport = Invoke-LuaTool 0 @('check',$bad,'--strict','--json') | ConvertFrom-Json
    Assert-Condition (($extendedReport.info -join ' ') -match 'extended API:') 'Optional API dependency not reported'
    $deferred = @(
        'local current',
        'local function cancel()',
        'local previous = current',
        'current = nil',
        'local t = previous and previous.timers',
        'if t then t:RemoveTimer(0) end',
        'end',
        'local function start()',
        'local task = {}',
        'current = task',
        'task.timers = XHelpers and XHelpers.Timers',
        'end',
        'return script'
    ) -join [Environment]::NewLine
    $saved = $source.Replace('return script', $deferred)
    Write-Fixture $bad $saved
    $timerReport = Invoke-LuaTool 0 @('check',$bad,'--strict','--json') | ConvertFrom-Json
    Assert-Condition (($timerReport.info -join ' ').Contains('XHelpers.Timers:RemoveTimer')) 'Lost a stored module in a callback'
    Assert-Warning ($saved.Replace('t:RemoveTimer(0)', 't:RemoveTimer()')) 'RemoveTimer takes 1'
    Write-Fixture $bad ($saved.Replace('current = task', 'current = task current = {}').Replace('t:RemoveTimer(0)', 't:RemoveTimer()'))
    $ambiguous = Invoke-LuaTool 0 @('check',$bad,'--strict','--json') | ConvertFrom-Json
    Assert-Condition (!(($ambiguous.info -join ' ').Contains('RemoveTimer'))) 'Ambiguous module inferred'
    Assert-Warning ($source.Replace('ui.key:Properties(', 'ui.key:ToolTip(L("tc_key"))' + [Environment]::NewLine + 'ui.key:Properties(')) 'ToolTip received translated text'
    $combo = 'local mode = g_main:Combo("tc_key", {L("tc_enable"), localization.Get("tc_debug")}, 0)'
    Assert-Warning ($source.Replace('ui.key = g_main:Bind', $combo + [Environment]::NewLine + 'ui.key = g_main:Bind')) 'Combo items received translated text'
    $literal = $source.Replace('ui.key:Properties(L("tc_bind_name"))', 'ui.key:Properties(L("tc_key"))')
    Assert-Warning $literal 'bind name.*translated once'
    Write-Fixture $bad ($literal.Replace('ui.key:Properties(L("tc_key"))', 'local function refresh() ui.key:Properties(L("tc_key")) end refresh() local lang = Menu.Find("SettingsHidden","","","","Main","Language") if lang then lang:SetCallback(refresh) end'))
    Invoke-LuaTool 0 @('check',$bad,'--strict') | Out-Null
    Assert-Warning ($source.Replace('local script = {}', 'local script = {OnUpdat = function() end}')) 'OnUpdat'
    Assert-Warning ($source.Replace('return script', 'return {["OnUpdat"] = function() end}')) 'OnUpdat'
    Assert-Warning ($source.Replace('tc_enable = "Enable"', 'tc_enable = nil')) 'must be a string'
    Assert-Warning ($source.Replace('tc_enable = "Enable"', 'tc_enable = "A", tc_enable = "B"')) 'duplicate'
    Assert-Warning ($source.Replace('tc_enable = "Enable"', 'tc_enable = "Count %d"')) 'format mismatch'
    Write-Fixture $bad ($source.Replace('return script','local Config = {} Config.WriteInt() return script'))
    Invoke-LuaTool 0 @('check',$bad,'--strict') | Out-Null
    Write-Fixture $bad ($source.Replace('ui.key = g_main:Bind', 'ui.key = g_gear:Bind'))
    Invoke-LuaTool 0 @('check',$bad,'--strict') | Out-Null
    $report = Invoke-LuaTool 1 @('check',$bad,'--against',$file,'--strict','--json') | ConvertFrom-Json
    Assert-Condition ($report.warnings.message -match 'tc_group_main > tc_key') 'Missed a moved bind'
    foreach ($invalid in @('local x = )','local f <const> = 1 function f() end',('print(' + ((1..260) -join ',') + ')'))) {
        Write-Fixture $bad $invalid
        Invoke-LuaTool 1 @('syntax',$bad) | Out-Null
        $report = Invoke-LuaTool 1 @('check',$bad,'--json') | ConvertFrom-Json
        Assert-Condition (!$report.syntaxOk -and $report.syntaxError.line -eq 1) 'Expected syntax error'
    }

    Assert-MigrationStops 'local loc = qLocalization.new({en={menu={go="Start"},xx_menu_go="Move"},ru={}}) return {}'
    Assert-MigrationStops 'local key = "a" local loc = qLocalization.new({en={[key]="One"},ru={}}) return {}'
    Assert-MigrationStops 'local loc = qLocalization.new({en={menu={go="Start"}},ru={}}) local key = "go" print(loc.Get("menu." .. key)) return {}'
    Assert-MigrationStops ('local '+ ((1..198 | ForEach-Object { "x$_" }) -join ',') + ' return {}')
    $original = 'local loc = qLocalization.new({en={menu={go="Start"}},ru={menu={go="Go"}}}) local label=loc.Get("menu.go") local other="menu.go" return {}'
    Write-Fixture $bad $original
    Invoke-LuaTool 0 @('migrate',$bad,'--dry-run','--prefix','xx') | Out-Null
    Assert-Condition ([IO.File]::ReadAllText($bad) -ceq $original) 'Dry run modified input'
    Invoke-LuaTool 0 @('migrate',$bad,'--backup','--prefix','xx') | Out-Null
    $converted = [IO.File]::ReadAllText($bad)
    Assert-Condition ([IO.File]::ReadAllText("$bad.bak") -ceq $original -and $converted.Contains('loc.Get("xx_go")') -and $converted.Contains('other="menu.go"')) 'Incorrect migration or backup'
    Invoke-LuaTool 0 @('migrate',$bad,'--prefix','xx') | Out-Null
    Assert-Condition ([IO.File]::ReadAllText($bad) -ceq $converted) 'Repeated migration changed output'
    Invoke-LuaTool 0 @('check',$bad,'--strict') | Out-Null
    Write-Fixture $bad $original
    Invoke-LuaTool 1 @('migrate',$bad,'--backup','--prefix','xx') | Out-Null
    Assert-Condition ([IO.File]::ReadAllText($bad) -ceq $original) 'Backup collision changed input'

    $tag = '[' + [char]0x0427 + [char]0x0430 + [char]0x0441 + ']'
    $clock = Join-Path $first 'scripts\clock.lua'
    Write-Fixture $clock ('Log.Write("' + $tag + ' ready") return {}')
    $lines = @('Reload ScriptSystem','[Lua Error] clock.lua:10: old','Reload ScriptSystem','[Lua Error] other_clock.lua:20: other',"$tag ready",'[Lua Error] clock.lua:30: current')
    Write-Fixture (Join-Path $first 'debug.log') ($lines -join [Environment]::NewLine)
    $log = Invoke-LuaTool 1 @('log',$clock)
    Assert-Condition ($log.Contains("$tag ready") -and $log.Contains(':30: current') -and !$log.Contains(':10: old') -and !$log.Contains('other_clock.lua')) 'Log mixed sessions or scripts'
    $plain = Join-Path $sandbox 'plain.lua'
    Invoke-LuaTool 0 @('new',$plain) | Out-Null
    Assert-Condition (![IO.File]::ReadAllText($plain).Contains('local storage')) 'Default template should not open a database branch'
    Invoke-LuaTool 0 @('check',$plain,'--strict') | Out-Null
    $second = New-Installation 'another'
    Invoke-LuaTool 0 @('check',$plain,'--strict') | Out-Null
    $choice = Invoke-LuaTool 2 @('locate')
    Assert-Condition ($choice.Contains($first) -and $choice.Contains($second)) 'Ambiguous installations must be listed'
    Assert-Condition ((Invoke-LuaTool 0 @('locate','--root',(Join-Path $first 'scripts'))) -eq $first) 'Explicit scripts path did not win'
    Invoke-LuaTool 2 @('locate','--root','nonexistent') | Out-Null
    Invoke-LuaTool 0 @('check',$file,'--strict','--root',$second) | Out-Null
    Invoke-LuaTool 0 @('data','find','spell','--data',(Join-Path $first 'assets\data')) | Out-Null
    Write-Fixture (Join-Path $second 'assets\data\items.json') '{"DOTAAbilities":'
    Write-Fixture $bad ($source.Replace('return script','NPC.GetItem(nil, "item_demo") return script'))
    $dataReport = Invoke-LuaTool 2 @('check',$bad,'--root',$second,'--json') | ConvertFrom-Json
    Assert-Condition ($dataReport.exitCode -eq 2) 'Expected a JSON error report'
    Invoke-LuaTool 2 @('data','item','item_demo','--root',$second) | Out-Null
    Write-Output "PASS $script:passed assertions"
}
finally {
    Pop-Location
    $env:APPDATA = $previousRoaming
    $env:UMBRELLA_LUA_NO_UPDATE = $previousUpdate
    [Console]::OutputEncoding = $originalEncoding
    $resolved = (Resolve-Path -LiteralPath $sandbox).Path
    if ($resolved -eq (Join-Path $tempBase $testName) -and $testName -match '^umbrella-tests-[a-f0-9]{32}$') {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
