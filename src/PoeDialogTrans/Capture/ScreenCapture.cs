using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using PoeDialogTrans.Logging;
using Windows.Graphics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using Windows.Security.Authorization.AppCapabilityAccess;
using WinRT;

namespace PoeDialogTrans.Capture;

/// <summary>Copies the picture of the game window, or of the primary screen, with Windows.Graphics.Capture.</summary>
/// <remarks>
/// The class reads the screen only. It does not read the memory of the game and sends no input.
/// A GDI copy of the full screen takes 44 ms at 3840 by 2160 pixels and holds up the composition of the screen, so the game drops frames.
/// Windows.Graphics.Capture does not hold it up.
/// </remarks>
public sealed class ScreenCapture : IDisposable
{
    private const string GameTitlePrefix = "Path of Exile";
    // One picture is in use while Windows writes the next one.
    private const int PoolBuffers = 2;
    // A capture waits at most 10 x 5 ms for a fresh picture. That is longer than one frame at 60 Hz (17 ms). A test chose the value.
    private const int FreshFrameTries = 10;
    private const int FreshFrameWaitMilliseconds = 5;

    private IDirect3DDevice? device;
    private GraphicsCaptureItem? item;
    private Direct3D11CaptureFramePool? pool;
    private GraphicsCaptureSession? session;
    private SizeInt32 poolSize;
    // The window or monitor of the running session. Zero when there is no session, or after the item closed.
    private IntPtr target;
    private bool borderlessRequested;

    // All captures of the same size use one buffer.
    // Thus a capture overwrites the pixels of the frame from the capture before it.
    private byte[] buffer = [];
    private Frame? last;

    /// <summary>Captures the foreground window, when the title of that window starts with the name of the game.</summary>
    /// <returns>
    /// The frame, or null when a different window is in front or the capture failed.
    /// The same frame object as the last call when the window did not change since then.
    /// </returns>
    public async Task<Frame?> CaptureGameWindowAsync()
    {
        IntPtr window = GetForegroundWindow();
        if (window == IntPtr.Zero || !WindowTitle(window).StartsWith(GameTitlePrefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        // The picture of a window covers its visible frame, which is smaller than GetWindowRect by the invisible resize border.
        if (DwmGetWindowAttribute(window, DwmwaExtendedFrameBounds, out RECT bounds, Marshal.SizeOf<RECT>()) != 0)
        {
            return null;
        }

        return await CaptureAsync(window, isMonitor: false, bounds.Left, bounds.Top);
    }

    /// <summary>Captures the primary screen, also when the game is not in front.</summary>
    /// <returns>The frame, or null when the capture failed. The same frame object as the last call when the screen did not change.</returns>
    public async Task<Frame?> CapturePrimaryScreenAsync()
    {
        IntPtr monitor = MonitorFromPoint(default, MonitorDefaultToPrimary);
        var info = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
        if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info))
        {
            return null;
        }

        return await CaptureAsync(monitor, isMonitor: true, info.Monitor.Left, info.Monitor.Top);
    }

    public void Dispose()
    {
        StopSession();
        (device as IDisposable)?.Dispose();
        device = null;
    }

    private async Task<Frame?> CaptureAsync(IntPtr handle, bool isMonitor, int originX, int originY)
    {
        if (handle != target || session is null)
        {
            try
            {
                await StartAsync(handle, isMonitor);
            }
            catch (Exception e) when (e is COMException or ArgumentException or InvalidOperationException or UnauthorizedAccessException)
            {
                AppLog.Write($"Screen capture could not start: {e.Message}");
                StopSession();
                return null;
            }
        }

        Direct3D11CaptureFramePool framePool = pool!;
        // The pool holds the pictures from the time after the last capture. They are old, so the capture drops them
        // and waits for the next one, which Windows writes as soon as a buffer is free again.
        for (Direct3D11CaptureFrame? old = framePool.TryGetNextFrame(); old is not null; old = framePool.TryGetNextFrame())
        {
            old.Dispose();
        }

        Direct3D11CaptureFrame? fresh = framePool.TryGetNextFrame();
        for (int i = 0; fresh is null && i < FreshFrameTries; i++)
        {
            await Task.Delay(FreshFrameWaitMilliseconds);
            fresh = framePool.TryGetNextFrame();
        }

        // Windows writes no picture when the window did not change.
        if (fresh is null)
        {
            return last;
        }

        using (fresh)
        {
            // A window that changed its size needs buffers of the new size. The picture in the old buffers is not complete.
            if (fresh.ContentSize.Width != poolSize.Width || fresh.ContentSize.Height != poolSize.Height)
            {
                poolSize = fresh.ContentSize;
                framePool.Recreate(device, DirectXPixelFormat.B8G8R8A8UIntNormalized, PoolBuffers, poolSize);
                return last;
            }

            using SoftwareBitmap bitmap = await SoftwareBitmap.CreateCopyFromSurfaceAsync(fresh.Surface, BitmapAlphaMode.Ignore);
            int length = bitmap.PixelWidth * bitmap.PixelHeight * 4;
            if (buffer.Length != length)
            {
                buffer = new byte[length];
            }

            bitmap.CopyToBuffer(buffer.AsBuffer());
            last = new Frame(buffer, bitmap.PixelWidth, bitmap.PixelHeight, originX, originY);
            return last;
        }
    }

