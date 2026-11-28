using System.Diagnostics;
using System.Text;
using Android.Content;
using Android.Graphics;
using Android.Util;
using Android.Views;
using WebGpuSharp;
using WgpuSurface = WebGpuSharp.Surface;
using WgpuAdapter = WebGpuSharp.Adapter;

namespace InstancedQuads.Android;

/// <summary>
/// Hosts the WebGPU render loop on a background thread. The Android surface is
/// handed to Dawn as an <c>ANativeWindow</c>.
/// </summary>
internal sealed class QuadSurfaceView : SurfaceView, ISurfaceHolderCallback
{
    private const string LogTag = "InstancedQuads";
    private const string Controls = "+1000 / -1000 buttons";
    private const double FrameBudgetMs = 1000.0 / 60.0;

    private readonly object _gate = new();
    private readonly ManualResetEventSlim _wake = new(false);
    private readonly ManualResetEventSlim _surfaceTornDown = new(true);
    private readonly Thread _renderThread;

    private bool _quit;
    private bool _surfaceValid;
    private nint _pendingWindow;
    private int _width;
    private int _height;
    private int _addRequests;
    private int _removeRequests;

    public QuadSurfaceView(Context context) : base(context)
    {
        Holder?.AddCallback(this);

        _renderThread = new Thread(RenderThreadMain)
        {
            IsBackground = true,
            Name = "WebGPU render",
        };
        _renderThread.Start();
    }

    public void RequestAdd(int count) => Interlocked.Add(ref _addRequests, count);

    public void RequestRemove(int count) => Interlocked.Add(ref _removeRequests, count);

    public void SurfaceCreated(ISurfaceHolder holder)
    {
        var window = AndroidSurfaceFactory.CreateNativeWindow(holder.Surface!);

        lock (_gate)
        {
            if (_pendingWindow != 0)
            {
                AndroidSurfaceFactory.ReleaseNativeWindow(_pendingWindow);
            }

            _pendingWindow = window;
            _width = Math.Max(Width, 1);
            _height = Math.Max(Height, 1);
            _surfaceValid = window != 0;
        }

        _surfaceTornDown.Reset();
        _wake.Set();
    }

    public void SurfaceChanged(ISurfaceHolder holder, Format format, int width, int height)
    {
        lock (_gate)
        {
            _width = Math.Max(width, 1);
            _height = Math.Max(height, 1);
        }

        _wake.Set();
    }

    public void SurfaceDestroyed(ISurfaceHolder holder)
    {
        lock (_gate)
        {
            _surfaceValid = false;
        }

        _wake.Set();

        // Let the render thread drop Dawn's surface before Android invalidates the window.
        _surfaceTornDown.Wait(500);
    }

    /// <summary>
    /// Stops the render thread. Call from the activity's OnDestroy.
    /// </summary>
    public void Stop()
    {
        lock (_gate)
        {
            _quit = true;
        }

        _wake.Set();
        _renderThread.Join(3000);
    }

