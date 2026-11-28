using System.Numerics;
using System.Runtime.InteropServices;

namespace InstancedQuads;

/// <summary>
/// CPU-side quad array, mirroring the WGSL <c>Quad</c> layout:
/// <code>
/// struct Quad { pos: vec2f, size: vec2f, color: vec4f };  // 32 bytes
/// </code>
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct Quad
{
    public Vector2 Position;
    public Vector2 Size;
    public Vector4 Color;

    public const int SizeInBytes = 32;
}

internal sealed class QuadSimulation
{
    public const int MaxQuads = 200_000;

    private static readonly Vector3[] Palette =
    [
        new(0.95f, 0.27f, 0.27f),
        new(0.27f, 0.62f, 0.95f),
        new(0.35f, 0.85f, 0.55f),
        new(0.95f, 0.75f, 0.25f),
        new(0.75f, 0.35f, 0.95f),
        new(0.95f, 0.55f, 0.25f),
        new(0.25f, 0.85f, 0.85f),
        new(0.95f, 0.35f, 0.75f),
    ];

    private readonly Quad[] _quads = new Quad[MaxQuads];
    private readonly Vector2[] _velocities = new Vector2[MaxQuads];
    private readonly Random _random = new();

    public int Count { get; private set; }

    public ReadOnlySpan<Quad> Quads => _quads.AsSpan(0, Count);

    public int Add(int count)
    {
        var added = Math.Min(count, MaxQuads - Count);
        if (added <= 0)
        {
            return Count;
        }

        for (var i = 0; i < added; i++)
        {
            var index = Count + i;
            var color = Palette[_random.Next(Palette.Length)];

            _quads[index] = new Quad
            {
                Position = new Vector2(NextFloat(-0.95f, 0.95f), NextFloat(-0.95f, 0.95f)),
                Size = new Vector2(NextFloat(0.02f, 0.12f), NextFloat(0.02f, 0.10f)),
                Color = new Vector4(color, NextFloat(0.01f, 0.1f)),
            };

            var angle = NextFloat(0f, MathF.Tau);
            var speed = NextFloat(0.1f, 0.4f);
            _velocities[index] = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * speed;
        }

        Count += added;
        return Count;
    }

    public int Remove(int count)
    {
        Count = Math.Max(0, Count - count);
        return Count;
    }

    public void Update(float dt)
    {
        if (Count == 0 || dt <= 0f)
        {
            return;
        }

        var quads = _quads.AsSpan(0, Count);
        var velocities = _velocities.AsSpan(0, Count);

        for (var i = 0; i < quads.Length; i++)
        {
            ref var quad = ref quads[i];
            ref var velocity = ref velocities[i];

            quad.Position += velocity * dt;

            if (quad.Position.X + quad.Size.X > 1f || quad.Position.X - quad.Size.X < -1f)
            {
                velocity.X = -velocity.X;
            }

            quad.Position.X = Math.Clamp(quad.Position.X, -1f + quad.Size.X, 1f - quad.Size.X);

            if (quad.Position.Y + quad.Size.Y > 1f || quad.Position.Y - quad.Size.Y < -1f)
            {
                velocity.Y = -velocity.Y;
            }

            quad.Position.Y = Math.Clamp(quad.Position.Y, -1f + quad.Size.Y, 1f - quad.Size.Y);
        }
    }

    private float NextFloat(float min, float max) =>
        min + (_random.NextSingle() * (max - min));
}
