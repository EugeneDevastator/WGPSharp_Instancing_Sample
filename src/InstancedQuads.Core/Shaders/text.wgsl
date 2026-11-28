struct GlyphInstance {
    rect  : vec4f,   // x0, y0, x1, y1 in NDC
    color : vec4f,
    glyph : u32,
    pad0  : u32,
    pad1  : u32,
    pad2  : u32,
};

@group(0) @binding(0) var<storage, read> instances : array<GlyphInstance>;
@group(0) @binding(1) var<storage, read> glyphRows : array<u32>;

struct VOut {
    @builtin(position) pos : vec4f,
    @location(0) uv : vec2f,
    @location(1) color : vec4f,
    @location(2) @interpolate(flat) glyph : u32,
};

const QUAD = array<vec2f, 6>(
    vec2f(0.0, 0.0), vec2f(1.0, 0.0), vec2f(0.0, 1.0),
    vec2f(0.0, 1.0), vec2f(1.0, 0.0), vec2f(1.0, 1.0),
);

@vertex
fn vs_main(
    @builtin(vertex_index)   vi : u32,
    @builtin(instance_index) ii : u32,
) -> VOut {
    let inst = instances[ii];
    let q = QUAD[vi];
    let p = mix(inst.rect.xy, inst.rect.zw, q);

    var out : VOut;
    out.pos = vec4f(p, 0.0, 1.0);
    out.uv = q;
    out.color = inst.color;
    out.glyph = inst.glyph;
    return out;
}

@fragment
fn fs_main(in : VOut) -> @location(0) vec4f {
    let col = min(u32(in.uv.x * 8.0), 7u);
    let row = min(u32(in.uv.y * 8.0), 7u);
    let bits = glyphRows[in.glyph * 8u + row];

    if ((bits & (1u << col)) == 0u) {
        discard;
    }

    return in.color;
}
