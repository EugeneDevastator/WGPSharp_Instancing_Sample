namespace InstancedQuads;

internal static class ShaderSource
{
    public static readonly string Quads = Load("quads.wgsl");
    public static readonly string Text = Load("text.wgsl");

    private static string Load(string resourceName)
    {
        using var stream = typeof(ShaderSource).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded shader '{resourceName}' was not found.");

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
