using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using WebGpuSharp;
using GpuBuffer = WebGpuSharp.Buffer;

namespace InstancedQuads;

/// <summary>
/// Matches <c>GlyphInstance</c> in <c>text.wgsl</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct GlyphInstance
{
    public Vector4 Rect;
    public Vector4 Color;
    public uint Glyph;
    private uint _pad0;
    private uint _pad1;
    private uint _pad2;

    public const int SizeInBytes = 48;
}

/// <summary>
/// Draws an FPS/help overlay using a single instanced draw per pass and an 8x8
/// bitmap font stored in a GPU storage buffer (no texture or sampler needed).
/// </summary>
internal sealed class TextOverlay
{
    private const int MaxGlyphsPerPass = 512;
    private const int Scale = 2;
    private const int AdvancePixels = (Font8x8.GlyphSize + 1) * Scale;
    private const int LineHeightPixels = (Font8x8.GlyphSize + 2) * Scale;
    private const float MarginPixels = 16f;
    private const float ShadowOffsetPixels = 2f;

    private static readonly Vector4 TextColor = new(1f, 1f, 1f, 1f);
    private static readonly Vector4 ShadowColor = new(0f, 0f, 0f, 0.75f);

    private readonly Device _device;
    private readonly Queue _queue;
    private readonly GpuBuffer _instanceBuffer;
    private readonly GpuBuffer _glyphBuffer;
    private readonly BindGroupLayout _bindGroupLayout;
    private readonly PipelineLayout _pipelineLayout;
    private readonly BindGroup _bindGroup;
    private readonly RenderPipeline _pipeline;
    private readonly GlyphInstance[] _instances = new GlyphInstance[MaxGlyphsPerPass * 2];

    private int _instanceCount;

    public TextOverlay(Device device, Queue queue, TextureFormat format)
    {
        if (Unsafe.SizeOf<GlyphInstance>() != GlyphInstance.SizeInBytes)
        {
            throw new InvalidOperationException(
                $"GlyphInstance must be {GlyphInstance.SizeInBytes} bytes to match WGSL, but was {Unsafe.SizeOf<GlyphInstance>()}.");
        }

        _device = device;
        _queue = queue;

        var glyphRows = new uint[Font8x8.GlyphCount * Font8x8.GlyphSize];
        var font = Font8x8.Basic;
        for (var i = 0; i < glyphRows.Length; i++)
        {
            glyphRows[i] = font[i];
        }

        _glyphBuffer = device.CreateBuffer(new BufferDescriptor
        {
            Label = "font8x8",
            Size = (ulong)glyphRows.Length * sizeof(uint),
            Usage = BufferUsage.Storage | BufferUsage.CopyDst,
        });
        queue.WriteBuffer(_glyphBuffer, 0, glyphRows);

        _instanceBuffer = device.CreateBuffer(new BufferDescriptor
        {
            Label = "text instances",
            Size = (ulong)(_instances.Length * GlyphInstance.SizeInBytes),
            Usage = BufferUsage.Storage | BufferUsage.CopyDst,
        });

        _bindGroupLayout = device.CreateBindGroupLayout(new BindGroupLayoutDescriptor
        {
            Label = "text",
            Entries =
            [
                new BindGroupLayoutEntry
                {
                    Binding = 0,
                    Visibility = ShaderStage.Vertex,
                    Buffer = new BufferBindingLayout { Type = BufferBindingType.ReadOnlyStorage },
                },
                new BindGroupLayoutEntry
                {
                    Binding = 1,
                    Visibility = ShaderStage.Fragment,
                    Buffer = new BufferBindingLayout { Type = BufferBindingType.ReadOnlyStorage },
                },
            ],
        });

        _bindGroup = device.CreateBindGroup(new BindGroupDescriptor
        {
            Label = "text",
            Layout = _bindGroupLayout,
            Entries =
            [
                new BindGroupEntry { Binding = 0, Buffer = _instanceBuffer },
                new BindGroupEntry { Binding = 1, Buffer = _glyphBuffer },
            ],
        });

        _pipelineLayout = device.CreatePipelineLayout(new PipelineLayoutDescriptor
        {
            Label = "text",
            BindGroupLayouts = [_bindGroupLayout],
        });

        var shader = device.CreateShaderModuleWGSL(new ShaderModuleWGSLDescriptor
        {
            Code = ShaderSource.Text,
        });

        _pipeline = device.CreateRenderPipelineSync(new RenderPipelineDescriptor
        {
            Label = "text",
            Layout = _pipelineLayout,
            Vertex = new VertexState
            {
                Module = shader,
                EntryPoint = "vs_main",
            },
            Fragment = new FragmentState
            {
                Module = shader,
                EntryPoint = "fs_main",
                Targets =
                [
                    new ColorTargetState
                    {
                        Format = format,
                        Blend = new BlendState
                        {
                            Color = new BlendComponent
                            {
                                SrcFactor = BlendFactor.SrcAlpha,
                                DstFactor = BlendFactor.OneMinusSrcAlpha,
                                Operation = BlendOperation.Add,
                            },
                            Alpha = new BlendComponent
                            {
                                SrcFactor = BlendFactor.One,
                                DstFactor = BlendFactor.OneMinusSrcAlpha,
                                Operation = BlendOperation.Add,
                            },
                        },
                    },
                ],
            },
            Primitive = new PrimitiveState
            {
                Topology = PrimitiveTopology.TriangleList,
            },
        });
    }

