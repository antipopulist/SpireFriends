param([string]$Root='D:\# Slay the Spire modding stuff\SpireFriends')
$ErrorActionPreference='Stop'
$base=Join-Path $Root 'SpireFriends/localization'
$count=0
foreach($lang in @('deu','eng','esp','fra','ind','ita','jpn','kor','pol','ptb','rus','spa','tha','tur','zhs','zht')) {
    foreach($table in @('cards','powers')) {
        $data=Get-Content -LiteralPath (Join-Path $base "$lang/$table.json") -Raw|ConvertFrom-Json -AsHashtable
        $english=Get-Content -LiteralPath (Join-Path $base "eng/$table.json") -Raw|ConvertFrom-Json -AsHashtable
        foreach($key in $english.Keys) {
            if(!($key.StartsWith('SPIREFRIENDS-BALL_PARTY') -or $key.StartsWith('SPIREFRIENDS-SPLIT_MY_BALLS') -or $key.StartsWith('SPIREFRIENDS-BALLANCED_DIET') -or $key.StartsWith('SPIREFRIENDS-BALLS_OF_STEEL'))){continue}
            $value=$data[$key]
            if([string]::IsNullOrWhiteSpace($value) -or $value.Contains([char]0xFFFD)){throw "Missing or corrupt $lang/$key"}
            foreach($tag in @('blue','gold')){
                if([regex]::Matches($value,"\[$tag\]").Count -ne [regex]::Matches($value,"\[/$tag\]").Count){throw "Unbalanced tags $lang/$key"}
            }
            if([regex]::Matches($value,'\{Amount\}').Count -ne [regex]::Matches($english[$key],'\{Amount\}').Count){throw "Placeholder mismatch $lang/$key"}
            if($value.Contains('[blue]10[/blue]')){throw "Stale full-scaling text $lang/$key"}
            $count++
        }
    }
}
Write-Output "PASS: $count Ball card strings across all 16 languages."
