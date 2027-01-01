"""Run inside Blender (serve.py `run`): puts meshes saved by scene.py into the scene with the kit's materials, lights them and draws the views.
params: look ({zone: [colour, metal, roughness, bump, grain]}: a set's own), npz (what scene.py saved), out (folder), views [[name, azimuth, elevation]], size [w, h], height (m shown), centre, samples, cords (borders shaded round)."""
import math
import os

import bpy
import numpy as np
from mathutils import Vector

# colour, metal, roughness, bump (m), grain ('links': mail ring by ring, the bump a ring's width)
LOOK = {
    'steel': ((.36, .37, .385), 1.0, .40, .00022, 'hammered'), 'steel_dark': ((.16, .16, .17), 1.0, .42, .0001, 'hammered'), 'stud': ((.58, .57, .55), 1.0, .30, 0, None),
    'gilt': ((.45, .29, .10), 1.0, .32, .0002, 'hammered'), 'cloth': ((.020, .085, .125), 0, .86, .0011, 'weave'), 'cloth_dark': ((.012, .040, .058), 0, .9, .0008, 'weave'),
    'cloth_light': ((.018, .13, .16), 0, .85, .0005, 'weave'), 'sleeve': ((.010, .135, .145), 0, .82, .0016, 'weave'), 'binding': ((.010, .016, .022), 0, .8, .0004, 'weave'),
    'lining': ((.33, .28, .17), 0, .92, .0006, 'weave'), 'leather': ((.060, .026, .015), 0, .55, .0007, 'hide'), 'sash': ((.15, .022, .018), 0, .75, .0005, 'weave'),
    'tuft': ((.19, .016, .017), 0, .6, .0003, None), 'boot': ((.012, .012, .014), 0, .48, .0010, 'hide'), 'felt': ((.62, .59, .50), 0, .95, .0006, 'weave'),
    'skin': ((.42, .24, .16), 0, .55, 0, None), 'kit': ((.018, .020, .026), 0, .9, .0015, 'weave'), 'horse': ((.10, .05, .03), 0, .7, 0, None),
    'mail': ((.20, .20, .21), .85, .44, .0008, 'rings'),
}


def links(m, nt, p, col, metal, rough, wide):
    """Mail, ring by ring, from the uv in metres (u round, v down): each ring through four others, `wide` its outside, the rows leaning by turns."""
    n, du, dv = 192, wide * .80, wide * 1.06              # (a tile: one ring across and two rows down)
    x, y = np.meshgrid((np.arange(n) + .5) / n * du, (np.arange(n) + .5) / n * dv)
    R, r = wide * .5 - wide * .075, wide * .085
    high = np.zeros((n, n))
    for i in range(-2, 4):
        for j in range(-2, 5):
            cx, cy, lean = (i + .5 * (j % 2)) * du, j * dv / 2, 1 if j % 2 else -1
            d = np.hypot(x - cx, y - cy)
            ring = np.sqrt(np.clip(r * r - (d - R) ** 2, 0, None))
            high = np.maximum(high, np.where(ring > 0, ring + r * 1.1 + lean * (x - cx) * .30, 0))
    high /= high.max()
    im = bpy.data.images.new('links%d' % round(wide * 1e5), n, n, float_buffer=True, is_data=True)
    im.pixels.foreach_set(np.repeat(np.stack([high, high, high, np.ones_like(high)], -1)[None], 1, 0).astype(np.float32).ravel())
    N, L = nt.nodes.new, nt.links.new
    uv, sc, tex, b, ramp = (N('ShaderNode' + k) for k in ('UVMap', 'Mapping', 'TexImage', 'Bump', 'ValToRGB'))
    sc.inputs['Scale'].default_value = (1 / du, 1 / dv, 1)
    tex.image = im
    L(uv.outputs[0], sc.inputs[0])
    L(sc.outputs[0], tex.inputs[0])
    ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[0].color = .22, (.004, .004, .005, 1)
    ramp.color_ramp.elements[1].position, ramp.color_ramp.elements[1].color = .55, (*col, 1)
    L(tex.outputs[0], ramp.inputs[0])
    L(ramp.outputs[0], p.inputs['Base Color'])
    b.inputs['Strength'].default_value, b.inputs['Distance'].default_value = 1.0, wide * .16
    L(tex.outputs[0], b.inputs['Height'])
    L(b.outputs[0], p.inputs['Normal'])
    p.inputs['Metallic'].default_value, p.inputs['Roughness'].default_value = metal, rough
    return m


