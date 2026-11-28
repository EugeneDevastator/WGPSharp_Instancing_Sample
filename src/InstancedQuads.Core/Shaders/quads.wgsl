struct Quad {
    pos   : vec2f,
    size  : vec2f,
    color : vec4f,
};

@group(0) @binding(0) var<storage, read> quads : array<Quad>;

struct VOut {
    @builtin(position) pos : vec4f,
    @location(0)       col : vec4f,
};

const CORNERS = array<vec2f, 6>(
    vec2f(-1,  1), vec2f( 1,  1), vec2f(-1, -1),
    vec2f(-1, -1), vec2f( 1,  1), vec2f( 1, -1),
);

@vertex
fn vs_main(
    @builtin(vertex_index)   vi : u32,
    @builtin(instance_index) ii : u32,
) -> VOut {
    let q  = quads[ii];
    let p  = q.pos + CORNERS[vi] * q.size;
    var out : VOut;
    out.pos = vec4f(p, 0.0, 1.0);
    out.col = q.color;
    return out;
}

@fragment
fn fs_main(in: VOut) -> @location(0) vec4f {
    return in.col;
}
