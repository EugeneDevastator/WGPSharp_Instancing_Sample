using System.Text;
using SDL;
using WebGpuSharp;
using static SDL.SDL3;

namespace InstancedQuads;

/// <summary>
/// Owns the WebGPU instance/device/surface and drives one frame.
/// </summary>
internal sealed unsafe class GpuApp : IDisposable
{
    private readonly Instance _instance;
    private readonly Surface _surface;
    private readonly Adapter _adapter;
    private readonly Device _device;
    private readonly Queue _queue;
    private readonly QuadScene _scene;
    private readonly TextureFormat _surfaceFormat;
    private readonly nint _metalView;

    private uint _width;
    private uint _height;

    private const string Controls = "A = +1000   D = -1000   ESC = quit";

    public int QuadCount => _scene.Count;

    public GpuApp(SDL_Window* window)
    {
        int width, height;
        if (!SDL_GetWindowSizeInPixels(window, &width, &height))
        {
            throw new InvalidOperationException($"Failed to query window size: {SDL_GetError()}");
        }

        _width = (uint)Math.Max(width, 1);
        _height = (uint)Math.Max(height, 1);

        _instance = WebGPU.CreateInstance()
            ?? throw new InvalidOperationException("Failed to create a WebGPU instance.");

        _surface = SurfaceFactory.Create(_instance, window, out _metalView);

        _adapter = _instance.RequestAdapterSync(new RequestAdapterOptions
        {
            CompatibleSurface = _surface,
            PowerPreference = PowerPreference.HighPerformance,
        });

        _device = _adapter.RequestDeviceSync(new DeviceDescriptor
        {
            UncapturedErrorCallback = (type, message) =>
                Console.Error.WriteLine($"WebGPU error ({type}): {Encoding.UTF8.GetString(message)}"),
            DeviceLostCallback = (reason, message) =>
                Console.Error.WriteLine($"WebGPU device lost ({reason}): {Encoding.UTF8.GetString(message)}"),
        });

        _queue = _device.GetQueue()
            ?? throw new InvalidOperationException("Failed to get the WebGPU queue.");

        var capabilities = _surface.GetCapabilities(_adapter)
            ?? throw new InvalidOperationException("Failed to query surface capabilities.");

        _surfaceFormat = capabilities.Formats[0];
        ConfigureSurface();

        _scene = new QuadScene(_device, _queue, _surfaceFormat);
    }

    public int AddQuads(int count)
    {
        var total = _scene.AddQuads(count);
        Console.WriteLine($"  quads: {total:N0}");
        return total;
    }

    public int RemoveQuads(int count)
    {
        var total = _scene.RemoveQuads(count);
        Console.WriteLine($"  quads: {total:N0}");
        return total;
    }

    public void Resize(uint width, uint height)
    {
        if (width == 0 || height == 0 || (width == _width && height == _height))
        {
            return;
        }

        _width = width;
        _height = height;
        ConfigureSurface();
    }

    public void Frame(float dt, double fps) =>
        _scene.Frame(_surface, _width, _height, dt, fps, Controls);

    private void ConfigureSurface()
    {
        _surface.Configure(new SurfaceConfiguration
        {
            Device = _device,
            Format = _surfaceFormat,
            Width = _width,
            Height = _height,
            Usage = TextureUsage.RenderAttachment,
            PresentMode = PresentMode.Fifo,
            AlphaMode = CompositeAlphaMode.Auto,
        });
    }

    public void Dispose()
    {
        // WebGPU managed handles are reference counted and released by their finalizers,
        // so the only thing we have to do deterministically is tear down the surface/window view.
        _surface.Unconfigure();

        if (_metalView != 0)
        {
            SDL_Metal_DestroyView(_metalView);
        }
    }
}
