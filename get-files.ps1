# Fetches Vaani's speech files from their official homes and checks every byte. Skips files that are already right.
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$dir = Join-Path $PSScriptRoot 'files'
New-Item -ItemType Directory -Force $dir | Out-Null
New-Item -ItemType Directory -Force (Join-Path $dir 'voice') | Out-Null
$rel = 'https://github.com/k2-fsa/sherpa-onnx/releases/download'
$want = @(
  @{ name = 'voice.onnx'; url = "$rel/speaker-recongition-models/wespeaker_en_voxceleb_resnet34_LM.onnx"; sha = 'CE2C5DB3FB2C438F1D58DE35577C951BC27EA0D41EF74968DE4A480A1A59E39B' },
  @{ name = 'silero_vad.onnx'; url = "$rel/asr-models/silero_vad.onnx"; sha = '9E2449E1087496D8D4CABA907F23E0BD3F78D91FA552479BB9C23AC09CBB1FD6' },
  @{ name = 'hindi.onnx'; url = 'https://huggingface.co/daxpatel235/sherpa-onnx-indicconformer-hi-ctc-int8/resolve/main/model.int8.onnx'; sha = '00DA0B531B40CA5E85047D228BE4737D3D2B2A7C3B02CB47B43C74A512A7DB3E' },
  @{ name = 'hindi-tokens.txt'; url = 'https://huggingface.co/daxpatel235/sherpa-onnx-indicconformer-hi-ctc-int8/resolve/main/tokens.txt'; sha = '152E58DC9469FEB8F74FB006245616AD7CD91B3F7A5ACE72EC53F970DB10C981' },
  @{ name = 'voice\duration_predictor.int8.onnx'; url = 'https://huggingface.co/csukuangfj2/sherpa-onnx-supertonic-3-tts-int8-2026-05-11/resolve/main/duration_predictor.int8.onnx'; sha = 'C3EB91414D5FF8A7A239B7FE9E34E7E2BF8A8140D8375FFB14718B1C639325DB' },
  @{ name = 'voice\text_encoder.int8.onnx'; url = 'https://huggingface.co/csukuangfj2/sherpa-onnx-supertonic-3-tts-int8-2026-05-11/resolve/main/text_encoder.int8.onnx'; sha = 'C7BEFD5EA8C3119769E8A6C1486C4EDC6A3BC8365C67621C881BBB774B9902FF' },
  @{ name = 'voice\tts.json'; url = 'https://huggingface.co/csukuangfj2/sherpa-onnx-supertonic-3-tts-int8-2026-05-11/resolve/main/tts.json'; sha = '42078D3AEF1CD43AB43021F3C54F47D2D75CEB4E75F627F118890128B06A0D09' },
  @{ name = 'voice\unicode_indexer.bin'; url = 'https://huggingface.co/csukuangfj2/sherpa-onnx-supertonic-3-tts-int8-2026-05-11/resolve/main/unicode_indexer.bin'; sha = '8402CA48E5189A8950138580B0FFF64DB6F072F24AC07CD54BA8B2FBB9883B30' },
  @{ name = 'voice\vector_estimator.int8.onnx'; url = 'https://huggingface.co/csukuangfj2/sherpa-onnx-supertonic-3-tts-int8-2026-05-11/resolve/main/vector_estimator.int8.onnx'; sha = '20CD86FA5C6EFFEDFDA0E7CFFE5B0569CA401C440A0C3A1D72BF39286C0DB3FD' },
  @{ name = 'voice\vocoder.int8.onnx'; url = 'https://huggingface.co/csukuangfj2/sherpa-onnx-supertonic-3-tts-int8-2026-05-11/resolve/main/vocoder.int8.onnx'; sha = 'E923D60F53F95EB1CE235F1DC33EC56D9C057823C96FA6F8ACF98F32B0DA6152' },
  @{ name = 'voice\voice.bin'; url = 'https://huggingface.co/csukuangfj2/sherpa-onnx-supertonic-3-tts-int8-2026-05-11/resolve/main/voice.bin'; sha = '67D5209B0EE8CE6C74105FFBE12FE6A7628AEA3B4BA2FCB308A4A67938A93CE8' },
  @{ name = 'sherpa-onnx-c-api.dll'; pack = $true; sha = 'A04ECAA783110BB823E712E0B15F9C38382D793E40410BA9350929B6716C07EC' },
  @{ name = 'onnxruntime.dll'; pack = $true; sha = '7F66F939A881BAF4F46A2216496798EDF4A1429878B646D12674AA62F27D8A25' }
)
function Good($f, $sha) { (Test-Path $f) -and ((Get-FileHash $f -Algorithm SHA256).Hash -eq $sha) }
# Carries on where it stopped when the internet drops.
function Fetch($url, $to, $sha) {
  $part = "$to.part"
  for ($i = 1; $i -le 30; $i++) {
    & "$env:SystemRoot\System32\curl.exe" -L -f -sS -C - --connect-timeout 20 --speed-limit 500 --speed-time 25 -o $part $url
    $code = $LASTEXITCODE
    if (Good $part $sha) { Move-Item -Force $part $to; return }
    if ($code -eq 0 -or $code -eq 33 -or $code -eq 22) { Remove-Item $part -ErrorAction SilentlyContinue }
    if (Test-Path $part) { Write-Host ("  {0:N0} MB so far, trying again..." -f ((Get-Item $part).Length / 1MB)) }
    Start-Sleep 4
  }
  throw 'The download keeps stopping. Run INSTALL again, it will carry on from here.'
}
$packUrl = 'https://registry.npmjs.org/sherpa-onnx-win-x64/-/sherpa-onnx-win-x64-2.0.4.tgz'
$packSha = 'C06FD841B2B3C62B2C4F31B47A5262C4924D30872C2F4B6BA415F8CC40E44CEE'
foreach ($w in $want) {
  $to = Join-Path $dir $w.name
  if (Good $to $w.sha) { continue }
  Write-Host "Getting $($w.name) ..."
  if ($w.pack) {
    $tgz = Join-Path $dir 'pack.tgz'
    if (-not (Good $tgz $packSha)) { Invoke-WebRequest $packUrl -OutFile $tgz -UseBasicParsing }
    if (-not (Good $tgz $packSha)) { throw 'The speech library is not the expected file.' }
    & "$env:SystemRoot\System32\tar.exe" -xzf $tgz -C $dir --strip-components 1 "package/$($w.name)"
  } else { Fetch $w.url $to $w.sha }
  if (-not (Good $to $w.sha)) { Remove-Item $to -ErrorAction SilentlyContinue; throw "$($w.name) is not the expected file." }
}
Remove-Item (Join-Path $dir 'pack.tgz') -ErrorAction SilentlyContinue
