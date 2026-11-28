using SDL;
using WebGpuSharp;
using WebGpuSharp.FFI;
using static SDL.SDL3;

namespace InstancedQuads;

/// <summary>
/// Builds a WebGPU surface from the native window handles exposed by SDL3.
/// All four desktop backends Dawn supports are covered (Win32, Metal, X11, Wayland).
/// </summary>
internal static unsafe class SurfaceFactory
{
    public static Surface Create(Instance instance, SDL_Window* window, out nint metalView)
    {
        metalView = 0;

        if (OperatingSystem.IsWindows())
        {
            return CreateForWindows(instance, window);
        }

        if (OperatingSystem.IsMacOS())
        {
            return CreateForMacOS(instance, window, out metalView);
        }

        if (OperatingSystem.IsLinux())
        {
            return CreateForLinux(instance, window);
        }

        throw new PlatformNotSupportedException(
            "Surface creation is implemented for Windows, macOS and Linux.");
    }

    private static Surface CreateForWindows(Instance instance, SDL_Window* window)
    {
        var properties = SDL_GetWindowProperties(window);

        var source = new SurfaceSourceWindowsHWNDFFI
        {
            Chain = new ChainedStruct { SType = SType.SurfaceSourceWindowsHWND },
            Hwnd = (void*)GetPointerProperty(properties, "SDL.window.win32.hwnd\0"u8),
            Hinstance = (void*)GetPointerProperty(properties, "SDL.window.win32.instance\0"u8),
        };

        return CreateSurface(instance, new SurfaceDescriptor(ref source), "Win32");
    }

    private static Surface CreateForMacOS(Instance instance, SDL_Window* window, out nint metalView)
    {
        metalView = SDL_Metal_CreateView(window);
        if (metalView == 0)
        {
            throw new InvalidOperationException($"Failed to create SDL Metal view: {SDL_GetError()}");
        }

        var layer = SDL_Metal_GetLayer(metalView);
        if (layer == 0)
        {
            throw new InvalidOperationException($"Failed to get CAMetalLayer from SDL: {SDL_GetError()}");
        }

        var source = new SurfaceSourceMetalLayerFFI
        {
            Chain = new ChainedStruct { SType = SType.SurfaceSourceMetalLayer },
            Layer = (void*)layer,
        };

        return CreateSurface(instance, new SurfaceDescriptor(ref source), "Metal");
    }

    private static Surface CreateForLinux(Instance instance, SDL_Window* window)
    {
        var properties = SDL_GetWindowProperties(window);

        var waylandSurface = GetPointerProperty(properties, "SDL.window.wayland.surface\0"u8);
        if (waylandSurface != 0)
        {
            var wayland = new SurfaceSourceWaylandSurfaceFFI
            {
                Chain = new ChainedStruct { SType = SType.SurfaceSourceWaylandSurface },
                Display = (void*)GetPointerProperty(properties, "SDL.window.wayland.display\0"u8),
                Surface = (void*)waylandSurface,
            };

            return CreateSurface(instance, new SurfaceDescriptor(ref wayland), "Wayland");
        }

        var x11Display = GetPointerProperty(properties, "SDL.window.x11.display\0"u8);
        if (x11Display != 0)
        {
            var xlib = new SurfaceSourceXlibWindowFFI
            {
                Chain = new ChainedStruct { SType = SType.SurfaceSourceXlibWindow },
                Display = (void*)x11Display,
                Window = (ulong)GetNumberProperty(properties, "SDL.window.x11.window\0"u8),
            };

            return CreateSurface(instance, new SurfaceDescriptor(ref xlib), "X11");
        }

        throw new PlatformNotSupportedException(
            "SDL is not running on Wayland or X11, so no WebGPU surface could be created.");
    }

    private static Surface CreateSurface(Instance instance, SurfaceDescriptor descriptor, string backend) =>
        instance.CreateSurface(descriptor)
            ?? throw new InvalidOperationException($"Failed to create the {backend} WebGPU surface.");

    private static nint GetPointerProperty(SDL_PropertiesID properties, ReadOnlySpan<byte> name)
    {
        fixed (byte* namePtr = name)
        {
            return SDL_GetPointerProperty(properties, namePtr, 0);
        }
    }

    private static long GetNumberProperty(SDL_PropertiesID properties, ReadOnlySpan<byte> name)
    {
        fixed (byte* namePtr = name)
        {
            return SDL_GetNumberProperty(properties, namePtr, 0);
        }
    }
}
