using System.Runtime.InteropServices;
using WebGpuSharp;

namespace InstancedQuads.Android;

internal static class GpuBootstrapper
{
    private static bool _registered;

    /// <summary>
    /// Dawn's Android binary is called <c>libwebgpu_dawn.so</c>, while WebGPUSharp
    /// imports <c>webgpu_dawn</c>. Resolve it explicitly instead of relying on
    /// platform name probing.
    /// </summary>
    public static void RegisterDllResolver()
    {
        if (_registered)
        {
            return;
        }

        _registered = true;
        NativeLibrary.SetDllImportResolver(typeof(WebGPU).Assembly, Resolve);
    }

    private static nint Resolve(string name, System.Reflection.Assembly assembly, DllImportSearchPath? path)
    {
        if (name is "webgpu_dawn" or "webgpu_dawn.so" or "libwebgpu_dawn.so")
        {
            return NativeLibrary.Load("libwebgpu_dawn.so", assembly, path);
        }

        return 0;
    }
}
