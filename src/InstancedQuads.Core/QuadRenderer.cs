using System.Runtime.CompilerServices;
using WebGpuSharp;
using GpuBuffer = WebGpuSharp.Buffer;

namespace InstancedQuads;

internal sealed class QuadRenderer
{
    private readonly Queue _queue;
    private readonly GpuBuffer _quadBuffer;
    private readonly BindGroupLayout _bindGroupLayout;
    private readonly PipelineLayout _pipelineLayout;
    private readonly BindGroup _bindGroup;
    private readonly RenderPipeline _pipeline;

    public QuadRenderer(Device device, Queue queue, TextureFormat format)
    {
        if (Unsafe.SizeOf<Quad>() != Quad.SizeInBytes)
        {
            throw new InvalidOperationException(
                $"Quad must be {Quad.SizeInBytes} bytes to match the WGSL layout, but was {Unsafe.SizeOf<Quad>()}.");
        }

        _queue = queue;

        var bufferSize = (ulong)QuadSimulation.MaxQuads * Quad.SizeInBytes;

        _quadBuffer = device.CreateBuffer(new BufferDescriptor
        {
            Label = "quads",
            Size = bufferSize,
            Usage = BufferUsage.Storage | BufferUsage.CopyDst,
        });

        _bindGroupLayout = device.CreateBindGroupLayout(new BindGroupLayoutDescriptor
        {
            Label = "quads",
            Entries =
            [
                new BindGroupLayoutEntry
                {
                    Binding = 0,
                    Visibility = ShaderStage.Vertex,
                    Buffer = new BufferBindingLayout
                    {
                        Type = BufferBindingType.ReadOnlyStorage,
                    },
                },
            ],
        });

        _bindGroup = device.CreateBindGroup(new BindGroupDescriptor
        {
            Label = "quads",
            Layout = _bindGroupLayout,
            Entries =
            [
                new BindGroupEntry
                {
                    Binding = 0,
                    Buffer = _quadBuffer,
                    Offset = 0,
                    Size = bufferSize,
                },
            ],
        });

        _pipelineLayout = device.CreatePipelineLayout(new PipelineLayoutDescriptor
        {
            Label = "quads",
            BindGroupLayouts = [_bindGroupLayout],
        });

        var shader = device.CreateShaderModuleWGSL(new ShaderModuleWGSLDescriptor
        {
            Code = ShaderSource.Quads,
        });

        _pipeline = device.CreateRenderPipelineSync(new RenderPipelineDescriptor
        {
            Label = "quads",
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

    public void Upload(ReadOnlySpan<Quad> quads) =>
        _queue.WriteBuffer(_quadBuffer, 0, quads);

    public void Draw(RenderPassEncoder pass, int quadCount)
    {
        pass.SetPipeline(_pipeline);
        pass.SetBindGroup(0, _bindGroup);

        if (quadCount > 0)
        {
            pass.Draw(6, (uint)quadCount);
        }
    }
}
