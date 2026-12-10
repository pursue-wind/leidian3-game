param([switch]$Validate)
$argsList = @()
if ($Validate) { $argsList += "--validate" }
python "$PSScriptRoot\gen.py" @argsList
exit $LASTEXITCODE