    private void RenderThreadMain()
    {
        Instance? instance = null;
        WgpuAdapter? adapter = null;
        Device? device = null;
        Queue? queue = null;
        QuadScene? scene = null;
        WgpuSurface? surface = null;
        TextureFormat format = default;
        nint nativeWindow = 0;
        uint width = 0;
        uint height = 0;

        var clock = Stopwatch.StartNew();
        var lastFrame = clock.Elapsed.TotalSeconds;
        var fpsWindow = lastFrame;
        var frames = 0;
        var fps = 0.0;

        void ConfigureSurface()
        {
            if (surface is null || device is null || width == 0 || height == 0)
            {
                return;
            }

            surface.Configure(new SurfaceConfiguration
            {
                Device = device,
                Format = format,
                Width = width,
                Height = height,
                Usage = TextureUsage.RenderAttachment,
                PresentMode = PresentMode.Fifo,
                AlphaMode = CompositeAlphaMode.Auto,
            });
        }

        void TeardownSurface()
        {
            if (surface is not null)
            {
                try
                {
                    surface.Unconfigure();
                }
                catch (Exception ex)
                {
                    Log.Warn(LogTag, "Surface unconfigure failed: " + ex.Message);
                }

                surface = null;
            }

            if (nativeWindow != 0)
            {
                AndroidSurfaceFactory.ReleaseNativeWindow(nativeWindow);
                nativeWindow = 0;
            }
        }

        try
        {
            while (true)
            {
                bool quit;
                bool valid;
                nint pending;
                int viewWidth;
                int viewHeight;

                lock (_gate)
                {
                    quit = _quit;
                    valid = _surfaceValid;
                    pending = _pendingWindow;
                    _pendingWindow = 0;
                    viewWidth = _width;
                    viewHeight = _height;
                }

                if (quit)
                {
                    if (pending != 0)
                    {
                        AndroidSurfaceFactory.ReleaseNativeWindow(pending);
                    }

                    break;
                }

                if (!valid)
                {
                    if (pending != 0)
                    {
                        AndroidSurfaceFactory.ReleaseNativeWindow(pending);
                    }

                    TeardownSurface();
                    _surfaceTornDown.Set();
                    _wake.Wait(250);
                    _wake.Reset();
                    continue;
                }

                if (pending != 0)
                {
                    TeardownSurface();
                    nativeWindow = pending;

                    instance ??= WebGPU.CreateInstance()
                        ?? throw new InvalidOperationException("Failed to create the WebGPU instance.");

                    surface = AndroidSurfaceFactory.Create(instance, nativeWindow);

                    if (device is null)
                    {
                        adapter = instance.RequestAdapterSync(new RequestAdapterOptions
                        {
                            CompatibleSurface = surface,
                            PowerPreference = PowerPreference.HighPerformance,
                        });

                        device = adapter.RequestDeviceSync(new DeviceDescriptor
                        {
                            UncapturedErrorCallback = (type, message) =>
                                Log.Error(LogTag, $"WebGPU error ({type}): {Encoding.UTF8.GetString(message)}"),
                            DeviceLostCallback = (reason, message) =>
                                Log.Error(LogTag, $"Device lost ({reason}): {Encoding.UTF8.GetString(message)}"),
                        });

                        queue = device.GetQueue()
                            ?? throw new InvalidOperationException("Failed to get the WebGPU queue.");

                        var capabilities = surface.GetCapabilities(adapter)
                            ?? throw new InvalidOperationException("Failed to query surface capabilities.");

                        format = capabilities.Formats[0];
                        scene = new QuadScene(device, queue, format);
                        Log.Info(LogTag, "WebGPU device created.");
                    }

                    width = (uint)Math.Max(viewWidth, 1);
                    height = (uint)Math.Max(viewHeight, 1);
                    ConfigureSurface();
                    _surfaceTornDown.Set();
                }

                if (device is null || surface is null || scene is null)
                {
                    _wake.Wait(100);
                    _wake.Reset();
                    continue;
                }

                if (viewWidth != width || viewHeight != height)
                {
                    width = (uint)Math.Max(viewWidth, 1);
                    height = (uint)Math.Max(viewHeight, 1);
                    ConfigureSurface();
                }

                var add = Interlocked.Exchange(ref _addRequests, 0);
                if (add != 0)
                {
                    Log.Info(LogTag, $"quads: {scene.AddQuads(add):N0}");
                }

                var remove = Interlocked.Exchange(ref _removeRequests, 0);
                if (remove != 0)
                {
                    Log.Info(LogTag, $"quads: {scene.RemoveQuads(remove):N0}");
                }

                var frameStart = clock.Elapsed.TotalSeconds;
                var dt = (float)Math.Min(frameStart - lastFrame, 0.1);
                lastFrame = frameStart;

                try
                {
                    scene.Frame(surface, width, height, dt, fps, Controls);
                }
                catch (Exception ex)
                {
                    Log.Error(LogTag, ex.ToString());
                }

                frames++;
                if (frameStart - fpsWindow >= 0.5)
                {
                    fps = frames / (frameStart - fpsWindow);
                    fpsWindow = frameStart;
                    frames = 0;
                }

                var workMs = (clock.Elapsed.TotalSeconds - frameStart) * 1000.0;
                if (workMs < FrameBudgetMs - 1.0)
                {
                    Thread.Sleep((int)(FrameBudgetMs - workMs));
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error(LogTag, "Render thread failed: " + ex);
        }
        finally
        {
            nint pending;
            lock (_gate)
            {
                pending = _pendingWindow;
                _pendingWindow = 0;
            }

            if (pending != 0)
            {
                AndroidSurfaceFactory.ReleaseNativeWindow(pending);
            }

            TeardownSurface();
            _surfaceTornDown.Set();
        }
    }
}
