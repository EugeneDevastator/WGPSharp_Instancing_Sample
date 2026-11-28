using System.Diagnostics;
using SDL;
using static SDL.SDL3;

namespace InstancedQuads;

/// <summary>
/// C# port of the Python `wgpu` instancing demo.
///
/// Controls:
///   A   = add 1000 quads
///   D   = remove 1000 quads
///   ESC = quit
/// </summary>
internal static unsafe class Program
{
    private const int InitialWidth = 900;
    private const int InitialHeight = 700;
    private const int QuadsPerKeyPress = 1000;

    private static int Main()
    {
        SDL_SetMainReady();

        if (!SDL_Init(SDL_InitFlags.SDL_INIT_VIDEO))
        {
            Console.Error.WriteLine($"Failed to initialise SDL3: {SDL_GetError()}");
            return 1;
        }

        SDL_WindowFlags flags =
            SDL_WindowFlags.SDL_WINDOW_RESIZABLE |
            SDL_WindowFlags.SDL_WINDOW_HIGH_PIXEL_DENSITY;

        if (OperatingSystem.IsMacOS())
        {
            // Required before SDL_Metal_CreateView on macOS.
            flags |= SDL_WindowFlags.SDL_WINDOW_METAL;
        }

        var window = SDL_CreateWindow("WebGPU instanced quads"u8, InitialWidth, InitialHeight, flags);
        if (window == null)
        {
            Console.Error.WriteLine($"Failed to create SDL window: {SDL_GetError()}");
            SDL_Quit();
            return 1;
        }

        try
        {
            using var app = new GpuApp(window);
            Console.WriteLine("Controls:  A = +1000 quads   D = -1000 quads   ESC = quit");
            app.AddQuads(QuadsPerKeyPress);
            RunLoop(window, app);
        }
        finally
        {
            SDL_DestroyWindow(window);
            SDL_Quit();
        }

        return 0;
    }

    private static void RunLoop(SDL_Window* window, GpuApp app)
    {
        var clock = Stopwatch.StartNew();
        var lastFrame = clock.Elapsed.TotalSeconds;
        var fpsWindowStart = lastFrame;
        var framesInWindow = 0;
        var fps = 0.0;
        var running = true;

        while (running)
        {
            SDL_Event @event;
            while (SDL_PollEvent(&@event))
            {
                switch ((SDL_EventType)@event.type)
                {
                    case SDL_EventType.SDL_EVENT_QUIT:
                    case SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED:
                        running = false;
                        break;

                    case SDL_EventType.SDL_EVENT_KEY_DOWN:
                        if (!@event.key.repeat)
                        {
                            switch (@event.key.key)
                            {
                                case SDL_Keycode.SDLK_A:
                                    app.AddQuads(QuadsPerKeyPress);
                                    break;
                                case SDL_Keycode.SDLK_D:
                                    app.RemoveQuads(QuadsPerKeyPress);
                                    break;
                                case SDL_Keycode.SDLK_ESCAPE:
                                    running = false;
                                    break;
                            }
                        }
                        break;

                    case SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED:
                        int pixelWidth, pixelHeight;
                        if (SDL_GetWindowSizeInPixels(window, &pixelWidth, &pixelHeight))
                        {
                            app.Resize((uint)Math.Max(pixelWidth, 1), (uint)Math.Max(pixelHeight, 1));
                        }
                        break;
                }
            }

            if (!running)
            {
                break;
            }

            var now = clock.Elapsed.TotalSeconds;
            var dt = (float)(now - lastFrame);
            lastFrame = now;

            app.Frame(dt, fps);

            framesInWindow++;
            var elapsed = now - fpsWindowStart;
            if (elapsed >= 0.5)
            {
                fps = framesInWindow / elapsed;
                fpsWindowStart = now;
                framesInWindow = 0;
            }
        }
    }
}
