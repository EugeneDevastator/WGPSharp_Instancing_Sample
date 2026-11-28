using System.Runtime.InteropServices;
using Android.Runtime;
using WebGpuSharp;
using WebGpuSharp.FFI;
using AndroidSurface = Android.Views.Surface;

namespace InstancedQuads.Android;

/// <summary>
/// Bridges an Android <see cref="AndroidSurface"/>'s native window into a Dawn surface.
/// </summary>
internal static unsafe class AndroidSurfaceFactory
{
    [DllImport("android")]
    private static extern nint ANativeWindow_fromSurface(nint jniEnv, nint surface);

    [DllImport("android")]
    private static extern void ANativeWindow_release(nint window);

    public static nint CreateNativeWindow(AndroidSurface surface) =>
        ANativeWindow_fromSurface(JNIEnv.Handle, surface.Handle);

    public static void ReleaseNativeWindow(nint window)
    {
        if (window != 0)
        {
            ANativeWindow_release(window);
        }
    }

    public static Surface Create(Instance instance, nint nativeWindow)
    {
        var source = new SurfaceSourceAndroidNativeWindowFFI
        {
            Chain = new ChainedStruct { SType = SType.SurfaceSourceAndroidNativeWindow },
            Window = (void*)nativeWindow,
        };

        var descriptor = new SurfaceDescriptor(ref source);
        return instance.CreateSurface(descriptor)
            ?? throw new InvalidOperationException("Failed to create the Android WebGPU surface.");
    }
}