def tiled(m, nt, p, col, metal, rough, bump, grain):
    """From the uv in metres (u round, v down), as the game's shader has them: 'hemp', coarse uneven threads; 'plates', a brigandine's iron inside, row over row."""
    n = 1024
    rng = np.random.default_rng(5)
    if grain == 'hemp':
        size, count = (.130, .130), 44
        y, x = np.mgrid[0:n, 0:n] / n * count
        i, j = x.astype(int) % count, y.astype(int) % count
        slub = lambda k, along: np.interp(along, np.linspace(0, count, 97), np.concatenate([(q := rng.uniform(0, 1, 96)), q[:1]]))
        warp, weft = np.empty((count, n)), np.empty((count, n))
        t = np.arange(n) / n * count
        for k in range(count):
            warp[k], weft[k] = slub(k, t), slub(k, t)
        wx, wy = np.abs(np.sin(np.pi * x)), np.abs(np.sin(np.pi * y))
        over = (i + j) % 2
        a, b = warp[i, (np.arange(n)[:, None] * np.ones(n, int)).astype(int)], weft[j, (np.arange(n)[None] * np.ones((n, 1), int)).astype(int)]
        high = np.where(over, wx * (.55 + .45 * a), wy * (.55 + .45 * b))
        tone = .42 + .80 * high * np.where(over, .75 + .5 * a, .75 + .5 * b)
        rgb = np.stack([np.asarray(col)[c] * tone for c in range(3)], -1)
        met, rou = np.zeros((n, n)), np.full((n, n), rough)
    else:
        size = (.200, .220)
        y, x = np.mgrid[0:n, 0:n] / n
        u, v = x * 4, y * 4
        i, j, fu, fv = u.astype(int), v.astype(int), u % 1, v % 1
        tone = rng.uniform(.75, 1.2, (4, 4))[j, i]
        edge = np.minimum(np.minimum(fu, 1 - fu) * .050, np.minimum(fv, 1 - fv) * .055)
        head = np.clip(1 - np.hypot((fu - .5) * .050, (fv - .5) * .055) / .0045, 0, 1)
        high = np.clip(edge / .0025, 0, 1) * .35 + (1 - fv) * .0 + fv * .5 + head * .7
        shade = np.clip(.35 + fv * 4, 0, 1) * np.clip(.5 + edge / .0016, 0, 1)
        rgb = np.stack([np.asarray(col)[c] * tone * shade * (1 + .5 * head) for c in range(3)], -1)
        met, rou = np.full((n, n), metal), np.full((n, n), rough)
    im = lambda name, a, data: (lambda q: (q.pixels.foreach_set(np.concatenate([a, np.ones((n, n, 1))], -1).astype(np.float32).ravel()), q)[1])(bpy.data.images.new(name, n, n, float_buffer=True, is_data=data))
    N, L = nt.nodes.new, nt.links.new
    uv, sc, c, h, b = (N('ShaderNode' + k) for k in ('UVMap', 'Mapping', 'TexImage', 'TexImage', 'Bump'))
    sc.inputs['Scale'].default_value = (1 / size[0], 1 / size[1], 1)
    c.image, h.image = im(m.name + ' colour', rgb, True), im(m.name + ' height', np.repeat(high[..., None], 3, -1), True)
    L(uv.outputs[0], sc.inputs[0])
    for t in (c, h):
        L(sc.outputs[0], t.inputs[0])
    # (stained and faded in broad patches)
    co, blot, mix = N('ShaderNodeTexCoord'), N('ShaderNodeTexNoise'), N('ShaderNodeMix')
    blot.inputs['Scale'].default_value, blot.inputs['Detail'].default_value = 7, 7
    L(co.outputs['Object'], blot.inputs['Vector'])
    ramp = N('ShaderNodeMapRange')
    ramp.inputs['From Min'].default_value, ramp.inputs['From Max'].default_value, ramp.inputs['To Min'].default_value, ramp.inputs['To Max'].default_value = .35, .70, 0, .45
    L(blot.outputs['Fac'], ramp.inputs['Value'])
    mix.data_type, mix.blend_type = 'RGBA', 'MULTIPLY'
    mix.inputs['B'].default_value = (.42, .38, .34, 1)
    L(ramp.outputs[0], mix.inputs['Factor'])
    L(c.outputs[0], mix.inputs['A'])
    L(mix.outputs['Result'], p.inputs['Base Color'])
    b.inputs['Strength'].default_value, b.inputs['Distance'].default_value = .8, bump
    L(h.outputs[0], b.inputs['Height'])
    L(b.outputs[0], p.inputs['Normal'])
    p.inputs['Metallic'].default_value, p.inputs['Roughness'].default_value = metal if grain == 'plates' else 0, rough
    return m


