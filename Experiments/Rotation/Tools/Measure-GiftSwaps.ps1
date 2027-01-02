#requires -Version 7.0
# Read the neutral Check-Balance.ps1 -Actions tables. IDs are zero-based.
# Each target hand has equal weight. Exclude peers already in the hand.
# DeltaPct compares means. AheadPct counts hands above their own peer mean.
# Both Top50 counts use the full profile, including in the Risk6 rows.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Folder,
      [ValidateSet(4,5,8,11,14,17,20,23)][int[]]$Gift = @(14,17))

$ErrorActionPreference = 'Stop'
$seeds = [int](Get-Content -LiteralPath "$Folder/seeds.txt" -Raw)
if ($seeds -lt 1) { throw 'Missing positive seed count' }
$greed = @(4,5,8,11,14,17,20,23)
foreach ($file in 'hands','actions') {
    $normal = $file -eq 'hands'
    $expected = if ($normal) { 12144 } else { 2024 }
    $runs = Import-Csv -LiteralPath "$Folder/$file.csv" | Group-Object mode
    if (($runs.Name | Sort-Object) -join ',' -ne '0,1,2') { throw "Missing grade profile in $file" }
    foreach ($run in $runs) {
        $index = @{}
        foreach ($row in $run.Group) {
            if ([long]$row.active -le 0 -or !$row.alive1 -or [int]$row.alive1 -lt 0 -or [int]$row.alive1 -gt $seeds) {
                throw "Invalid score or survival count in $file profile $($run.Name)"
            }
            $index.Add("$($row.a),$($row.b),$($row.c)", $row)
        }
        if ($index.Count -ne $expected) { throw "Incomplete $file profile $($run.Name)" }
        $top = $run.Group | Sort-Object { [long]$_.active } -Descending -Stable | Select-Object -First 50
        # All three paths are greed. Normal encodes them as 2 + 3*2 + 9*2.
        $highTop = @($top | Where-Object { $normal ? $_.route -eq 26 : $_.risk -eq 6 }).Count
        foreach ($id in $Gift) {
            $topCount = @($top | Where-Object { $id -in [int[]]@($_.a,$_.b,$_.c) }).Count
            $hands = foreach ($row in $run.Group) {
                $ids = [int[]]@($row.a,$row.b,$row.c)
                $slot = [array]::IndexOf($ids,$id)
                if ($slot -lt 0) { continue }
                $count = $score = $alive = 0
                foreach ($peer in $greed) {
                    if ($peer -in $ids) { continue }
                    $swap = $ids.Clone()
                    $swap[$slot] = $peer
                    if (!$normal) { [array]::Sort($swap) }
                    $alt = $index[$swap -join ',']
                    if (!$alt -or ($normal ? $alt.route -ne $row.route : $alt.risk -ne $row.risk)) {
                        throw "Unmatched hand in $file for $ids, peer $peer"
                    }
                    $count++
                    $score += [long]$alt.active
                    $alive += [int]$alt.alive1
                }
                [pscustomobject]@{
                    MaxRisk = $normal ? $row.route -eq 26 : $row.risk -eq 6
                    Score = [long]$row.active / $seeds
                    Peer = $score / ($count * $seeds)
                    Alive = 100 * [int]$row.alive1 / $seeds
                    PeerAlive = 100 * $alive / ($count * $seeds)
                    Ahead = [int]([long]$row.active * $count -gt $score)
                }
            }
            foreach ($scope in 'All','Risk6') {
                $set = $scope -eq 'All' ? $hands : @($hands.Where({$_.MaxRisk}))
                $expectedHands = ($scope -eq 'All' ? 253 : 21) * ($normal ? 6 : 1)
                if ($set.Count -ne $expectedHands) { throw "Incomplete $scope for $file gift $id" }
                $avg = @{}
                foreach ($stat in ($set | Measure-Object Score,Peer,Alive,PeerAlive,Ahead -Average)) {
                    $avg[$stat.Property] = $stat.Average
                }
                [pscustomobject]@{
                    Run = $normal ? 'Normal' : 'Endless'
                    Mode = [int]$run.Name
                    Gift = $id
                    Scope = $scope
                    Hands = $set.Count
                    Score = [math]::Round($avg.Score,1)
                    Peer = [math]::Round($avg.Peer,1)
                    DeltaPct = [math]::Round(100 * ($avg.Score / $avg.Peer - 1),2)
                    AheadPct = [math]::Round(100 * $avg.Ahead,1)
                    AlivePct = [math]::Round($avg.Alive,2)
                    PeerAlivePct = [math]::Round($avg.PeerAlive,2)
                    GiftInGlobalTop50 = $topCount
                    Risk6InGlobalTop50 = $highTop
                }
            }
        }
    }
}
