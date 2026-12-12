#!/usr/bin/env python3
"""
Decorados del creador de pistas, a escala 1:32, exportados al formato JSON de modelos de RailRush (Runtime/Track/PropLibrary).

Se ejecuta con el Python de Blender como módulo (pip install bpy==4.2.0 en un entorno de Python 3.11):

    python -I build_props.py --ph /carpeta/modelos_polyhaven --tex /carpeta/texturas_polyhaven [--render /carpeta/vistas]

- Modelos propios (hechos aquí con geometría): cono, semáforo de salida (pórtico), casa, molino de viento manchego (con las
  aspas aparte, para que giren), torre de focos y cartel publicitario (5 anuncios inventados, ver make_ad_textures.py).
- Modelos de Poly Haven (CC0): barriles (Barrel_01, barrel_03) y neumáticos (old_tyre), reducidos de triángulos.
- Texturas de Poly Haven (CC0): white_rough_plaster, clay_roof_tiles_02, wood_shutter, green_rough_planks,
  dark_wooden_planks y metal_plate (carpeta --tex/<nombre>/diff.jpg y nor.jpg).
Todo se modela en metros reales y se exporta multiplicado por 1/32. Ejes: Blender Z arriba -> Unity Y arriba
(x, y, z) -> (x, z, y); la cara "delantera" de cada decorado mira a -Y en Blender (-Z en Unity).
--render guarda vistas de cerca (Cycles) de cada decorado junto a un coche de referencia.
"""
import argparse
import json
import math
import os
import shutil

import bpy  # noqa: I001 (bpy antes que bmesh)
import bmesh
from mathutils import Matrix, Vector

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
OUT = os.path.join(ROOT, "Assets", "RailRush", "Resources", "RailRush", "Props")
SCALE = 1.0 / 32.0

ARGS = None
MATS = {}       # nombre -> datos del material para el JSON
TEX_SIZE = 512


# ------------------------------------------------------------------ materiales

SOFTEN = {"yeso_diff": 0.75}   # texturas con manchas muy marcadas para la escala 1:32: se suavizan hacia su color medio


def save_texture(src, name, size=TEX_SIZE):
    """Copia (reducida a PNG) una textura a la carpeta de salida. Devuelve el nombre sin extensión."""
    from PIL import Image, ImageStat  # noqa: WPS433 (PIL va en el entorno de bpy)
    dst = os.path.join(OUT, name + ".png")
    if not os.path.exists(dst):
        im = Image.open(src)
        im = im.convert("RGB").resize((size, size), Image.LANCZOS)
        k = SOFTEN.get(name)
        if k:
            mean = tuple(int(c) for c in ImageStat.Stat(im).mean)
            im = Image.blend(im, Image.new("RGB", im.size, mean), k)
        im.save(dst, optimize=True)
    return name


