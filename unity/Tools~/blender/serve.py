"""Persistent Blender worker for the art loop.

Run:  blender -b --factory-startup -P serve.py -- <queue dir>
Queue: <dir>/cmd/<id>.json  ->  <dir>/res/<id>.json  (oldest command first).
Ops: ping, run, preview, export, quit.  See unity/Docs~/lead/blender-loop.md.
"""
import bpy, os, sys, json, time, traceback, math
from mathutils import Vector, Matrix

QUEUE = os.path.abspath(sys.argv[sys.argv.index("--") + 1]) if "--" in sys.argv else os.path.abspath("queue")
CMD = os.path.join(QUEUE, "cmd")
RES = os.path.join(QUEUE, "res")
os.makedirs(CMD, exist_ok=True)
os.makedirs(RES, exist_ok=True)
PREVIEW_DIR = os.path.join(QUEUE, "preview")


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    # drop orphan data so a long session does not grow
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.images):
        for b in list(coll):
            if b.users == 0:
                coll.remove(b)


def meshes():
    return [o for o in bpy.context.scene.objects if o.type == "MESH" and not o.name.startswith("__")]


def tri_count():
    dg = bpy.context.evaluated_depsgraph_get()
    n = 0
    for o in meshes():
        eo = o.evaluated_get(dg)
        m = eo.to_mesh()
        m.calc_loop_triangles()
        n += len(m.loop_triangles)
        eo.to_mesh_clear()
    return n


def bounds():
    lo = Vector((1e9,) * 3)
    hi = Vector((-1e9,) * 3)
    for o in meshes():
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            for i in range(3):
                lo[i] = min(lo[i], w[i])
                hi[i] = max(hi[i], w[i])
    if lo.x > hi.x:
        lo, hi = Vector((-.5,) * 3), Vector((.5,) * 3)
    return lo, hi


def load_asset(path):
    ext = os.path.splitext(path)[1].lower()
    if ext == ".blend":
        with bpy.data.libraries.load(path, link=False) as (src, dst):
            dst.objects = list(src.objects)
        sc = bpy.context.scene
        for o in dst.objects:
            if o is not None:
                sc.collection.objects.link(o)
    elif ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=path)
    elif ext in (".glb", ".gltf"):
        bpy.ops.import_scene.gltf(filepath=path)
    elif ext == ".obj":
        bpy.ops.wm.obj_import(filepath=path)
    else:
        raise ValueError("unsupported asset type: " + ext)


