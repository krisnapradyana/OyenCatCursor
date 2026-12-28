using System;
using System.Runtime.InteropServices;

namespace Oyen;

/// Reads the system volume and reports when the user changes it. Never sets it.
sealed class Volume
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDeviceEnumerator
    {
        void EnumAudioEndpoints_();
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int context, IntPtr args, [MarshalAs(UnmanagedType.IUnknown)] out object result);
        void OpenPropertyStore_();
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEndpointVolume
    {
        void RegisterControlChangeNotify_(); void UnregisterControlChangeNotify_(); void GetChannelCount_();
        void SetMasterVolumeLevel_(); void SetMasterVolumeLevelScalar_(); void GetMasterVolumeLevel_();
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        void SetChannelVolumeLevel_(); void SetChannelVolumeLevelScalar_(); void GetChannelVolumeLevel_(); void GetChannelVolumeLevelScalar_();
        void SetMute_();
        [PreserveSig] int GetMute(out int muted);
    }

    IEndpointVolume _endpoint;
    string _device;
    float _level = -1;
    int _muted, _polls;

    public float Level => _level;
    public bool Muted => _muted != 0;

    /// Call regularly. True when level or mute changed on the same output device.
    public bool Changed()
    {
        try
        {
            if (_endpoint == null || ++_polls % 30 == 0) Connect(); // notice headphones being plugged in
            if (_endpoint == null || _endpoint.GetMasterVolumeLevelScalar(out float level) != 0 || _endpoint.GetMute(out int muted) != 0) { _endpoint = null; return false; }
            bool changed = _level >= 0 && (MathF.Abs(level - _level) > 0.001f || muted != _muted);
            _level = level; _muted = muted;
            return changed;
        }
        catch (Exception e) when (e is COMException or InvalidCastException) { _endpoint = null; return false; }
    }

    void Connect()
    {
        var devices = (IDeviceEnumerator)new DeviceEnumerator();
        if (devices.GetDefaultAudioEndpoint(0, 1, out var device) != 0) { _endpoint = null; return; } // no sound output
        device.GetId(out string id);
        if (_endpoint != null && id == _device) return;
        var iid = typeof(IEndpointVolume).GUID;
        if (device.Activate(ref iid, 23, IntPtr.Zero, out object o) != 0) { _endpoint = null; return; }
        _endpoint = (IEndpointVolume)o;
        _device = id;
        _level = -1;
    }
}