def material(zone):
    name = 'ming_' + zone
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    col, metal, rough, bump, grain = LOOK.get(zone, ((.6, .1, .6), 0, .6, 0, None))
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*col, 1)
    m.use_nodes = True
    nt = m.node_tree
    p = nt.nodes['Principled BSDF']
    if grain == 'links':
        return links(m, nt, p, col, metal, rough, bump)
    if grain in ('hemp', 'plates'):
        return tiled(m, nt, p, col, metal, rough, bump, grain)
    p.inputs['Base Color'].default_value = (*col, 1)
    p.inputs['Metallic'].default_value = metal
    p.inputs['Roughness'].default_value = rough
    if not grain:
        return m
    N = nt.nodes.new
    L = nt.links.new
    co = N('ShaderNodeTexCoord')
    big = N('ShaderNodeTexNoise')
    big.inputs['Scale'].default_value = 11 if metal else 9
    big.inputs['Detail'].default_value = 5
    L(co.outputs['Object'], big.inputs['Vector'])
    # worn and stained in broad patches
    mix = N('ShaderNodeMix')
    mix.data_type = 'RGBA'
    ramp = N('ShaderNodeMapRange')
    ramp.inputs['From Min'].default_value, ramp.inputs['From Max'].default_value = .38, .66
    L(big.outputs['Fac'], ramp.inputs['Value'])
    L(ramp.outputs['Result'], mix.inputs['Factor'])
    mix.inputs['A'].default_value = (*[c * (.66 if metal else .62) for c in col], 1)
    mix.inputs['B'].default_value = (*[min(1, c * 1.12 + (.0 if metal else .006)) for c in col], 1)
    # dust and fading, thicker towards a hung part's foot (its sway) and in patches
    if metal:
        L(mix.outputs['Result'], p.inputs['Base Color'])
    else:
        sw, dust, amt, add = N('ShaderNodeAttribute'), N('ShaderNodeMix'), N('ShaderNodeMath'), N('ShaderNodeMath')
        sw.attribute_name = 'sway'
        blot = N('ShaderNodeTexNoise')
        blot.inputs['Scale'].default_value = 5.5
        blot.inputs['Detail'].default_value = 8
        blot.inputs['Roughness'].default_value = .72
        L(co.outputs['Object'], blot.inputs['Vector'])
        dust.data_type = 'RGBA'
        dust.inputs['B'].default_value = (.17, .16, .135, 1)
        lift = N('ShaderNodeMapRange')
        lift.inputs['From Min'].default_value, lift.inputs['From Max'].default_value = .46, .80
        lift.inputs['To Max'].default_value = .34
        L(blot.outputs['Fac'], lift.inputs['Value'])
        amt.operation = 'MULTIPLY'
        amt.inputs[1].default_value = .9
        L(sw.outputs['Fac'], amt.inputs[0])
        add.operation = 'MULTIPLY_ADD'
        L(amt.outputs[0], add.inputs[0])
        L(lift.outputs['Result'], add.inputs[1])
        k2 = N('ShaderNodeMath')
        k2.operation = 'MULTIPLY'
        k2.inputs[1].default_value = .45
        L(lift.outputs['Result'], k2.inputs[0])
        L(k2.outputs[0], add.inputs[2])
        L(add.outputs[0], dust.inputs['Factor'])
        L(mix.outputs['Result'], dust.inputs['A'])
        L(dust.outputs['Result'], p.inputs['Base Color'])
    r = N('ShaderNodeMapRange')
    r.inputs['To Min'].default_value, r.inputs['To Max'].default_value = min(1, rough + .16), max(.05, rough - .07)
    L(big.outputs['Fac'], r.inputs['Value'])
    L(r.outputs['Result'], p.inputs['Roughness'])
    fine = N('ShaderNodeTexNoise')
    fine.inputs['Scale'].default_value = {'hammered': 26, 'polish': 14, 'weave': 45, 'hide': 160, 'rings': 300}[grain]
    fine.inputs['Detail'].default_value = 2 if grain in ('hammered', 'polish') else 6
    L(co.outputs['Object'], fine.inputs['Vector'])
    b = N('ShaderNodeBump')
    b.inputs['Strength'].default_value = .55
    b.inputs['Distance'].default_value = bump * 3
    L(fine.outputs['Fac'], b.inputs['Height'])
    L(b.outputs['Normal'], p.inputs['Normal'])
    return m


