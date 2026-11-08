param([string]$Root = (Split-Path $PSScriptRoot -Parent))
$ErrorActionPreference='Stop'
$languages=@('deu','eng','esp','fra','ind','ita','jpn','kor','pol','ptb','rus','spa','tha','tur','zhs','zht')
$base=Join-Path $Root 'SpireFriends\localization'
$english=Get-Content -LiteralPath (Join-Path $base 'eng\relics.json') -Raw | ConvertFrom-Json -AsHashtable
foreach($language in $languages) {
    $table=Get-Content -LiteralPath (Join-Path $base "$language\relics.json") -Raw | ConvertFrom-Json -AsHashtable
    if(Compare-Object @($english.Keys|Sort-Object) @($table.Keys|Sort-Object)){throw "Key mismatch: $language"}
    foreach($key in $english.Keys) {
        $value=$table[$key]
        if([string]::IsNullOrWhiteSpace($value) -or $value.Contains([char]0xFFFD)){throw "Missing or corrupt translation: $language/$key"}
        if([regex]::Matches($value,'\[gold\]').Count -ne [regex]::Matches($value,'\[/gold\]').Count){throw "Unbalanced markup: $language/$key"}
        foreach($pattern in @('\{Players\}')) {
            if([regex]::Matches($value,$pattern).Count -ne [regex]::Matches($english[$key],$pattern).Count){throw "Formatting mismatch: $language/$key"}
        }
    }
}
Write-Output "PASS: $($languages.Count) supported languages, $($languages.Count*$english.Count) strings; keys, markup, placeholders and Unicode validated."