    public void Draw(
        RenderPassEncoder pass,
        uint width,
        uint height,
        double fps,
        int quadCount,
        string controlsLine)
    {
        if (width == 0 || height == 0)
        {
            return;
        }

        string[] lines =
        [
            FormattableString.Invariant($"FPS {fps:0}"),
            FormattableString.Invariant($"{quadCount:N0} quads"),
            controlsLine,
        ];

        _instanceCount = 0;
        AppendLines(lines, width, height, ShadowColor, ShadowOffsetPixels);
        var textStart = _instanceCount;
        AppendLines(lines, width, height, TextColor, 0f);

        if (_instanceCount == 0)
        {
            return;
        }

        _queue.WriteBuffer(_instanceBuffer, 0, _instances.AsSpan(0, _instanceCount));

        pass.SetPipeline(_pipeline);
        pass.SetBindGroup(0, _bindGroup);

        if (textStart > 0)
        {
            pass.Draw(6, (uint)textStart, 0, 0);
        }

        var textCount = _instanceCount - textStart;
        if (textCount > 0)
        {
            pass.Draw(6, (uint)textCount, 0, (uint)textStart);
        }
    }

    private void AppendLines(
        string[] lines,
        uint width,
        uint height,
        Vector4 color,
        float offsetPixels)
    {
        for (var lineIndex = 0; lineIndex < lines.Length; lineIndex++)
        {
            var x = MarginPixels + offsetPixels;
            var y = MarginPixels + (lineIndex * LineHeightPixels) + offsetPixels;

            foreach (var ch in lines[lineIndex])
            {
                if (ch >= Font8x8.FirstChar && ch <= Font8x8.LastChar && _instanceCount < _instances.Length)
                {
                    var glyphSize = Font8x8.GlyphSize * Scale;
                    _instances[_instanceCount++] = new GlyphInstance
                    {
                        Rect = ToNdc(x, y, x + glyphSize, y + glyphSize, width, height),
                        Color = color,
                        Glyph = (uint)(ch - Font8x8.FirstChar),
                    };
                }

                x += AdvancePixels;
            }
        }
    }

    private static Vector4 ToNdc(float x0, float y0, float x1, float y1, uint width, uint height) =>
        new(
            (x0 / width * 2f) - 1f,
            1f - (y0 / height * 2f),
            (x1 / width * 2f) - 1f,
            1f - (y1 / height * 2f));
}