def to_blender(v):
    """The rig's x forward, y up, z across, as Blender's -y forward, z up, turned (not mirrored)."""
    return np.stack([-v[:, 2], -v[:, 0], v[:, 1]], 1)


def add(name, v, f, zones, uv=None, sharp=38, offset=(0, 0, 0), sway=None, cords=None, normals=None):
    me = bpy.data.meshes.new(name)
    p = to_blender(v) + np.asarray(offset)
    me.from_pydata(p.tolist(), [], f.tolist())
    names = sorted(set(zones))
    for z in names:
        me.materials.append(material(z))
    at = {z: i for i, z in enumerate(names)}
    me.polygons.foreach_set('material_index', np.array([at[z] for z in zones], dtype=np.int32))
    if uv is not None:
        me.uv_layers.new(name='UV').data.foreach_set('uv', uv[f.ravel()].astype(np.float32).ravel())
    if sway is not None:
        me.attributes.new('sway', 'FLOAT', 'POINT').data.foreach_set('value', sway.astype(np.float32))
    me.polygons.foreach_set('use_smooth', np.ones(len(f), bool))
    me.update()
    if normals is None:
        me.set_sharp_from_angle(angle=math.radians(sharp))
    else:                                                   # (the kit file's own, as the game shades it)
        me.normals_split_custom_set_from_vertices(to_blender(normals).tolist())
        cords = None
    if cords is not None:                                   # (cords and rolled edges round, however few their sides)
        loops = np.empty(len(me.loops), dtype=np.int32)
        me.loops.foreach_get('edge_index', loops)
        hard = np.empty(len(me.edges), dtype=bool)
        me.attributes['sharp_edge'].data.foreach_get('value', hard)
        hard[loops.reshape(-1, 3)[cords].ravel()] = False
        me.attributes['sharp_edge'].data.foreach_set('value', hard)
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    return o


def studio(size, samples, params):
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_EEVEE'
    sc.eevee.taa_render_samples = samples
    sc.eevee.use_raytracing = True
    sc.render.resolution_x, sc.render.resolution_y = size
    sc.render.image_settings.file_format = 'PNG'
    sc.view_settings.view_transform = 'AgX'
    sc.view_settings.look = 'AgX - Medium High Contrast'
    w = bpy.data.worlds.new('studio')
    w.use_nodes = True
    # a light tent: pale walls, a brighter ceiling, a dark floor line, so the steel has something to show
    nt = w.node_tree
    bg = nt.nodes['Background']
    N, L = nt.nodes.new, nt.links.new
    co, sep, ramp = N('ShaderNodeTexCoord'), N('ShaderNodeSeparateXYZ'), N('ShaderNodeValToRGB')
    L(co.outputs['Generated'], sep.inputs[0])
    m = N('ShaderNodeMapRange')
    m.inputs['From Min'].default_value = -1
    L(sep.outputs['Z'], m.inputs['Value'])
    L(m.outputs['Result'], ramp.inputs['Fac'])
    e = ramp.color_ramp.elements
    g = params.get('ground', .13)                           # (what the steel sees below the horizon: raise it for a man on a pale floor)
    e[0].position, e[0].color = .40, (g, g * 1.07, g * 1.04, 1)
    e[1].position, e[1].color = .95, (.95, .98, 1.0, 1)
    for q, c in ((.50, max(.30, g)), (.60, max(.50, g))):
        x = e.new(q)
        x.color = (c * .93, c, c * .97, 1)
    # what the camera sees behind is one flat pale grey, as the photographs'
    path, mix, flat = N('ShaderNodeLightPath'), N('ShaderNodeMixShader'), N('ShaderNodeBackground')
    flat.inputs['Color'].default_value = (.44, .49, .46, 1)
    L(ramp.outputs['Color'], bg.inputs['Color'])
    bg.inputs['Strength'].default_value = .62
    L(path.outputs['Is Camera Ray'], mix.inputs['Fac'])
    L(bg.outputs[0], mix.inputs[1])
    L(flat.outputs[0], mix.inputs[2])
    L(mix.outputs[0], nt.nodes['World Output'].inputs['Surface'])
    sc.world = w
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    sc.collection.objects.link(cam)
    sc.camera = cam
    return cam


