"""Sample asset: a gladius (Roman short sword), built from measurements in metres.

Origin at the grip centre, blade along +Y in Blender (Unity sees +Z after export).
Run via: blender.sh send run '{"file":".../assets/gladius.py"}'
Override any measure with params, e.g. "params":{"blade_len":0.55}.
"""
import bpy, bmesh, math
from mathutils import Matrix

P = {
    "blade_len": 0.50,      # waisted blade, tip to guard
    "blade_w": 0.055,       # widest
    "waist_w": 0.045,       # narrowest, at 55 percent of the blade
    "tip_len": 0.09,        # tapering point
    "blade_t": 0.006,
    "guard_w": 0.07, "guard_t": 0.012, "guard_h": 0.018,
    "grip_len": 0.095, "grip_r": 0.012,
    "pommel_r": 0.02,
}
P.update(params)  # noqa: F821 (injected by serve.py)


def material(name, rgb, metal=0.0, rough=0.5):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*rgb, 1)
    m.metallic = metal
    m.roughness = rough
    return m


def build_blade():
    L, W, N, T, H = P["blade_len"], P["blade_w"], P["waist_w"], P["blade_t"], P["tip_len"]
    y0 = P["grip_len"] / 2 + P["guard_t"]
    # cross sections (y, half width): shoulder, waist, start of point, tip
    prof = [(0, W / 2), (L * 0.55, N / 2), (L - H, W / 2 * 0.95), (L, 0.0015)]
    bm = bmesh.new()
    rings = []
    for y, hw in prof:
        # lenticular section: edge points and thick centre ridge
        pts = [(-hw, 0), (0, T / 2), (hw, 0), (0, -T / 2)]
        rings.append([bm.verts.new((x, y0 + y, z)) for x, z in pts])
    for a, b in zip(rings, rings[1:]):
        for i in range(4):
            bm.faces.new((a[i], a[(i + 1) % 4], b[(i + 1) % 4], b[i]))
    bm.faces.new(rings[0][::-1])
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def obj_from_bm(name, bm, mat):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(mat)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


steel = material("steel", (0.62, 0.64, 0.68), 0.9, 0.3)
bronze = material("bronze", (0.62, 0.42, 0.18), 0.8, 0.4)
wood = material("grip_wood", (0.30, 0.17, 0.08), 0.0, 0.8)

obj_from_bm("blade", build_blade(), steel)

bm = bmesh.new()
bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Translation((0, P["grip_len"] / 2 + P["guard_t"] / 2, 0)) @ Matrix.Diagonal((P["guard_w"], P["guard_t"], P["guard_h"], 1)))
obj_from_bm("guard", bm, bronze)

bm = bmesh.new()
bmesh.ops.create_cone(bm, cap_ends=True, segments=12, radius1=P["grip_r"], radius2=P["grip_r"] * 0.85, depth=P["grip_len"],
                      matrix=Matrix.Rotation(-math.pi / 2, 4, "X"))
obj_from_bm("grip", bm, wood)

bm = bmesh.new()
bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=8, radius=P["pommel_r"],
                          matrix=Matrix.Translation((0, -P["grip_len"] / 2 - P["pommel_r"] * 0.7, 0)))
obj_from_bm("pommel", bm, bronze)
