<#
.SYNOPSIS
    Writes GHKeyboardLayouts.Data.cs, the built-in keyboard layout tables, from the keyboard layouts of Windows.

.DESCRIPTION
    For each built-in layout the script loads the Windows keyboard layout (KLID) with LoadKeyboardLayout, maps every
    scan code of the alphanumeric block to a virtual key with MapVirtualKeyEx, and reads the base, Shift, AltGr
    (Ctrl+Alt) and AltGr+Shift characters with ToUnicodeEx, recording dead keys. Layouts that were not loaded before are
    unloaded afterward, and the previously active layout is activated again.

    Layouts that this Windows cannot give correctly are written from tables in this script: Japanese, because
    KBDJPN.DLL types the 101-key layout unless the JIS layer driver is configured, and any layout whose KLID is not
    installed, such as Colemak on Windows before Windows 11.

    The output is deterministic: UTF-8 without a BOM, CRLF line endings, characters outside printable ASCII escaped.

.PARAMETER OutputPath
    The file to write. Defaults to GHKeyboardLayouts.Data.cs beside this script.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File .\Generate-GHKeyboardLayouts.ps1
#>
[CmdletBinding()]
param(
    [string]$OutputPath = ''
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2.0

if ([string]::IsNullOrEmpty($OutputPath))
{
    $OutputPath = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) 'GHKeyboardLayouts.Data.cs'
}

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;