def add_ruler(lo, hi, size):
    """Metre rulers along X, Y and Z at the asset's min corner: ticks every 0.1 m (1 m if asset > 2.5 m)."""
    import bmesh
    step = 0.1 if size < 2.5 else 1.0
    off = size * 0.12
    t = size * 0.004
    bm = bmesh.new()
    for ax in range(3):
        n = max(1, int(math.ceil((hi - lo)[ax] / step - 1e-6)))
        origin = Vector((lo.x - off, lo.y - off, lo.z))
        origin[ax] = lo[ax]
        for i in range(n + 1):
            major = (i % 10 == 0) if step == 0.1 else True
            h = size * (0.04 if major else 0.02)
            dims = [h, h, h]
            dims[ax] = t * 2
            pos = origin.copy()
            pos[ax] += i * step
            bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Translation(pos) @ Matrix.Diagonal((*dims, 1)))
        dims = [t * 2] * 3
        dims[ax] = n * step
        pos = origin.copy()
        pos[ax] += n * step / 2
        bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Translation(pos) @ Matrix.Diagonal((*dims, 1)))
    me = bpy.data.meshes.new("ruler")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("__ruler", me)
    mat = bpy.data.materials.new("rulermat")
    mat.diffuse_color = (0.9, 0.15, 0.1, 1)
    me.materials.append(mat)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def op_preview(p):
    src = p.get("asset")
    if src:
        reset_scene()
        load_asset(os.path.abspath(src))
    # else: preview whatever the last run/export left in the scene
    tris = tri_count()
    lo, hi = bounds()
    dims = hi - lo
    size = max(dims.x, dims.y, dims.z, 1e-3)
    center = (lo + hi) / 2
    add_ruler(lo, hi, size)
    sc = bpy.context.scene
    w = bpy.data.worlds.new("studio")
    w.color = (0.45, 0.45, 0.45)
    sc.world = w
    r = size * 40
    fl = bpy.data.meshes.new("floor")
    zf = lo.z - size * 0.002
    fl.from_pydata([(-r, -r, zf), (r, -r, zf), (r, r, zf), (-r, r, zf)], [], [(0, 1, 2, 3)])
    fo = bpy.data.objects.new("__floor", fl)
    fm = bpy.data.materials.new("floormat")
    fm.diffuse_color = (0.6, 0.6, 0.6, 1)
    fl.materials.append(fm)
    sc.collection.objects.link(fo)
    cell = int(p.get("cell", 512))
    sc.render.resolution_x = sc.render.resolution_y = cell
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = "PNG"
    engine = p.get("engine", "WORKBENCH")
    if engine == "WORKBENCH":
        sc.render.engine = "BLENDER_WORKBENCH"
        sh = sc.display.shading
        sh.light = "STUDIO"
        sh.color_type = "MATERIAL"
        sh.show_cavity = False
        sc.view_settings.view_transform = "Standard"
    else:
        sc.render.engine = "BLENDER_EEVEE"
        sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
        sun.rotation_euler = (math.radians(50), 0, math.radians(30))
        sc.collection.objects.link(sun)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    cd = cam.data
    d = size * 4
    cd.clip_start = size * 0.01
    cd.clip_end = size * 40
    # Blender is Z-up: front looks along +Y (camera at -Y), side from +X, top from +Z
    views = [("front", (0, -1, 0)), ("side", (1, 0, 0)), ("top", (0, 0, 1)), ("quarter", (0.7, -0.8, 0.55))]
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    tmp = []
    for name, dirv in views:
        dv = Vector(dirv).normalized()
        if name == "quarter":
            cd.type = "PERSP"
            cd.lens = 50
            cam.location = center + dv * (size * 2.4)
        else:
            cd.type = "ORTHO"
            # frame to the asset's extent in this view (image width x height), so a long thin asset fills every quarter
            ew, eh = {"front": (dims.x, dims.z), "side": (dims.y, dims.z), "top": (dims.x, dims.y)}[name]
            cd.ortho_scale = max(ew, eh, size * 0.02) * 1.25
            cam.location = center + dv * d
        if name == "top":
            cam.rotation_euler = (0, 0, 0)  # looks down -Z, +Y up in image
        else:
            cam.rotation_euler = (-dv).to_track_quat("-Z", "Y").to_euler()
        fp = os.path.join(PREVIEW_DIR, "_v_%s.png" % name)
        sc.render.filepath = fp
        bpy.context.view_layer.update()
        bpy.ops.render.render(write_still=True)
        tmp.append(fp)
    import numpy as np
    px = []
    for f in tmp:
        im = bpy.data.images.load(f)
        px.append(np.array(im.pixels[:], dtype=np.float32).reshape(cell, cell, 4))
        bpy.data.images.remove(im)
    sheet = np.ones((cell * 2, cell * 2, 4), dtype=np.float32)
    # pixel rows run bottom to top, so the sheet's upper half is rows [cell:]
    sheet[cell:, :cell] = px[0]
    sheet[cell:, cell:] = px[1]
    sheet[:cell, :cell] = px[2]
    sheet[:cell, cell:] = px[3]
    out = p.get("out") or os.path.join(PREVIEW_DIR, (os.path.splitext(os.path.basename(src))[0] if src else "scene") + ".png")
    out = os.path.abspath(out)
    os.makedirs(os.path.dirname(out), exist_ok=True)
    simg = bpy.data.images.new("sheet", cell * 2, cell * 2, alpha=True)
    simg.pixels.foreach_set(sheet.ravel())
    simg.filepath_raw = out
    simg.file_format = "PNG"
    simg.save()
    bpy.data.images.remove(simg)
    for f in tmp:
        try:
            os.remove(f)
        except OSError:
            pass
    return {"png": out, "tris": tris, "size_m": [round(dims.x, 4), round(dims.y, 4), round(dims.z, 4)],
            "layout": "TL front, TR side, BL top, BR three-quarter; red XYZ rulers at the min corner, ticks every 0.1 m (1 m if asset > 2.5 m)"}


