$ErrorActionPreference="Stop"
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.IO.Compression.FileSystem
function Read-PixelHash([IO.Stream]$buffer) {
 $im=[System.Drawing.Bitmap]::new($buffer)
 try {
  $rect=[System.Drawing.Rectangle]::new(0,0,$im.Width,$im.Height)
  $data=$im.LockBits($rect,[Drawing.Imaging.ImageLockMode]::ReadOnly,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
  try {
   $n=[Math]::Abs($data.Stride)*$im.Height
   $v=[byte[]]::new($n)
   [Runtime.InteropServices.Marshal]::Copy($data.Scan0,$v,0,$n)
   return [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($v))
  } finally { $im.UnlockBits($data) }
 } finally {$im.Dispose()}
}
$inv=(Get-Content "UnityMCP\HV_Assembled\E3_Binary\Material_Inventory.json" -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable).images
$pkg=[IO.Compression.ZipFile]::OpenRead((Get-ChildItem .\UnityMCP\SourceAssets\HiddenVillage\*B3*zip).FullName)
try{
 $records=foreach ($entry in $pkg.Entries) {
  if($entry.FullName -notlike 'Unity/Textures/*'){ continue }
  $key="Hidden_Village_Trees_Bank|"+$entry.Name
  $ref=$inv[$key]
  $ms=[IO.MemoryStream]::new()
  $inStream=$entry.Open()
  $inStream.CopyTo($ms)
  $inStream.Dispose()
  $ms.Position=0
  $a=Read-PixelHash $ms
  $ms.Dispose()
  $b=''
  if($null -ne $ref) {
   $other=[IO.File]::OpenRead((Resolve-Path ("UnityMCP\HV_Assembled\"+$ref.file)).Path)
   $b=Read-PixelHash $other
   $other.Dispose()
  }
  [PSCustomObject]@{B3=$entry.Name;Project=$ref.file;SourceRGBA=$a;ProjectRGBA=$b;Match=($a -eq $b)}
 }
 $records|Export-Csv "$PSScriptRoot\pixels.csv" -Encoding utf8BOM -NoTypeInformation
 $records|Group-Object Match|Format-Table Name,Count
}finally{$pkg.Dispose()}