    private async Task StartAsync(IntPtr handle, bool isMonitor)
    {
        StopSession();
        if (!borderlessRequested)
        {
            borderlessRequested = true;
            // Without this permission, Windows draws a yellow border around the captured window.
            AppCapabilityAccessStatus access = await GraphicsCaptureAccess.RequestAccessAsync(GraphicsCaptureAccessKind.Borderless);
            if (access != AppCapabilityAccessStatus.Allowed)
            {
                AppLog.Write($"Capture without the yellow border is not allowed: {access}");
            }
        }

        device ??= CreateDevice();
        item = CreateItem(handle, isMonitor);
        item.Closed += (_, _) => target = IntPtr.Zero;
        poolSize = item.Size;
        pool = Direct3D11CaptureFramePool.CreateFreeThreaded(device, DirectXPixelFormat.B8G8R8A8UIntNormalized, PoolBuffers, poolSize);
        session = pool.CreateCaptureSession(item);
        session.IsCursorCaptureEnabled = false;
        session.IsBorderRequired = false;
        session.StartCapture();
        target = handle;
        last = null;
    }

    private void StopSession()
    {
        session?.Dispose();
        pool?.Dispose();
        session = null;
        pool = null;
        item = null;
        target = IntPtr.Zero;
        last = null;
    }

    /// <summary>Makes the Direct3D device that the frame pool needs, from a hardware Direct3D 11 device.</summary>
    private static IDirect3DDevice CreateDevice()
    {
        Marshal.ThrowExceptionForHR(D3D11CreateDevice(
            IntPtr.Zero, D3DDriverTypeHardware, IntPtr.Zero, D3D11CreateDeviceBgraSupport, IntPtr.Zero, 0, D3D11SdkVersion,
            out IntPtr d3dDevice, out _, out IntPtr context));
        try
        {
            Guid dxgiDeviceIid = DxgiDeviceIid;
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(d3dDevice, in dxgiDeviceIid, out IntPtr dxgiDevice));
            try
            {
                Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgiDevice, out IntPtr inspectable));
                try
                {
                    return MarshalInterface<IDirect3DDevice>.FromAbi(inspectable);
                }
                finally
                {
                    Marshal.Release(inspectable);
                }
            }
            finally
            {
                Marshal.Release(dxgiDevice);
            }
        }
        finally
        {
            Marshal.Release(context);
            Marshal.Release(d3dDevice);
        }
    }

    /// <summary>Makes the capture item for a window or a monitor, through the interop interface of the activation factory.</summary>
    private static GraphicsCaptureItem CreateItem(IntPtr handle, bool isMonitor)
    {
        const string ClassName = "Windows.Graphics.Capture.GraphicsCaptureItem";
        Marshal.ThrowExceptionForHR(WindowsCreateString(ClassName, ClassName.Length, out IntPtr className));
        IGraphicsCaptureItemInterop interop;
        try
        {
            Guid interopIid = typeof(IGraphicsCaptureItemInterop).GUID;
            Marshal.ThrowExceptionForHR(RoGetActivationFactory(className, ref interopIid, out IntPtr factory));
            try
            {
                interop = (IGraphicsCaptureItemInterop)Marshal.GetObjectForIUnknown(factory);
            }
            finally
            {
                Marshal.Release(factory);
            }
        }
        finally
        {
            WindowsDeleteString(className);
        }

        Guid itemIid = GraphicsCaptureItemIid;
        IntPtr raw = isMonitor ? interop.CreateForMonitor(handle, ref itemIid) : interop.CreateForWindow(handle, ref itemIid);
        try
        {
            return GraphicsCaptureItem.FromAbi(raw);
        }
        finally
        {
            Marshal.Release(raw);
        }
    }

    private static string WindowTitle(IntPtr window)
    {
        var title = new StringBuilder(256);
        GetWindowText(window, title, title.Capacity);
        return title.ToString();
    }

    // D3D_DRIVER_TYPE_HARDWARE, D3D11_CREATE_DEVICE_BGRA_SUPPORT, D3D11_SDK_VERSION, DWMWA_EXTENDED_FRAME_BOUNDS,
    // and MONITOR_DEFAULTTOPRIMARY from the Windows headers.
    private const int D3DDriverTypeHardware = 1;
    private const uint D3D11CreateDeviceBgraSupport = 0x20;
    private const uint D3D11SdkVersion = 7;
    private const int DwmwaExtendedFrameBounds = 9;
    private const uint MonitorDefaultToPrimary = 1;

    // The interface IDs of IDXGIDevice and IGraphicsCaptureItem from the Windows headers.
    private static readonly Guid DxgiDeviceIid = new("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
    private static readonly Guid GraphicsCaptureItemIid = new("79c3f95b-31f7-4ec2-a464-632ef5d30760");

    [ComImport]
    [Guid("3628e81b-3cac-4c60-b7f4-23ce0e0c3356")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IGraphicsCaptureItemInterop
    {
        IntPtr CreateForWindow(IntPtr window, ref Guid iid);

        IntPtr CreateForMonitor(IntPtr monitor, ref Guid iid);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int Size;
        public RECT Monitor;
        public RECT Work;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr window, StringBuilder text, int maxCount);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(POINT point, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out RECT value, int size);

    [DllImport("d3d11.dll", ExactSpelling = true)]
    private static extern int D3D11CreateDevice(
        IntPtr adapter, int driverType, IntPtr software, uint flags, IntPtr featureLevels, uint featureLevelCount,
        uint sdkVersion, out IntPtr device, out int featureLevel, out IntPtr immediateContext);

    [DllImport("d3d11.dll", ExactSpelling = true)]
    private static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgiDevice, out IntPtr graphicsDevice);

    [DllImport("combase.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int WindowsCreateString(string source, int length, out IntPtr hstring);

    [DllImport("combase.dll", ExactSpelling = true)]
    private static extern int WindowsDeleteString(IntPtr hstring);

    [DllImport("combase.dll", ExactSpelling = true)]
    private static extern int RoGetActivationFactory(IntPtr activatableClassId, ref Guid iid, out IntPtr factory);
}