def principled(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    return m, m.node_tree.nodes["Principled BSDF"]


def mat_color(name, rgb, rough=0.5, metal=0.0, emission=None, strength=6.0):
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    m, bsdf = principled(name)
    bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    info = {"name": name, "color": [round(c, 4) for c in rgb] + [1.0], "smoothness": round(1 - rough, 3), "metallic": metal}
    if emission is not None:
        bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
        bsdf.inputs["Emission Strength"].default_value = strength
        info["emission"] = [round(c, 4) for c in emission]
    MATS[name] = info
    return m


def mat_tex(name, folder, rough=None, metal=0.0, tint=(1, 1, 1), tex_name=None, normal=True):
    """Material con textura de Poly Haven (diff.jpg / nor.jpg en la carpeta). tex_name: nombre de las PNG de salida."""
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    tex_name = tex_name or name
    m, bsdf = principled(name)
    nt = m.node_tree
    diff = os.path.join(folder, "diff.jpg") if os.path.exists(os.path.join(folder, "diff.jpg")) else folder
    img = nt.nodes.new("ShaderNodeTexImage")
    img.image = bpy.data.images.load(diff)
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.blend_type = "MULTIPLY"
    mix.inputs[0].default_value = 1.0
    nt.links.new(img.outputs["Color"], mix.inputs[6])
    mix.inputs[7].default_value = (*tint, 1.0)
    nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
    info = {"name": name, "texture": save_texture(diff, tex_name + "_diff"), "color": [*tint, 1.0], "metallic": metal}
    nor = os.path.join(folder, "nor.jpg")
    if normal and os.path.exists(nor):
        ni = nt.nodes.new("ShaderNodeTexImage")
        ni.image = bpy.data.images.load(nor)
        ni.image.colorspace_settings.name = "Non-Color"
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(ni.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
        info["normal"] = save_texture(nor, tex_name + "_normal")
    r = 0.7 if rough is None else rough
    bsdf.inputs["Roughness"].default_value = r
    bsdf.inputs["Metallic"].default_value = metal
    info["smoothness"] = round(1 - r, 3)
    MATS[name] = info
    return m


def mat_image(name, path, out_name, rough=0.55, size=1024):
    """Material con una imagen propia (anuncios, pancarta), sin mapa de normales."""
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    m, bsdf = principled(name)
    nt = m.node_tree
    img = nt.nodes.new("ShaderNodeTexImage")
    img.image = bpy.data.images.load(path)
    nt.links.new(img.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = rough
    dst = os.path.join(OUT, out_name + ".png")
    if os.path.abspath(path) != os.path.abspath(dst):
        shutil.copy(path, dst)
    MATS[name] = {"name": name, "texture": out_name, "color": [1, 1, 1, 1], "smoothness": round(1 - rough, 3), "metallic": 0}
    return m


# ------------------------------------------------------------------ geometría

def new_obj(name, bm, mat, smooth_angle=35):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    if mat is not None:
        me.materials.append(mat)
    for p in me.polygons:
        p.use_smooth = True
    # Normales: suaves hasta smooth_angle, aristas vivas por encima (cajas con aristas, cilindros suaves).
    me.set_sharp_from_angle(angle=math.radians(smooth_angle))
    return ob


def box(name, size, loc, mat, rot=(0, 0, 0), uv_m=None, bevel=0.0):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=1, affect="EDGES")
    ob = new_obj(name, bm, mat)
    ob.rotation_euler = rot
    ob.location = loc
    if uv_m:
        box_uv(ob, uv_m)
    return ob


def cylinder(name, r1, r2, depth, loc, mat, seg=24, rot=(0, 0, 0), caps=True, uv_m=None, smooth=50):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=caps, segments=seg, radius1=r1, radius2=r2, depth=depth)
    ob = new_obj(name, bm, mat, smooth)
    ob.rotation_euler = rot
    ob.location = loc
    if uv_m:
        cyl_uv(ob, uv_m)
    return ob


def box_uv(ob, meters):
    """UV por proyección de caja en metros reales (la textura cubre `meters` m)."""
    me = ob.data
    uv = me.uv_layers.new(name="UV") if not me.uv_layers else me.uv_layers[0]
    mw = ob.matrix_world.copy() if ob.parent is None else ob.matrix_world
    rs = Matrix.LocRotScale(ob.location, ob.rotation_euler, ob.scale)
    for p in me.polygons:
        n = (rs.to_3x3() @ p.normal).normalized()
        ax = max(range(3), key=lambda i: abs(n[i]))
        for li in p.loop_indices:
            v = rs @ me.vertices[me.loops[li].vertex_index].co
            if ax == 0:
                u, w = v.y, v.z
            elif ax == 1:
                u, w = v.x, v.z
            else:
                u, w = v.x, v.y
            uv.data[li].uv = (u / meters, w / meters)
    _ = mw


def cyl_uv(ob, meters):
    """UV cilíndrica alrededor del eje Z local (paredes de torres y barriles)."""
    me = ob.data
    uv = me.uv_layers.new(name="UV") if not me.uv_layers else me.uv_layers[0]
    for p in me.polygons:
        cx = sum((me.vertices[me.loops[li].vertex_index].co.x for li in p.loop_indices)) / len(p.loop_indices)
        cy = sum((me.vertices[me.loops[li].vertex_index].co.y for li in p.loop_indices)) / len(p.loop_indices)
        a0 = math.atan2(cy, cx)
        for li in p.loop_indices:
            v = me.vertices[me.loops[li].vertex_index].co
            if abs(p.normal.z) > 0.9:
                uv.data[li].uv = (v.x / meters, v.y / meters)
                continue
            a = math.atan2(v.y, v.x)
            # No cruzar la costura dentro de una misma cara.
            while a - a0 > math.pi:
                a -= 2 * math.pi
            while a0 - a > math.pi:
                a += 2 * math.pi
            r = math.hypot(v.x, v.y)
            uv.data[li].uv = (a * max(r, 0.05) / meters, v.z / meters)


def join(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = name
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return ob


def apply_all(ob):
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)


# ------------------------------------------------------------------ decorados propios

def build_cone():
    orange = mat_color("cono_naranja", (0.95, 0.28, 0.03), 0.35)
    white = mat_color("cono_reflectante", (0.92, 0.93, 0.95), 0.25)
    black = mat_color("cono_base", (0.04, 0.04, 0.045), 0.7)
    parts = [box("base", (0.38, 0.38, 0.035), (0, 0, 0.0175), black, bevel=0.012)]
    # Cuerpo en tramos: naranja, banda blanca, naranja, banda blanca, punta naranja.
    bands = [(0.035, 0.28, orange), (0.28, 0.36, white), (0.36, 0.45, orange), (0.45, 0.51, white), (0.51, 0.70, orange)]
    r = lambda z: 0.155 + (0.028 - 0.155) * (z - 0.035) / (0.70 - 0.035)  # noqa: E731
    for i, (z0, z1, m) in enumerate(bands):
        parts.append(cylinder(f"tramo{i}", r(z0), r(z1), z1 - z0, (0, 0, (z0 + z1) / 2), m, seg=28, caps=(i == len(bands) - 1)))
    return [join(parts, "cono")]


def build_start_lights():
    """Pórtico de salida: dos postes, viga con pancarta y caja de 5 × 2 luces rojas (luz_roja = submalla que se enciende)."""
    metal = mat_color("metal_galv", (0.62, 0.64, 0.67), 0.42, 0.75)
    black = mat_color("semaforo_caja", (0.025, 0.025, 0.03), 0.5)
    red = mat_color("luz_roja", (0.35, 0.02, 0.02), 0.2, emission=(1.0, 0.05, 0.03), strength=0.0)
    banner = mat_image("pancarta", os.path.join(ARGS.ads, "pancarta.png"), "pancarta")
    span, h = 13.4, 5.2
    parts = []
    for sx in (-1, 1):
        x = sx * span / 2
        parts.append(box("poste", (0.32, 0.32, h + 0.4), (x, 0, (h + 0.4) / 2), metal, uv_m=1.5, bevel=0.02))
        parts.append(box("pie", (0.8, 0.8, 0.06), (x, 0, 0.03), metal, uv_m=1.5))
    parts.append(box("viga", (span + 0.32, 0.4, 0.5), (0, 0, h + 0.15), metal, uv_m=1.5, bevel=0.02))
    # Pancarta en las dos caras de la viga.
    for sy in (-1, 1):
        pb = box("pancarta", (span - 1.2, 0.02, 0.48 * 0.9), (0, sy * 0.211, h + 0.15), banner)
        # UV: imagen entera en cada cara grande (las caras pequeñas no se ven).
        me = pb.data
        uv = me.uv_layers.new(name="UV")
        for p in me.polygons:
            for li in p.loop_indices:
                v = me.vertices[me.loops[li].vertex_index].co
                u = (v.x / (span - 1.2) + 0.5)
                uv.data[li].uv = (u if sy < 0 else 1 - u, v.z / (0.48 * 0.9) + 0.5)
        parts.append(pb)
    # Caja de luces colgada debajo, en el centro.
    bw, bh = 4.2, 1.15
    parts.append(box("caja", (bw, 0.4, bh), (0, 0, h - 0.1 - bh / 2), black, bevel=0.04))
    for i in range(5):
        x = (i - 2) * 0.8
        for row in range(2):
            z = h - 0.1 - 0.32 - row * 0.5
            # Luces y viseras en las dos caras (se ven desde cualquier lado de la mesa).
            for sy in (-1, 1):
                parts.append(cylinder("luz", 0.17, 0.17, 0.06, (x, sy * 0.21, z), red, seg=20, rot=(math.pi / 2, 0, 0)))
                parts.append(box("visera", (0.42, 0.22, 0.03), (x, sy * 0.31, z + 0.2), black))
    return [join(parts, "semaforo")]


def build_house():
    plaster = mat_tex("yeso", os.path.join(ARGS.tex, "white_rough_plaster"), rough=0.9, tint=(0.97, 0.96, 0.93), tex_name="yeso")
    zocalo = mat_tex("zocalo", os.path.join(ARGS.tex, "white_rough_plaster"), rough=0.9, tint=(0.55, 0.45, 0.32), tex_name="yeso")
    roof = mat_tex("tejas", os.path.join(ARGS.tex, "clay_roof_tiles_02"), rough=0.75, tex_name="tejas")
    shutter = mat_tex("contraventana", os.path.join(ARGS.tex, "wood_shutter"), rough=0.7, tint=(0.55, 0.75, 0.55), tex_name="contraventana")
    door = mat_tex("puerta", os.path.join(ARGS.tex, "green_rough_planks"), rough=0.7, tex_name="tablas_verdes")
    glass = mat_color("cristal", (0.05, 0.07, 0.09), 0.08)
    sill = mat_color("alfeizar", (0.75, 0.72, 0.66), 0.8)
    W, D, H = 8.0, 6.0, 3.2
    parts = [box("muros", (W, D, H), (0, 0, H / 2), plaster, uv_m=2.0)]
    parts.append(box("zocalo", (W + 0.06, D + 0.06, 0.55), (0, 0, 0.275), zocalo, uv_m=2.0))
    # Hastiales (triángulos) en los lados cortos.
    pitch = math.radians(30)
    rise = D / 2 * math.tan(pitch)
    for sx in (-1, 1):
        bm = bmesh.new()
        xo, xi = sx * W / 2, sx * (W / 2 - 0.2)
        o = [bm.verts.new(v) for v in [(xo, -D / 2, H), (xo, D / 2, H), (xo, 0, H + rise)]]
        i = [bm.verts.new(v) for v in [(xi, -D / 2, H), (xi, D / 2, H), (xi, 0, H + rise)]]
        bm.faces.new(o if sx > 0 else o[::-1])
        bm.faces.new(i[::-1] if sx > 0 else i)
        for a in range(3):
            b = (a + 1) % 3
            q = [o[a], i[a], i[b], o[b]]
            bm.faces.new(q if sx > 0 else q[::-1])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        g = new_obj("hastial", bm, plaster)
        box_uv(g, 2.0)
        parts.append(g)
    # Tejado a dos aguas con alero y grosor.
    ov = 0.35
    slope_len = (D / 2 + ov) / math.cos(pitch)
    for sy in (-1, 1):
        cy = sy * (D / 2 + ov) / 2 - sy * 0.0
        zc = H + rise - (D / 2 + ov) / 2 * math.tan(pitch) + 0.1
        t = box("faldon", (W + 2 * ov, slope_len, 0.14), (0, cy, zc), roof, rot=(-sy * pitch, 0, 0))
        # Tejas en el sentido de la pendiente.
        me = t.data
        uv = me.uv_layers.new(name="UV")
        for p in me.polygons:
            for li in p.loop_indices:
                v = me.vertices[me.loops[li].vertex_index].co
                uv.data[li].uv = (v.x / 2.0, v.y / 2.0)
        parts.append(t)
    parts.append(cylinder("cumbrera", 0.16, 0.16, W + 2 * ov, (0, 0, H + rise + 0.16), roof, seg=12, rot=(0, math.pi / 2, 0), uv_m=1.0))
    # Chimenea.
    parts.append(box("chimenea", (0.7, 0.7, 2.0), (W * 0.28, D * 0.18, H + rise - 0.2), plaster, uv_m=2.0))
    parts.append(box("sombrerete", (0.9, 0.9, 0.12), (W * 0.28, D * 0.18, H + rise + 0.86), sill))
    # Puerta y ventanas en la fachada (-Y) y ventanas en los lados y detrás.
    fy = -D / 2
    parts.append(box("puerta", (1.1, 0.08, 2.15), (0, fy - 0.02, 1.075), door, uv_m=1.2))
    parts.append(box("dintel", (1.4, 0.14, 0.15), (0, fy - 0.04, 2.25), sill))

    def window(x, y, z, axis_y=True, w=0.95, h=1.15, out=-1):
        res = []
        if axis_y:
            res.append(box("vidrio", (w, 0.05, h), (x, y + out * 0.01, z), glass))
            res.append(box("alfeizar", (w + 0.25, 0.2, 0.08), (x, y + out * 0.08, z - h / 2 - 0.04), sill))
            for sx in (-1, 1):
                res.append(box("contraventana", (w / 2, 0.06, h + 0.05), (x + sx * (w * 0.75 + 0.05), y + out * 0.05, z), shutter, uv_m=1.0))
        else:
            res.append(box("vidrio", (0.05, w, h), (x + out * 0.01, y, z), glass))
            res.append(box("alfeizar", (0.2, w + 0.25, 0.08), (x + out * 0.08, y, z - h / 2 - 0.04), sill))
            for sy in (-1, 1):
                res.append(box("contraventana", (0.06, w / 2, h + 0.05), (x + out * 0.05, y + sy * (w * 0.75 + 0.05), z), shutter, uv_m=1.0))
        return res

    for x in (-2.6, 2.6):
        parts += window(x, fy, 1.75)
        parts += window(x, -fy, 1.75, out=1)
    parts += window(0, -fy, 1.75, out=1)
    for sx in (-1, 1):
        parts += window(sx * W / 2, 0, 1.75, axis_y=False, out=sx)
    return [join(parts, "casa")]


def build_windmill():
    """Molino manchego: torre encalada, caperuza cónica de madera, palo de gobierno; las aspas van en otro modelo."""
    plaster = mat_tex("yeso", os.path.join(ARGS.tex, "white_rough_plaster"), rough=0.9, tint=(0.97, 0.96, 0.93), tex_name="yeso")
    zocalo = mat_tex("zocalo", os.path.join(ARGS.tex, "white_rough_plaster"), rough=0.9, tint=(0.55, 0.45, 0.32), tex_name="yeso")
    wood = mat_tex("madera_oscura", os.path.join(ARGS.tex, "dark_wooden_planks"), rough=0.75, tex_name="madera_oscura")
    door = mat_tex("puerta", os.path.join(ARGS.tex, "green_rough_planks"), rough=0.7, tex_name="tablas_verdes")
    dark = mat_color("hueco", (0.03, 0.03, 0.035), 0.9)
    R0, R1, H = 3.1, 2.65, 7.6
    parts = [cylinder("torre", R0, R1, H, (0, 0, H / 2), plaster, seg=40, uv_m=2.0)]
    parts.append(cylinder("zocalo", R0 + 0.06, R0 + 0.03, 0.5, (0, 0, 0.25), zocalo, seg=40, uv_m=2.0))
    # Cornisa y caperuza.
    parts.append(cylinder("cornisa", R1 + 0.25, R1 + 0.25, 0.25, (0, 0, H + 0.12), wood, seg=40, uv_m=1.5))
    parts.append(cylinder("caperuza", R1 + 0.3, 0.12, 2.4, (0, 0, H + 0.25 + 1.2), wood, seg=40, uv_m=1.5))
    # Eje hacia delante (-Y), con la maza donde se sujetan las aspas.
    parts.append(cylinder("eje", 0.28, 0.28, 2.0, (0, -R1 - 0.6, H + 0.9), wood, seg=16, rot=(math.pi / 2, 0, 0)))
    # Palo de gobierno: de la caperuza al suelo por detrás.
    top = Vector((0, R1 + 0.2, H + 0.5))
    bottom = Vector((0, R0 + 4.2, 0.3))
    mid = (top + bottom) / 2
    d = top - bottom
    pole = cylinder("palo", 0.12, 0.12, d.length, mid, wood, seg=10)
    pole.rotation_euler = d.to_track_quat("Z", "Y").to_euler()
    parts.append(pole)
    parts.append(box("piedra", (0.6, 0.6, 0.35), (bottom.x, bottom.y, 0.17), zocalo, uv_m=1.0))
    # Puerta (-Y, a un lado del eje) y ventanucos.
    parts.append(box("puerta", (1.0, 0.25, 1.9), (0, -R0 + 0.06, 0.95 + 0.45), door, uv_m=1.2))
    for ang, z in ((-60, 3.0), (40, 4.8), (150, 2.2), (220, 5.6)):
        a = math.radians(ang - 90)
        r = R0 - (R0 - R1) * z / H
        b = box("ventanuco", (0.45, 0.2, 0.55), (math.cos(a) * (r - 0.02), math.sin(a) * (r - 0.02), z), dark)
        b.rotation_euler = (0, 0, a + math.pi / 2)
        parts.append(b)
    tower = join(parts, "molino")
    return [tower]


def build_sails():
    """Aspas del molino: 4 brazos con su enrejado. Centro de giro en el origen; eje de giro = Y de Blender (Z de Unity)."""
    wood = mat_tex("madera_oscura", os.path.join(ARGS.tex, "dark_wooden_planks"), rough=0.75, tex_name="madera_oscura")
    parts = [cylinder("maza", 0.45, 0.45, 0.6, (0, 0, 0), wood, seg=16, rot=(math.pi / 2, 0, 0))]
    L, w0, w1 = 8.6, 1.6, 2.0
    for k in range(4):
        rot = Matrix.Rotation(math.radians(45 + k * 90), 4, "Y")
        arm = []
        arm.append(box("vara", (0.22, 0.18, L), (0, -0.1, L / 2), wood, uv_m=1.0))
        # Enrejado a un lado de la vara (de 1,6 m al final).
        z0 = 1.6
        arm.append(box("larguero", (0.1, 0.12, L - z0), (w1, -0.12, (z0 + L) / 2), wood))
        n = 12
        for i in range(n + 1):
            z = z0 + (L - z0) * i / n
            arm.append(box("travesano", (w1 + 0.1, 0.08, 0.07), (w1 / 2, -0.12, z), wood))
        arm.append(box("larguero2", (0.07, 0.08, L - z0), (w1 * 0.5, -0.12, (z0 + L) / 2), wood))
        a = join(arm, "aspa")
        a.data.transform(rot)
        parts.append(a)
        _ = w0
    return [join(parts, "molino_aspas")]


def build_floodlights():
    """Torre de focos: mástil de chapa galvanizada sobre zapata, marco con 6 focos (submalla luz_blanca) y escalera."""
    metal = mat_color("metal_galv", (0.62, 0.64, 0.67), 0.42, 0.75)
    concrete = mat_tex("zocalo_gris", os.path.join(ARGS.tex, "white_rough_plaster"), rough=0.9, tint=(0.62, 0.62, 0.6), tex_name="yeso")
    housing = mat_color("foco_carcasa", (0.06, 0.065, 0.07), 0.45, 0.4)
    lens = mat_color("luz_blanca", (0.85, 0.85, 0.8), 0.1, emission=(1.0, 0.95, 0.82), strength=3.0)
    H = 12.5
    parts = [box("zapata", (1.3, 1.3, 0.6), (0, 0, 0.3), concrete, uv_m=1.5, bevel=0.04)]
    parts.append(cylinder("mastil", 0.28, 0.17, H, (0, 0, 0.6 + H / 2), metal, seg=12, uv_m=1.5, smooth=40))
    # Escalera por detrás.
    for sx in (-1, 1):
        parts.append(box("larguero", (0.05, 0.05, H - 1.2), (sx * 0.22, 0.34, 0.6 + 1.2 + (H - 1.2) / 2), metal))
    for i in range(int((H - 1.2) / 0.5)):
        parts.append(box("peldano", (0.44, 0.04, 0.04), (0, 0.34, 0.6 + 1.3 + i * 0.5), metal))
    # Marco inclinado hacia delante con 2 × 3 focos.
    top = 0.6 + H
    frame = []
    fw, fh = 3.4, 1.8
    frame.append(box("marco_sup", (fw, 0.12, 0.12), (0, 0, fh / 2), metal))
    frame.append(box("marco_inf", (fw, 0.12, 0.12), (0, 0, -fh / 2), metal))
    for sx in (-1, 1):
        frame.append(box("marco_lat", (0.12, 0.12, fh), (sx * fw / 2, 0, 0), metal))
    frame.append(box("marco_mid", (fw, 0.1, 0.1), (0, 0, 0), metal))
    for row in (-1, 1):
        for i in range(3):
            x = (i - 1) * 1.1
            z = row * fh / 4
            frame.append(box("carcasa", (0.85, 0.42, 0.62), (x, -0.25, z), housing, bevel=0.05))
            frame.append(box("lente", (0.72, 0.02, 0.5), (x, -0.47, z), lens))
    fr = join(frame, "marco")
    fr.data.transform(Matrix.Rotation(math.radians(18), 4, "X"))
    fr.location = (0, -0.1, top + 0.4)
    apply_all(fr)
    parts.append(fr)
    parts.append(box("soporte", (0.3, 0.3, 0.8), (0, 0, top + 0.1), metal))
    return [join(parts, "focos")]


def build_billboard():
    """Cartel publicitario sobre dos patas. La cara delantera usa el material "anuncio" (el juego cambia de anuncio)."""
    metal = mat_color("metal_galv", (0.62, 0.64, 0.67), 0.42, 0.75)
    back = mat_color("cartel_trasera", (0.2, 0.22, 0.25), 0.6, 0.3)
    ad = mat_image("anuncio", os.path.join(ARGS.ads, "cartel_0.png"), "cartel_0")
    for i in range(1, 5):
        src, dst = os.path.join(ARGS.ads, f"cartel_{i}.png"), os.path.join(OUT, f"cartel_{i}.png")
        if os.path.abspath(src) != os.path.abspath(dst):
            shutil.copy(src, dst)
    PW, PH, legs = 6.0, 2.53, 2.3
    parts = []
    for sx in (-1, 1):
        parts.append(box("pata", (0.2, 0.2, legs + PH), (sx * PW * 0.32, 0.12, (legs + PH) / 2), metal, uv_m=1.5))
        parts.append(box("tornapunta", (0.12, 0.12, 2.0), (sx * PW * 0.32, 0.7, 0.9), metal, rot=(math.radians(-30), 0, 0)))
    parts.append(box("trasera", (PW + 0.16, 0.1, PH + 0.16), (0, 0.02, legs + PH / 2), back, bevel=0.02))
    face = box("anuncio", (PW, 0.02, PH), (0, -0.04, legs + PH / 2), ad)
    me = face.data
    uv = me.uv_layers.new(name="UV")
    for p in me.polygons:
        for li in p.loop_indices:
            v = me.vertices[me.loops[li].vertex_index].co
            uv.data[li].uv = (v.x / PW + 0.5, v.z / PH + 0.5)
    parts.append(face)
    return [join(parts, "cartel")]


# ------------------------------------------------------------------ decorados de Poly Haven

def find_tex(image, model, kind):
    """Ruta de una textura del glTF (si Blender no la da absoluta, se busca en la carpeta textures del modelo)."""
    path = bpy.path.abspath(image.filepath)
    if os.path.exists(path):
        return path
    folder = os.path.join(ARGS.ph, model, "textures")
    for f in sorted(os.listdir(folder)):
        if f"_{kind}_" in f and "glass" not in f and "explosive" not in f.replace("Barrel_01_explosive", ""):
            return os.path.join(folder, f)
    raise FileNotFoundError(f"{model}: falta la textura {kind}")


def import_ph(name, target_tris):
    bpy.ops.import_scene.gltf(filepath=os.path.join(ARGS.ph, name, name + ".gltf"))
    objs = [o for o in bpy.context.selected_objects if o.type == "MESH"]
    ob = join(objs, name) if len(objs) > 1 else objs[0]
    apply_all(ob)
    tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    if tris > target_tris:
        mod = ob.modifiers.new("dec", "DECIMATE")
        mod.ratio = target_tris / tris
        mod.use_collapse_triangulate = True
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.modifier_apply(modifier="dec")
    ob.data.set_sharp_from_angle(angle=math.radians(50))
    # Material: textura de color y normales del glTF.
    for slot in ob.material_slots:
        m = slot.material
        if m is None or m.name in MATS:
            continue
        bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        info = {"name": m.name, "color": [1, 1, 1, 1], "smoothness": 0.35, "metallic": 0.0}
        base = bsdf.inputs["Base Color"].links
        if base:
            img = base[0].from_node
            while img.type != "TEX_IMAGE" and img.inputs and img.inputs[0].links:
                img = img.inputs[0].links[0].from_node
            if img.type == "TEX_IMAGE":
                info["texture"] = save_texture(find_tex(img.image, name, "diff"), f"{name.lower()}_diff")
        nl = bsdf.inputs["Normal"].links
        if nl:
            nm = nl[0].from_node
            if nm.inputs["Color"].links:
                info["normal"] = save_texture(find_tex(nm.inputs["Color"].links[0].from_node.image, name, "nor_gl"), f"{name.lower()}_normal")
        MATS[m.name] = info
    return ob


def build_barrels():
    red = import_ph("Barrel_01", 700)
    blue = import_ph("barrel_03", 600)
    blue2 = blue.copy()
    blue2.data = blue.data.copy()
    bpy.context.scene.collection.objects.link(blue2)
    red.location = (0.0, -0.28, 0)
    red.rotation_euler = (0, 0, 0.6)
    blue.location = (-0.36, 0.22, 0)
    blue2.location = (0.38, 0.24, 0)
    blue2.rotation_euler = (0, 0, 2.1)
    for o in (red, blue, blue2):
        apply_all(o)
    return [join([red, blue, blue2], "barriles")]


def build_tyres():
    tyre = import_ph("old_tyre", 420)
    # De pie en el glTF (eje Y): tumbado para apilarlo.
    tyre.parent = None
    apply_all(tyre)
    tyre.data.transform(Matrix.Rotation(math.pi / 2, 4, "X"))
    zmin = min(v.co.z for v in tyre.data.vertices)
    h = max(v.co.z for v in tyre.data.vertices) - zmin
    stacks = []
    for i in range(4):
        for j in range(4):
            t = tyre.copy()
            t.data = tyre.data
            bpy.context.scene.collection.objects.link(t)
            t.location = ((i - 1.5) * 0.6, 0, -zmin + j * h * 0.98)
            t.rotation_euler = (0, 0, (i * 4 + j) * 1.3)
            stacks.append(t)
    for t in stacks:
        t.data = t.data.copy()
        apply_all(t)
    bpy.data.objects.remove(tyre)
    return [join(stacks, "neumaticos")]


# ------------------------------------------------------------------ exportar

def export(ob, name, anchor=None):
    """Malla a JSON (escala 1/32, ejes de Unity), una submalla por material, y lista de materiales."""
    dg = bpy.context.evaluated_depsgraph_get()
    ev = ob.evaluated_get(dg)
    me = ev.to_mesh()
    me.calc_loop_triangles()
    uv_layer = me.uv_layers.active
    mw = ob.matrix_world
    nm = mw.to_3x3().inverted().transposed()
    verts, norms, uvs = [], [], []
    index = {}
    subs = {}
    for lt in me.loop_triangles:
        slot = ob.material_slots[lt.material_index].material if ob.material_slots else None
        mname = slot.name if slot else "default"
        tri = []
        for k, li in enumerate(lt.loops):
            v = mw @ me.vertices[me.loops[li].vertex_index].co
            n = (nm @ Vector(lt.split_normals[k])).normalized()
            uv = uv_layer.data[li].uv if uv_layer else (0.0, 0.0)
            key = (round(v.x, 5), round(v.y, 5), round(v.z, 5), round(n.x, 3), round(n.y, 3), round(n.z, 3), round(uv[0], 4), round(uv[1], 4))
            idx = index.get(key)
            if idx is None:
                idx = len(verts) // 3
                index[key] = idx
                # Blender (x, y, z) -> Unity (x, z, y), escala 1:32.
                verts += [v.x * SCALE, v.z * SCALE, v.y * SCALE]
                norms += [n.x, n.z, n.y]
                uvs += [uv[0], uv[1]]
            tri.append(idx)
        # El cambio de ejes (y <-> z) refleja la malla: se invierte el orden de cada triángulo para que las caras
        # miren hacia fuera en Unity (si no, se ven por dentro y el modelo parece transparente).
        subs.setdefault(mname, []).extend((tri[0], tri[2], tri[1]))
    ev.to_mesh_clear()
    xs, ys, zs = verts[0::3], verts[1::3], verts[2::3]
    data = {
        "name": name,
        "vertices": [round(x, 6) for x in verts],
        "normals": [round(x, 4) for x in norms],
        "uvs": [round(x, 5) for x in uvs],
        "submeshes": [{"material": k, "triangles": v} for k, v in subs.items()],
        "materials": [MATS[k] for k in subs if k in MATS],
        "size": [round(max(xs) - min(xs), 5), round(max(ys) - min(ys), 5), round(max(zs) - min(zs), 5)],
    }
    if anchor is not None:
        # Punto de enganche de otra pieza (las aspas del molino), en metros del juego y ejes de Unity.
        data["anchor"] = [round(anchor[0] * SCALE, 6), round(anchor[2] * SCALE, 6), round(anchor[1] * SCALE, 6)]
    with open(os.path.join(OUT, name + ".json"), "w") as f:
        json.dump(data, f, separators=(",", ":"))
    ntri = sum(len(v) for v in subs.values()) // 3
    print(f"{name}: {ntri} triángulos, {len(verts) // 3} vértices, tamaño {data['size']} m")
    return ntri


# ------------------------------------------------------------------ vistas

def render_views(objs, name, folder, car_ref=True, dist=1.0, extra=()):
    scene = bpy.context.scene
    # Suelo de césped de maqueta y coche de referencia (caja de 2 × 4,3 m reales, el tamaño de un coche a 1:32).
    grass = mat_color("render_cesped", (0.16, 0.32, 0.1), 0.9)
    ground = box("suelo", (60, 60, 0.02), (0, 0, -0.01), grass)
    helpers = [ground]
    if car_ref:
        helpers.append(load_game_car())
    mn = Vector((1e9, 1e9, 1e9))
    mx = -mn
    for o in objs:
        for v in o.bound_box:
            w = o.matrix_world @ Vector(v)
            mn = Vector(map(min, mn, w))
            mx = Vector(map(max, mx, w))
    if car_ref:
        helpers[-1].location = (mx.x + 1.8, mn.y + 1.0, 0)
        for v in helpers[-1].bound_box:
            w = helpers[-1].matrix_world @ Vector(v)
            mn = Vector(map(min, mn, w))
            mx = Vector(map(max, mx, w))
    center = (mn + mx) / 2
    radius = max((mx - mn).length / 2, 1.5)
    size = radius
    world = bpy.data.worlds.new("cielo")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.65, 0.8, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.9
    scene.world = world
    sun = bpy.data.objects.new("sol", bpy.data.lights.new("sol", "SUN"))
    sun.data.energy = 3.5
    sun.data.angle = math.radians(3)
    sun.rotation_euler = (math.radians(50), math.radians(10), math.radians(35))
    scene.collection.objects.link(sun)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.lens = 50
    scene.collection.objects.link(cam)
    scene.camera = cam
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 48
    scene.cycles.use_denoising = True
    scene.render.resolution_x, scene.render.resolution_y = 900, 700
    try:
        scene.view_settings.view_transform = "AgX"
    except TypeError:
        scene.view_settings.view_transform = "Filmic"
    paths = []
    for i, (az, el) in enumerate(((-35, 18), (145, 28))):
        a, e = math.radians(az), math.radians(el)
        d = radius / math.tan(math.radians(15.5)) * 1.02 * dist
        cam.location = center + Vector((math.sin(a) * math.cos(e) * d, -math.cos(a) * math.cos(e) * d, math.sin(e) * d))
        cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()
        p = os.path.join(folder, f"{name}_{i}.png")
        scene.render.filepath = p
        bpy.ops.render.render(write_still=True)
        paths.append(p)
    for h in helpers:
        bpy.data.objects.remove(h)
    bpy.data.objects.remove(sun)
    bpy.data.objects.remove(cam)
    return paths


def load_game_car():
    """Bestia V8 del juego (JSON de Resources/RailRush/Cars) como referencia de tamaño, a escala real (×32)."""
    folder = os.path.join(ROOT, "Assets", "RailRush", "Resources", "RailRush", "Cars")
    parts = []
    tex = bpy.data.images.load(os.path.join(folder, "muscle_atlas.png"))
    m, bsdf = principled("render_bestia")
    img = m.node_tree.nodes.new("ShaderNodeTexImage")
    img.image = tex
    m.node_tree.links.new(img.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.35
    with open(os.path.join(folder, "muscle_body.json")) as f:
        offsets = {w["mesh"]: (w["x"], w["y"], w["z"]) for w in json.load(f).get("wheels", [])}
    for fname in ["muscle_body"] + [f"muscle_wheel_{i}" for i in range(4)]:
        with open(os.path.join(folder, fname + ".json")) as f:
            d = json.load(f)
        v = d["vertices"]
        uv = d.get("uvs") or []
        me = bpy.data.meshes.new(fname)
        ox, oy, oz = offsets.get(fname, (0, 0, 0))
        verts = [((v[i] + ox) * 32, (v[i + 2] + oz) * 32, (v[i + 1] + oy) * 32) for i in range(0, len(v), 3)]
        faces = []
        for sm in d["submeshes"]:
            t = sm["triangles"]
            faces += [(t[i], t[i + 1], t[i + 2]) for i in range(0, len(t), 3)]
        me.from_pydata(verts, [], faces)
        if uv:
            layer = me.uv_layers.new(name="UV")
            for poly in me.polygons:
                for li in poly.loop_indices:
                    vi = me.loops[li].vertex_index
                    layer.data[li].uv = (uv[vi * 2], uv[vi * 2 + 1])
        me.materials.append(m)
        for poly in me.polygons:
            poly.use_smooth = True
        ob = bpy.data.objects.new(fname, me)
        bpy.context.scene.collection.objects.link(ob)
        parts.append(ob)
    car = join(parts, "bestia_ref")
    # Ruedas: el JSON del coche lleva sus posiciones; si no, se quedan en el origen (solo es una referencia).
    car.rotation_euler = (0, 0, math.radians(20))
    return car


BUILDERS = [
    ("cono", build_cone),
    ("semaforo", build_start_lights),
    ("casa", build_house),
    ("molino", build_windmill),
    ("focos", build_floodlights),
    ("cartel", build_billboard),
    ("barriles", build_barrels),
    ("neumaticos", build_tyres),
]


def main():
    global ARGS, OUT
    ap = argparse.ArgumentParser()
    ap.add_argument("--ph", required=True, help="carpeta con los glTF de Poly Haven (una subcarpeta por modelo)")
    ap.add_argument("--tex", required=True, help="carpeta con las texturas de Poly Haven (una subcarpeta por textura)")
    ap.add_argument("--ads", default=None, help="carpeta con cartel_*.png y pancarta.png (make_ad_textures.py)")
    ap.add_argument("--out", default=OUT)
    ap.add_argument("--render", default=None)
    ap.add_argument("--only", default=None)
    ARGS = ap.parse_args()
    OUT = ARGS.out
    os.makedirs(OUT, exist_ok=True)
    ARGS.ads = ARGS.ads or OUT
    for name, fn in BUILDERS:
        if ARGS.only and name not in ARGS.only.split(","):
            continue
        bpy.ops.wm.read_factory_settings(use_empty=True)
        MATS.clear()
        objs = fn()
        hub = (0, -2.65 - 1.55, 7.6 + 0.9) if name == "molino" else None
        export(objs[0], name, hub)
        shown = list(objs)
        if name == "molino":
            sails = build_sails()[0]
            export(sails, "molino_aspas")
            # En la vista, las aspas en su sitio (delante del eje).
            sails.location = hub
            shown.append(sails)
        if ARGS.render:
            os.makedirs(ARGS.render, exist_ok=True)
            render_views(shown, name, ARGS.render)


if __name__ == "__main__":
    main()
