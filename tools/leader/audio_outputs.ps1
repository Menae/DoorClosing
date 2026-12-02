# Mutes and unmutes every active audio output on this PC (the user sleeps near it; see DEVELOPMENT).
#   status  : list each output with mute, volume and which one is the default
#   mute    : save each output's mute state to -StatePath, then mute them all
#   restore : put back the states saved by mute
#   unmute  : unmute every output (use when the saved state is lost or wrong)
# Only mute is changed. Volume levels are never touched.
param([ValidateSet('status', 'mute', 'restore', 'unmute')][string]$Mode = 'status',
      [string]$StatePath = (Join-Path $env:TEMP 'homecoming-audio-state.txt'))

Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
[Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ILeaderEndpointVolume {
  int RegisterControlChangeNotify(IntPtr p); int UnregisterControlChangeNotify(IntPtr p);
  int GetChannelCount(out uint c); int SetMasterVolumeLevel(float l, Guid g); int SetMasterVolumeLevelScalar(float l, Guid g);
  int GetMasterVolumeLevel(out float l); int GetMasterVolumeLevelScalar(out float l);
  int SetChannelVolumeLevel(uint c, float l, Guid g); int SetChannelVolumeLevelScalar(uint c, float l, Guid g);
  int GetChannelVolumeLevel(uint c, out float l); int GetChannelVolumeLevelScalar(uint c, out float l);
  int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, Guid g); int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
}
[Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ILeaderDevice { int Activate(ref Guid id, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); int OpenPropertyStore(int a, out IntPtr s); int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id); int GetState(out int s); }
[Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ILeaderDeviceCollection { int GetCount(out uint c); int Item(uint i, out ILeaderDevice d); }
[Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ILeaderDeviceEnumerator { int EnumAudioEndpoints(int flow, int mask, out ILeaderDeviceCollection c); int GetDefaultAudioEndpoint(int flow, int role, out ILeaderDevice d); }
[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class LeaderDeviceEnumerator {}
public static class LeaderAudio {
  static IEnumerable<KeyValuePair<string, ILeaderEndpointVolume>> All() {
    var e = (ILeaderDeviceEnumerator)new LeaderDeviceEnumerator(); ILeaderDeviceCollection c; e.EnumAudioEndpoints(0, 1, out c);
    uint n; c.GetCount(out n); var iid = typeof(ILeaderEndpointVolume).GUID;
    for (uint i = 0; i < n; i++) { ILeaderDevice d; c.Item(i, out d); string id; d.GetId(out id); object o; d.Activate(ref iid, 23, IntPtr.Zero, out o); yield return new KeyValuePair<string, ILeaderEndpointVolume>(id, (ILeaderEndpointVolume)o); }
  }
  public static string DefaultId() { var e = (ILeaderDeviceEnumerator)new LeaderDeviceEnumerator(); ILeaderDevice d; e.GetDefaultAudioEndpoint(0, 1, out d); string id; d.GetId(out id); return id; }
  public static List<string> Rows() {
    var r = new List<string>();
    foreach (var p in All()) { bool m; p.Value.GetMute(out m); float s; p.Value.GetMasterVolumeLevelScalar(out s); r.Add(p.Key + "|" + m + "|" + Math.Round(s * 100)); }
    return r;
  }
  // PowerShell passes $null to a string parameter as "", so the "all outputs" case is an empty id.
  public static void Set(string id, bool mute) { foreach (var p in All()) if (string.IsNullOrEmpty(id) || p.Key == id) p.Value.SetMute(mute, Guid.Empty); }
}
"@

function Get-OutputName([string]$id) {
    $guid = ($id -split '\.')[-1]
    $props = Get-ItemProperty -Path "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\$guid\Properties" -ErrorAction SilentlyContinue
    if ($null -eq $props) { return $guid }
    "$($props.'{a45c254e-df1c-4efd-8020-67d146a850e0},2') ($($props.'{b3f8fa53-0004-438e-9003-51a46e139bfc},6'))"
}

function Show-Outputs {
    $default = [LeaderAudio]::DefaultId()
    foreach ($row in [LeaderAudio]::Rows()) {
        $id, $muted, $volume = $row -split '\|'
        $mark = if ($id -eq $default) { 'DEFAULT' } else { '' }
        '{0,-8} muted={1,-5} vol={2,3}  {3}' -f $mark, $muted, $volume, (Get-OutputName $id)
    }
}

switch ($Mode) {
    'status' { Show-Outputs }
    'mute' {
        $rows = [LeaderAudio]::Rows()
        $rows | ForEach-Object { $id, $muted, $null = $_ -split '\|'; "$id=$muted" } | Set-Content -Encoding utf8 $StatePath
        [LeaderAudio]::Set('', $true)
        "muted $($rows.Count) outputs; previous state saved to $StatePath"
    }
    'restore' {
        if (-not (Test-Path $StatePath)) { throw "No saved state at $StatePath. Use -Mode unmute instead." }
        Get-Content -Encoding utf8 $StatePath | ForEach-Object { $id, $muted = $_.Trim([char]0xFEFF) -split '=', 2; [LeaderAudio]::Set($id, [bool]::Parse($muted)) }
        "restored from $StatePath"
        Show-Outputs
    }
    'unmute' { [LeaderAudio]::Set('', $false); 'unmuted every output'; Show-Outputs }
}