public static class GHKeyboardLayoutGeneratorNative
{
    private const uint MAPVK_VSC_TO_VK_EX = 3;
    private const uint ToUnicodeNoStateChange = 0x4;
    private const int VK_SHIFT = 0x10;
    private const int VK_CONTROL = 0x11;
    private const int VK_MENU = 0x12;
    private const int VK_SPACE = 0x20;
    private const int VK_LSHIFT = 0xA0;
    private const int VK_LCONTROL = 0xA2;
    private const int VK_RMENU = 0xA5;
    private const uint SpaceScanCode = 0x39;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr LoadKeyboardLayoutW(string pwszKLID, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnloadKeyboardLayout(IntPtr hkl);

    [DllImport("user32.dll")]
    public static extern IntPtr ActivateKeyboardLayout(IntPtr hkl, uint flags);

    [DllImport("user32.dll")]
    public static extern IntPtr GetKeyboardLayout(uint idThread);

    [DllImport("user32.dll")]
    private static extern int GetKeyboardLayoutList(int nBuff, [Out] IntPtr[] lpList);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKeyExW(uint uCode, uint uMapType, IntPtr dwhkl);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ToUnicodeEx(uint wVirtKey, uint wScanCode, byte[] lpKeyState, [Out] char[] pwszBuff, int cchBuff,
        uint wFlags, IntPtr dwhkl);

    public static long[] GetLoadedLayouts()
    {
        int count = GetKeyboardLayoutList(0, null);
        IntPtr[] list = new IntPtr[count];
        count = GetKeyboardLayoutList(count, list);
        long[] result = new long[count];
        for (int i = 0; i < count; i++)
            result[i] = list[i].ToInt64();
        return result;
    }

    /* Null when the key types nothing, or a control character, on the level; level bit 0 is Shift, bit 1 AltGr */
    public static string ReadLevel(IntPtr hkl, uint scanCode, int level, out bool dead)
    {
        dead = false;
        uint vk = MapVirtualKeyExW(scanCode, MAPVK_VSC_TO_VK_EX, hkl);
        if (vk == 0)
            return null;
        byte[] state = new byte[256];
        if ((level & 1) != 0)
        {
            state[VK_SHIFT] = 0x80;
            state[VK_LSHIFT] = 0x80;
        }
        if ((level & 2) != 0)
        {
            state[VK_CONTROL] = 0x80;
            state[VK_LCONTROL] = 0x80;
            state[VK_MENU] = 0x80;
            state[VK_RMENU] = 0x80;
        }
        char[] buffer = new char[8];
        int length = ToUnicodeEx(vk, scanCode, state, buffer, buffer.Length, ToUnicodeNoStateChange, hkl);
        string text;
        if (length < 0)
        {
            dead = true;
            text = new string(buffer, 0, 1);
            ClearDeadKeyState(hkl);
        }
        else if (length == 0)
        {
            return null;
        }
        else
        {
            text = new string(buffer, 0, Math.Min(length, buffer.Length));
        }
        foreach (char c in text)
        {
            if (c < 0x20 || c == 0x7F)
            {
                dead = false;
                return null;
            }
        }
        return text;
    }

    private static void ClearDeadKeyState(IntPtr hkl)
    {
        byte[] state = new byte[256];
        char[] buffer = new char[8];
        for (int i = 0; i < 4; i++)
        {
            if (ToUnicodeEx(VK_SPACE, SpaceScanCode, state, buffer, buffer.Length, 0, hkl) >= 0)
                break;
        }
    }
}
'@

# Scan codes of the alphanumeric block and their GHPhysicalKey names, in output order
$scanCodes = @(
    @('Backquote', 0x29), @('Digit1', 0x02), @('Digit2', 0x03), @('Digit3', 0x04), @('Digit4', 0x05), @('Digit5', 0x06),
    @('Digit6', 0x07), @('Digit7', 0x08), @('Digit8', 0x09), @('Digit9', 0x0A), @('Digit0', 0x0B), @('Minus', 0x0C),
    @('Equal', 0x0D), @('IntlYen', 0x7D),
    @('KeyQ', 0x10), @('KeyW', 0x11), @('KeyE', 0x12), @('KeyR', 0x13), @('KeyT', 0x14), @('KeyY', 0x15), @('KeyU', 0x16),
    @('KeyI', 0x17), @('KeyO', 0x18), @('KeyP', 0x19), @('BracketLeft', 0x1A), @('BracketRight', 0x1B), @('Backslash', 0x2B),
    @('KeyA', 0x1E), @('KeyS', 0x1F), @('KeyD', 0x20), @('KeyF', 0x21), @('KeyG', 0x22), @('KeyH', 0x23), @('KeyJ', 0x24),
    @('KeyK', 0x25), @('KeyL', 0x26), @('Semicolon', 0x27), @('Quote', 0x28),
    @('IntlBackslash', 0x56), @('KeyZ', 0x2C), @('KeyX', 0x2D), @('KeyC', 0x2E), @('KeyV', 0x2F), @('KeyB', 0x30),
    @('KeyN', 0x31), @('KeyM', 0x32), @('Comma', 0x33), @('Period', 0x34), @('Slash', 0x35), @('IntlRo', 0x73)
)

# Built-in layouts in display order. Form is the form factor; Auto means ISO when the key beside left Shift types
# something other than Backslash does, else ANSI. Static names a table in this script used instead of Windows.
$layouts = @(
    @{ Id = 'us'; Name = 'English (US)'; Klids = @('00000409'); Form = 'Ansi'; Latin = $true; Static = $null }
    @{ Id = 'gb'; Name = 'English (UK)'; Klids = @('00000809'); Form = 'Auto'; Latin = $true; Static = $null }
    @{ Id = 'us-intl'; Name = 'English (US International)'; Klids = @('00020409'); Form = 'Ansi'; Latin = $true; Static = $null }
    @{ Id = 'fi'; Name = 'Finnish/Swedish'; Klids = @('0000040B', '0000041D'); Form = 'Auto'; Latin = $true; Static = $null }
    @{ Id = 'no'; Name = 'Norwegian'; Klids = @('00000414'); Form = 'Auto'; Latin = $true; Static = $null }
    @{ Id = 'dk'; Name = 'Danish'; Klids = @('00000406'); Form = 'Auto'; Latin = $true; Static = $null }
    @{ Id = 'de'; Name = 'German'; Klids = @('00000407'); Form = 'Auto'; Latin = $true; Static = $null }
    @{ Id = 'ch'; Name = 'Swiss German'; Klids = @('00000807'); Form = 'Auto'; Latin = $true; Static = $null }
    @{ Id = 'fr'; Name = 'French (AZERTY)'; Klids = @('0000040C', '0001040C'); Form = 'Auto'; Latin = $true; Static = $null }
    @{ Id = 'be'; Name = 'Belgian'; Klids = @('0000080C', '00000813', '0001080C'); Form = 'Auto'; Latin = $true; Static = $null }
    @{ Id = 'nl'; Name = 'Dutch'; Klids = @('00000413'); Form = 'Auto'; Latin = $true; Static = $null }
    @{ Id = 'es'; Name = 'Spanish'; Klids = @('0000040A'); Form = 'Auto'; Latin = $true; Static = $null }
    @{ Id = 'it'; Name = 'Italian'; Klids = @('00000410'); Form = 'Auto'; Latin = $true; Static = $null }
    @{ Id = 'pt'; Name = 'Portuguese'; Klids = @('00000816'); Form = 'Auto'; Latin = $true; Static = $null }
    @{ Id = 'br'; Name = 'Portuguese (Brazil, ABNT2)'; Klids = @('00010416', '00000416'); Form = 'Abnt2'; Latin = $true; Static = $null }
    @{ Id = 'pl'; Name = 'Polish (Programmers)'; Klids = @('00000415'); Form = 'Auto'; Latin = $true; Static = $null }
    @{ Id = 'cz'; Name = 'Czech (QWERTZ)'; Klids = @('00000405'); Form = 'Auto'; Latin = $true; Static = $null }
    @{ Id = 'tr'; Name = 'Turkish Q'; Klids = @('0000041F'); Form = 'Auto'; Latin = $true; Static = $null }
    @{ Id = 'us-dvorak'; Name = 'Dvorak'; Klids = @('00010409'); Form = 'Ansi'; Latin = $true; Static = $null }
    @{ Id = 'us-colemak'; Name = 'Colemak'; Klids = @('00060409'); Form = 'Ansi'; Latin = $true; Static = 'Colemak' }
    @{ Id = 'jp'; Name = 'Japanese (JIS, Latin)'; Klids = @('00000411'); Form = 'Jis'; Latin = $true; Static = 'Japanese' }
    @{ Id = 'kr'; Name = 'Korean (Latin)'; Klids = @('00000412'); Form = 'Korean'; Latin = $true; Static = $null }
    @{ Id = 'ru'; Name = 'Russian'; Klids = @('00000419'); Form = 'Auto'; Latin = $false; Static = $null }
    @{ Id = 'ua'; Name = 'Ukrainian'; Klids = @('00020422', '00000422'); Form = 'Auto'; Latin = $false; Static = $null }
    @{ Id = 'bg'; Name = 'Bulgarian'; Klids = @('00030402'); Form = 'Auto'; Latin = $false; Static = $null }
    @{ Id = 'gr'; Name = 'Greek'; Klids = @('00000408'); Form = 'Auto'; Latin = $false; Static = $null }
    @{ Id = 'il'; Name = 'Hebrew'; Klids = @('0002040D', '0000040D'); Form = 'Auto'; Latin = $false; Static = $null }
    @{ Id = 'ara'; Name = 'Arabic (101)'; Klids = @('00000401'); Form = 'Auto'; Latin = $false; Static = $null }
    @{ Id = 'th'; Name = 'Thai (Kedmanee)'; Klids = @('0000041E'); Form = 'Auto'; Latin = $false; Static = $null }
)

# A key's four levels and dead-key mask
function New-KeyRecord([string]$Base, [string]$Shift, [string]$AltGr, [string]$AltGrShift, [int]$Dead)
{
    $texts = @($Base, $Shift, $AltGr, $AltGrShift)
    for ($i = 0; $i -lt 4; $i++)
    {
        if ([string]::IsNullOrEmpty($texts[$i])) { $texts[$i] = $null }
    }
    return @{ Texts = $texts; Dead = $Dead }
}

# Base and Shift characters of US keys shared by the static tables
function Get-UsLatinKeys
{
    $keys = [ordered]@{}
    $digits = '1234567890'
    $shifted = '!@#$%^&*()'
    for ($i = 0; $i -lt 10; $i++)
    {
        $keys['Digit' + $digits[$i]] = New-KeyRecord ([string]$digits[$i]) ([string]$shifted[$i]) $null $null 0
    }
    foreach ($letter in 'abcdefghijklmnopqrstuvwxyz'.ToCharArray())
    {
        $keys['Key' + [char]::ToUpperInvariant($letter)] = New-KeyRecord ([string]$letter) ([string][char]::ToUpperInvariant($letter)) $null $null 0
    }
    $keys['Backquote'] = New-KeyRecord '`' '~' $null $null 0
    $keys['Minus'] = New-KeyRecord '-' '_' $null $null 0
    $keys['Equal'] = New-KeyRecord '=' '+' $null $null 0
    $keys['BracketLeft'] = New-KeyRecord '[' '{' $null $null 0
    $keys['BracketRight'] = New-KeyRecord ']' '}' $null $null 0
    $keys['Backslash'] = New-KeyRecord '\' '|' $null $null 0
    $keys['Semicolon'] = New-KeyRecord ';' ':' $null $null 0
    $keys['Quote'] = New-KeyRecord "'" '"' $null $null 0
    $keys['Comma'] = New-KeyRecord ',' '<' $null $null 0
    $keys['Period'] = New-KeyRecord '.' '>' $null $null 0
    $keys['Slash'] = New-KeyRecord '/' '?' $null $null 0
    $keys['IntlBackslash'] = New-KeyRecord '\' '|' $null $null 0
    return $keys
}

# Colemak: the US layout with the Colemak letters; used when Windows has no Colemak layout
function Get-ColemakStaticKeys
{
    $keys = Get-UsLatinKeys
    $moves = [ordered]@{
        KeyE = 'f'; KeyR = 'p'; KeyT = 'g'; KeyY = 'j'; KeyU = 'l'; KeyI = 'u'; KeyO = 'y'
        KeyS = 'r'; KeyD = 's'; KeyF = 't'; KeyG = 'd'; KeyJ = 'n'; KeyK = 'e'; KeyL = 'i'; KeyN = 'k'
    }
    foreach ($name in $moves.Keys)
    {
        $letter = $moves[$name]
        $keys[$name] = New-KeyRecord $letter $letter.ToUpperInvariant() $null $null 0
    }
    $keys['KeyP'] = New-KeyRecord ';' ':' $null $null 0
    $keys['Semicolon'] = New-KeyRecord 'o' 'O' $null $null 0
    return $keys
}

# Japanese 106/109-key (JIS) Latin characters, as KBDJPN.DLL types them with the JIS layer driver
function Get-JapaneseStaticKeys
{
    $keys = Get-UsLatinKeys
    $keys.Remove('Backquote')
    $keys.Remove('IntlBackslash')
    $keys['Digit2'] = New-KeyRecord '2' '"' $null $null 0
    $keys['Digit6'] = New-KeyRecord '6' '&' $null $null 0
    $keys['Digit7'] = New-KeyRecord '7' "'" $null $null 0
    $keys['Digit8'] = New-KeyRecord '8' '(' $null $null 0
    $keys['Digit9'] = New-KeyRecord '9' ')' $null $null 0
    $keys['Digit0'] = New-KeyRecord '0' $null $null $null 0
    $keys['Minus'] = New-KeyRecord '-' '=' $null $null 0
    $keys['Equal'] = New-KeyRecord '^' '~' $null $null 0
    $keys['IntlYen'] = New-KeyRecord '\' '|' $null $null 0
    $keys['BracketLeft'] = New-KeyRecord '@' '`' $null $null 0
    $keys['BracketRight'] = New-KeyRecord '[' '{' $null $null 0
    $keys['Semicolon'] = New-KeyRecord ';' '+' $null $null 0
    $keys['Quote'] = New-KeyRecord ':' '*' $null $null 0
    $keys['Backslash'] = New-KeyRecord ']' '}' $null $null 0
    $keys['IntlRo'] = New-KeyRecord '\' '_' $null $null 0
    return $keys
}

function Test-KlidInstalled([string]$Klid)
{
    return Test-Path -LiteralPath ('HKLM:\SYSTEM\CurrentControlSet\Control\Keyboard Layouts\' + $Klid)
}

# Reads a layout from Windows; the caller unloads it when it was not loaded before
function Read-WindowsKeys([string]$Klid, [System.Collections.Generic.List[long]]$ToUnload, [long[]]$Loaded)
{
    $KLF_NOTELLSHELL = 0x80
    $hkl = [GHKeyboardLayoutGeneratorNative]::LoadKeyboardLayoutW($Klid, $KLF_NOTELLSHELL)
    if ($hkl -eq [IntPtr]::Zero)
    {
        throw "LoadKeyboardLayout failed for $Klid"
    }
    $value = $hkl.ToInt64()
    if (($Loaded -notcontains $value) -and (-not $ToUnload.Contains($value)))
    {
        $ToUnload.Add($value)
    }
    $languageId = [Convert]::ToInt64($Klid.Substring(4), 16)
    if (($value -band 0xFFFF) -ne $languageId)
    {
        throw ('LoadKeyboardLayout returned {0:X8} for {1}' -f $value, $Klid)
    }

    $keys = [ordered]@{}
    foreach ($entry in $scanCodes)
    {
        $texts = @($null, $null, $null, $null)
        $dead = 0
        for ($level = 0; $level -lt 4; $level++)
        {
            $isDead = $false
            $texts[$level] = [GHKeyboardLayoutGeneratorNative]::ReadLevel($hkl, [uint32]$entry[1], $level, [ref]$isDead)
            if ($isDead)
            {
                $dead = $dead -bor (1 -shl $level)
            }
        }
        $keys[$entry[0]] = New-KeyRecord $texts[0] $texts[1] $texts[2] $texts[3] $dead
    }
    return $keys
}

function ConvertTo-CsString([string]$Text)
{
    if ([string]::IsNullOrEmpty($Text))
    {
        return 'null'
    }
    $sb = New-Object System.Text.StringBuilder
    [void]$sb.Append('"')
    foreach ($c in $Text.ToCharArray())
    {
        $code = [int]$c
        if ($c -eq '"' -or $c -eq '\')
        {
            [void]$sb.Append('\').Append($c)
        }
        elseif ($code -ge 0x20 -and $code -le 0x7E)
        {
            [void]$sb.Append($c)
        }
        else
        {
            [void]$sb.Append('\u').Append($code.ToString('X4', [System.Globalization.CultureInfo]::InvariantCulture))
        }
    }
    [void]$sb.Append('"')
    return $sb.ToString()
}

function ConvertTo-DeadKeysExpression([int]$Dead)
{
    if ($Dead -eq 0)
    {
        return 'GHKeyboardDeadKeys.None'
    }
    $names = @('Base', 'Shift', 'AltGr', 'AltGrShift')
    $parts = New-Object System.Collections.Generic.List[string]
    for ($level = 0; $level -lt 4; $level++)
    {
        if (($Dead -band (1 -shl $level)) -ne 0)
        {
            $parts.Add('GHKeyboardDeadKeys.' + $names[$level])
        }
    }
    return [string]::Join(' | ', $parts.ToArray())
}

function Get-MethodName([string]$Id)
{
    $name = 'Create'
    foreach ($part in $Id.Split('-'))
    {
        $name += $part.Substring(0, 1).ToUpperInvariant() + $part.Substring(1)
    }
    return $name
}

function Get-FormFactor([hashtable]$Layout, $Keys)
{
    if ($Layout.Form -ne 'Auto')
    {
        return $Layout.Form
    }
    $intl = $Keys['IntlBackslash']
    $backslash = $Keys['Backslash']
    if ($null -eq $intl -or $null -eq $intl.Texts[0])
    {
        return 'Ansi'
    }
    if ($null -ne $backslash -and $intl.Texts[0] -ceq $backslash.Texts[0] -and $intl.Texts[1] -ceq $backslash.Texts[1])
    {
        return 'Ansi'
    }
    return 'Iso'
}

$loaded = [GHKeyboardLayoutGeneratorNative]::GetLoadedLayouts()
$originalLayout = [GHKeyboardLayoutGeneratorNative]::GetKeyboardLayout(0)
$toUnload = New-Object 'System.Collections.Generic.List[long]'
$results = New-Object System.Collections.Generic.List[object]

try
{
    foreach ($layout in $layouts)
    {
        $klid = $layout.Klids[0]
        $source = 'Windows'
        if ($layout.Static -eq 'Japanese')
        {
            $keys = Get-JapaneseStaticKeys
            $source = 'Static'
        }
        elseif (Test-KlidInstalled $klid)
        {
            $keys = Read-WindowsKeys $klid $toUnload $loaded
        }
        elseif ($layout.Static -eq 'Colemak')
        {
            $keys = Get-ColemakStaticKeys
            $source = 'Static'
        }
        else
        {
            throw "Keyboard layout $klid ($($layout.Name)) is not installed and has no static table"
        }
        Write-Host ('{0,-12} {1,-8} {2}' -f $layout.Id, $source, $layout.Name)
        $results.Add(@{ Layout = $layout; KeyTable = $keys; Source = $source; FormFactor = (Get-FormFactor $layout $keys) })
    }
}
finally
{
    [void][GHKeyboardLayoutGeneratorNative]::ActivateKeyboardLayout($originalLayout, 0)
    foreach ($value in $toUnload)
    {
        [void][GHKeyboardLayoutGeneratorNative]::UnloadKeyboardLayout([IntPtr]$value)
    }
}

$lines = New-Object System.Collections.Generic.List[string]
$lines.Add('// <auto-generated>')
$lines.Add('// Generated by Generate-GHKeyboardLayouts.ps1 from the keyboard layouts of Windows. Do not edit by hand:')
$lines.Add('// change the script and run it again.')
$lines.Add('// </auto-generated>')
$lines.Add('')
$lines.Add('namespace GnollHackX')
$lines.Add('{')
$lines.Add('    public sealed partial class GHKeyboardLayout')
$lines.Add('    {')
$lines.Add('        private static GHKeyboardLayout[] CreateBuiltInLayouts()')
$lines.Add('        {')
$lines.Add('            return new GHKeyboardLayout[]')
$lines.Add('            {')
foreach ($result in $results)
{
    $lines.Add('                ' + (Get-MethodName $result.Layout.Id) + '(),')
}
$lines.Add('            };')
$lines.Add('        }')

foreach ($result in $results)
{
    $layout = $result.Layout
    $sourceText = 'Windows KLID ' + $layout.Klids[0]
    if ($result.Source -eq 'Static')
    {
        $sourceText = 'the static table in the script'
    }
    $klidList = [string]::Join(', ', [string[]]@($layout.Klids | ForEach-Object { '"' + $_ + '"' }))
    $latin = 'false'
    if ($layout.Latin)
    {
        $latin = 'true'
    }
    $lines.Add('')
    $lines.Add('        /* ' + $layout.Name + ', from ' + $sourceText + ' */')
    $lines.Add('        private static GHKeyboardLayout ' + (Get-MethodName $layout.Id) + '()')
    $lines.Add('        {')
    $lines.Add('            GHKeyboardLayout layout = new GHKeyboardLayout(' + (ConvertTo-CsString $layout.Id) + ', ' +
        (ConvertTo-CsString $layout.Name) + ', GHKeyboardFormFactor.' + $result.FormFactor + ', ' + $latin + ');')
    $lines.Add('            layout.SetWindowsKlids(' + $klidList + ');')
    foreach ($entry in $scanCodes)
    {
        $record = $result.KeyTable[$entry[0]]
        if ($null -eq $record)
        {
            continue
        }
        $texts = $record.Texts
        if ($null -eq $texts[0] -and $null -eq $texts[1] -and $null -eq $texts[2] -and $null -eq $texts[3])
        {
            continue
        }
        $lines.Add('            layout.SetKey(GHPhysicalKey.' + $entry[0] + ', ' + (ConvertTo-CsString $texts[0]) + ', ' +
            (ConvertTo-CsString $texts[1]) + ', ' + (ConvertTo-CsString $texts[2]) + ', ' + (ConvertTo-CsString $texts[3]) + ', ' +
            (ConvertTo-DeadKeysExpression $record.Dead) + ');')
    }
    $lines.Add('            return layout;')
    $lines.Add('        }')
}
$lines.Add('    }')
$lines.Add('}')

$content = [string]::Join("`r`n", $lines.ToArray()) + "`r`n"
$encoding = New-Object System.Text.UTF8Encoding($false)
$fullPath = [System.IO.Path]::GetFullPath($OutputPath)
[System.IO.File]::WriteAllText($fullPath, $content, $encoding)
Write-Host "Wrote $fullPath"
