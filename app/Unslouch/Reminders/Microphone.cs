using System.Runtime.InteropServices;

namespace Unslouch.Reminders;

/// <summary>
/// Tells if any program is using a microphone, which usually means a call. It only reads the
/// list that Windows keeps. It never opens the microphone or hears anything.
/// </summary>
public static class Microphone
{
    private const int Capture = 1; // eCapture: microphones, not speakers
    private const int PluggedIn = 1; // DEVICE_STATE_ACTIVE
    private const int InUse = 1; // AudioSessionStateActive
    private const int AnyServer = 0x17; // CLSCTX_ALL

    public static bool IsInUse()
    {
        try
        {
            var devices = (IDeviceEnumerator)new DeviceEnumerator();
            devices.EnumAudioEndpoints(Capture, PluggedIn, out IDeviceCollection microphones);
            microphones.GetCount(out int count);
            for (int i = 0; i < count; i++)
            {
                microphones.Item(i, out IDevice microphone);
                if (HasActiveSession(microphone))
                {
                    return true;
                }
            }
        }
        catch (COMException)
        {
            // For example a headset that was just unplugged. The next check is a second later.
        }
        return false;
    }

    private static bool HasActiveSession(IDevice microphone)
    {
        Guid wanted = typeof(ISessionManager).GUID;
        microphone.Activate(ref wanted, AnyServer, 0, out object manager);
        ((ISessionManager)manager).GetSessionEnumerator(out ISessionList sessions);
        sessions.GetCount(out int count);
        for (int i = 0; i < count; i++)
        {
            sessions.GetSession(i, out ISession session);
            session.GetState(out int state);
            if (state == InUse)
            {
                return true;
            }
        }
        return false;
    }

    // Windows' own audio interfaces. Only the methods used here, and those before them,
    // because the order must match.

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class DeviceEnumerator;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDeviceEnumerator
    {
        void EnumAudioEndpoints(int direction, int states, out IDeviceCollection devices);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDeviceCollection
    {
        void GetCount(out int count);
        void Item(int index, out IDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevice
    {
        void Activate(
            ref Guid id, int context, nint options, [MarshalAs(UnmanagedType.IUnknown)] out object result);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISessionManager
    {
        void GetAudioSessionControl(nint session, int flags, out nint control);
        void GetSimpleAudioVolume(nint session, int flags, out nint volume);
        void GetSessionEnumerator(out ISessionList sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISessionList
    {
        void GetCount(out int count);
        void GetSession(int index, out ISession session);
    }

    [ComImport, Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISession
    {
        void GetState(out int state);
    }
}
