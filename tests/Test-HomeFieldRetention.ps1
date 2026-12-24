param([Parameter(Mandatory=$true)][string]$ProductDll)
$ErrorActionPreference='Stop'
$a=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $ProductDll).Path)
$type=$a.GetType('GerenciadorAplicativos.HomeFieldRetention',$true)
$field=$a.GetType('GerenciadorAplicativos.HomeField',$true)
$flags=[Reflection.BindingFlags]'Instance,NonPublic,Public'
$cache=[Activator]::CreateInstance($type,$true)
$resolve=$type.GetMethod('Resolve',$flags)
$observe=$type.GetMethod('ObserveGpu',$flags)
function F([string]$text){[Activator]::CreateInstance($field,[object[]]@($text,$text))}
function Read([string]$id,[string]$text,[long]$at,[int]$life){$resolve.Invoke($cache,[object[]]@($id,(F $text),$at,$life)).Text}
function Top([string]$id,[string]$selected){$null=$observe.Invoke($cache,[object[]]@($id,$selected))}
$count=0
function Check([string]$expected,[string]$actual){if($expected -cne $actual){throw "Expected '$expected', received '$actual'"};$script:count++}
Top 'GPU-A' 'A'
Check 'N/D' (Read 'Model1' 'N/D' 0 90000)
Check 'RTX' (Read 'Model1' 'RTX' 100 90000)
Check 'RTX *' (Read 'Model1' 'N/D' 10001 90000)
Check 'RTX *' (Read 'Model1' 'Falha' 80000 90000)
Check 'N/D' (Read 'Model1' 'N/D' 90101 90000)
Check 'RTX' (Read 'Model1' 'RTX' 91000 90000)
Check '41 °C' (Read 'Metric1_5' '41 °C' 91000 30000)
Check '41 °C *' (Read 'Metric1_5' 'N/D' 101000 30000)
Check 'N/D' (Read 'Metric1_5' 'N/D' 121001 30000)
Check '42 °C' (Read 'Metric1_5' '42 °C' 122000 30000)
Top 'GPU-B' 'B'
Check 'N/D' (Read 'Model1' 'N/D' 123000 90000)
Check 'N/D' (Read 'Metric1_5' 'N/D' 123000 30000)
Check 'AMD' (Read 'Model1' 'AMD' 124000 90000)
Top 'GPU-B' 'other'
Check 'N/D' (Read 'Model1' 'N/D' 125000 90000)
Check 'AMD' (Read 'Model1' 'AMD' 126000 90000)
Top '' ''
Check 'N/D' (Read 'Model1' 'N/D' 127000 90000)
Check '12%' (Read 'Metric0_6' '12%' 128000 30000)
Check '12% *' (Read 'Metric0_6' 'Falha' 129000 30000)
Check '13%' (Read 'Metric0_6' '13%' 130000 30000)
Write-Output "$count/$count verificações de retenção aprovadas."