def light(name, kind, way, power, size, target, dist=4):
    d = bpy.data.lights.new(name, kind)
    d.energy = power
    if kind == 'AREA':
        d.size = size
    o = bpy.data.objects.new(name, d)
    o.location = Vector(target) + Vector(way).normalized() * dist
    o.rotation_euler = (-Vector(way)).to_track_quat('-Z', 'Y').to_euler()
    bpy.context.scene.collection.objects.link(o)
    return o


def main(params):
    LOOK.update({z: (tuple(v[0]), *v[1:]) for z, v in params.get('look', {}).items()})
    d = np.load(params['npz'], allow_pickle=True)
    names = [k[2:] for k in d.files if k.startswith('v_')]
    for n in names:
        add(n, d['v_' + n], d['f_' + n], d['z_' + n].astype(str).tolist(), d['u_' + n], sway=d['s_' + n], cords=d['b_' + n] if params.get('cords') and 'b_' + n in d.files else None, normals=d['n_' + n] if 'n_' + n in d.files else None)
    size = params.get('size', [900, 1440])
    cam = studio(size, params.get('samples', 32), params)
    fl = bpy.data.meshes.new('__floor')
    zf = params.get('floor', 0.0)
    fl.from_pydata([(-1.6, -1.6, zf), (1.6, -1.6, zf), (1.6, 1.6, zf), (-1.6, 1.6, zf)], [], [(0, 1, 2, 3)])
    fm = bpy.data.materials.new('floor')
    fm.use_nodes = True
    fm.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.44, .49, .46, 1)
    fm.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = .95
    fl.materials.append(fm)
    bpy.context.scene.collection.objects.link(bpy.data.objects.new('__floor', fl))
    c = params.get('centre', [0, .95, 0])
    mid = Vector((-c[2], -c[0], c[1]))
    cd = cam.data
    cd.lens = 85
    cd.clip_end = 100
    cd.sensor_fit = 'VERTICAL'
    cd.sensor_height = 24
    dist = params.get('height', 2.05) / (24 / 85)
    out = []
    for name, az, el in params['views']:
        a, e = math.radians(az), math.radians(el)
        # azimuth 0 the front, 90 the rig's l side (-x here)
        way = Vector((-math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))
        cam.location = mid + way * dist
        cam.rotation_euler = (-way).to_track_quat('-Z', 'Y').to_euler()
        for o in [o for o in bpy.data.objects if o.type == 'LIGHT']:
            bpy.data.objects.remove(o)
        side = Vector((way.y, -way.x, 0)).normalized()          # to the picture's left
        up = Vector((0, 0, 1))
        light('key', 'AREA', way * .8 + side * -1.0 + up * 1.1, 260, 1.6, mid)
        light('fill', 'AREA', way * .9 + side * 1.2 + up * .2, 70, 2.5, mid)
        light('rim', 'AREA', way * -1.0 + side * .8 + up * .9, 220, 1.2, mid)
        fp = os.path.join(params['out'], name + '.png')
        bpy.context.scene.render.filepath = fp
        bpy.ops.render.render(write_still=True)
        out.append(fp)
    return out


main(params)  # noqa: F821 (serve.py hands it in)