def op_run(p):
    reset_scene()
    g = {"bpy": bpy, "params": p.get("params", {}), "__name__": "__hacs_run__"}
    if p.get("file"):
        path = os.path.abspath(p["file"])
        g["__file__"] = path
        with open(path, "r", encoding="utf-8") as f:
            code = compile(f.read(), path, "exec")
    elif p.get("code"):
        code = compile(p["code"], "<code>", "exec")
    else:
        raise ValueError("run needs file or code")
    exec(code, g)
    r = {"tris": tri_count(), "objects": [o.name for o in bpy.context.scene.objects]}
    if p.get("save"):
        os.makedirs(os.path.dirname(os.path.abspath(p["save"])), exist_ok=True)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(p["save"]), compress=False)
        r["blend"] = os.path.abspath(p["save"])
    return r


def op_export(p):
    out = os.path.abspath(p["out"])
    os.makedirs(os.path.dirname(out), exist_ok=True)
    if p.get("asset"):
        reset_scene()
        load_asset(os.path.abspath(p["asset"]))
    if not meshes():
        raise ValueError("nothing to export: run first or give asset")
    for o in list(bpy.context.scene.objects):
        if o.name.startswith("__"):
            bpy.data.objects.remove(o)
    for o in bpy.context.scene.objects:
        o.select_set(o.type in ("MESH", "EMPTY"))
    # Blender Z-up metres -> FBX Y-up metres; transforms baked so Unity sees scale 1, rotation 0.
    bpy.ops.export_scene.fbx(
        filepath=out, use_selection=True, object_types={"MESH", "EMPTY"},
        global_scale=1.0, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=True, axis_forward="-Z", axis_up="Y",
        use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False)
    return {"fbx": out, "bytes": os.path.getsize(out), "tris": tri_count()}


OPS = {"run": op_run, "preview": op_preview, "export": op_export}


def handle(path):
    t0 = time.perf_counter()
    cid = os.path.splitext(os.path.basename(path))[0]
    res = {"id": cid, "ok": True}
    quit_ = False
    try:
        with open(path, "r", encoding="utf-8") as f:
            cmd = json.load(f)
        op = cmd.get("op")
        res["op"] = op
        if op == "ping":
            res["blender"] = bpy.app.version_string
        elif op == "quit":
            quit_ = True
        elif op in OPS:
            res.update(OPS[op](cmd))
        else:
            raise ValueError("unknown op: %s" % op)
    except BaseException:
        res["ok"] = False
        res["error"] = traceback.format_exc()
    res["ms"] = round((time.perf_counter() - t0) * 1000)
    tmp = os.path.join(RES, cid + ".tmp")
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump(res, f)
    os.replace(tmp, os.path.join(RES, cid + ".json"))
    try:
        os.remove(path)
    except OSError:
        pass
    return quit_


def main():
    print("hacs blender server up, queue", QUEUE, flush=True)
    while True:
        names = [n for n in os.listdir(CMD) if n.endswith(".json")]
        if not names:
            time.sleep(0.03)
            continue
        names.sort(key=lambda n: (os.path.getmtime(os.path.join(CMD, n)), n))
        if handle(os.path.join(CMD, names[0])):
            break


main()
