"""
Escenario del bosque, paso 2: desenvuelve la malla reducida y hornea desde la de alta (con Blender como módulo de Python).

  /ruta/venv-py311/bin/python bake_forest.py salida_paso1/ ../../Assets/RailRush/Resources/RailRush/Forest [--size 4096]

Pinta por zonas a partir de las máscaras del paso 1 (no hay textura de Meshy): pradera con dos hierbas de Poly Haven,
tierra del bosque bajo los árboles, roca en paredes, rocas y desmontes, barro bajo el agua, copas en verdes con
variación y troncos de corteza. Hornea color, normales (relieve del modelo original) y oclusión, y escribe:
bosque_color.png (color × oclusión), bosque_normal.png, bosque_malla.bytes (en trozos), bosque_colision.bytes y
bosque_suelo.bytes (ver Runtime/Track/ForestScenery.cs).
"""
import os, struct, sys, time, math
import numpy as np
import bpy
import trimesh

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import unwrap

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, '..', '..'))
GROUND_TEX = os.path.join(REPO, 'Assets', 'RailRush', 'Resources', 'RailRush', 'Ground')
TEX = os.path.join(HERE, 'textures')
TILES = 3  # trozos por lado (3 × 3)


def log(*a):
    print(time.strftime('%H:%M:%S'), *a, flush=True)


def to_blender(v):   # juego (x, y arriba, z) -> Blender (x, z, y arriba); es un espejo, como el paso de zurdo a diestro
    return np.stack([v[:, 0], v[:, 2], v[:, 1]], 1)


def make_object(name, v, f, colors=None):
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(v))
    me.vertices.foreach_set('co', to_blender(v).astype(np.float32).ravel())
    me.loops.add(len(f) * 3)
    # El espejo invierte el sentido de giro: se dan la vuelta los triángulos para que las normales miren hacia fuera.
    me.loops.foreach_set('vertex_index', f[:, ::-1].astype(np.int32).ravel())
    me.polygons.add(len(f))
    me.polygons.foreach_set('loop_start', np.arange(0, len(f) * 3, 3, dtype=np.int32))
    me.polygons.foreach_set('use_smooth', np.ones(len(f), bool))
    me.update(calc_edges=True)
    if colors is not None:
        ca = me.color_attributes.new('mascaras', 'FLOAT_COLOR', 'POINT')
        ca.data.foreach_set('color', colors.astype(np.float32).ravel())
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def img_node(nt, path, scale, mapping_src, blend=0.25):
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = bpy.data.images.load(path)
    tex.projection = 'BOX'
    tex.projection_blend = blend
    mp = nt.nodes.new('ShaderNodeMapping')
    mp.inputs['Scale'].default_value = (1 / scale, 1 / scale, 1 / scale)
    nt.links.new(mapping_src, mp.inputs['Vector'])
    nt.links.new(mp.outputs['Vector'], tex.inputs['Vector'])
    return tex.outputs['Color']


def paint_material():
    """Material de emisión de la malla de alta: el color de cada zona (se hornea como EMIT)."""
    mat = bpy.data.materials.new('pintura')
    mat.use_nodes = True
    nt = mat.node_tree
    for n in list(nt.nodes): nt.nodes.remove(n)
    L = nt.links.new
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    emi = nt.nodes.new('ShaderNodeEmission')
    L(emi.outputs['Emission'], out.inputs['Surface'])
    tc = nt.nodes.new('ShaderNodeTexCoord')
    obj = tc.outputs['Object']
    attr = nt.nodes.new('ShaderNodeAttribute'); attr.attribute_name = 'mascaras'
    sep = nt.nodes.new('ShaderNodeSeparateColor'); L(attr.outputs['Color'], sep.inputs['Color'])
    veg_h = sep.outputs['Red']; cut = sep.outputs['Green']; wet = sep.outputs['Blue']; rough = attr.outputs['Alpha']
    geo = nt.nodes.new('ShaderNodeNewGeometry')
    nxyz = nt.nodes.new('ShaderNodeSeparateXYZ'); L(geo.outputs['Normal'], nxyz.inputs['Vector'])
    nz = nxyz.outputs['Z']

    def math_node(op, a, b=None, clamp=False):
        m = nt.nodes.new('ShaderNodeMath'); m.operation = op; m.use_clamp = clamp
        if isinstance(a, (int, float)): m.inputs[0].default_value = a
        else: L(a, m.inputs[0])
        if b is not None:
            if isinstance(b, (int, float)): m.inputs[1].default_value = b
            else: L(b, m.inputs[1])
        return m.outputs[0]

    def smooth(x, e0, e1):
        m = nt.nodes.new('ShaderNodeMapRange'); m.interpolation_type = 'SMOOTHSTEP'
        L(x, m.inputs['Value']); m.inputs['From Min'].default_value = e0; m.inputs['From Max'].default_value = e1
        return m.outputs['Result']

    def mix(fac, a, b):
        m = nt.nodes.new('ShaderNodeMix'); m.data_type = 'RGBA'; m.clamp_factor = True
        if isinstance(fac, float): m.inputs['Factor'].default_value = fac
        else: L(fac, m.inputs['Factor'])
        for sock, val in ((m.inputs[6], a), (m.inputs[7], b)):
            if isinstance(val, tuple): sock.default_value = val
            else: L(val, sock)
        return m.outputs[2]

    def noise(scale, detail=3.0, rough_=0.55):
        n = nt.nodes.new('ShaderNodeTexNoise'); n.inputs['Scale'].default_value = scale
        n.inputs['Detail'].default_value = detail; n.inputs['Roughness'].default_value = rough_
        L(obj, n.inputs['Vector'])
        return n.outputs['Fac']

    def ramp(fac, stops):
        r = nt.nodes.new('ShaderNodeValToRGB'); cr = r.color_ramp
        cr.elements[0].position, cr.elements[0].color = stops[0]
        cr.elements[1].position, cr.elements[1].color = stops[-1]
        for pos, c in stops[1:-1]:
            e = cr.elements.new(pos); e.color = c
        L(fac, r.inputs['Fac'])
        return r.outputs['Color']

    def tint(col, rgb):
        m = nt.nodes.new('ShaderNodeMix'); m.data_type = 'RGBA'; m.blend_type = 'MULTIPLY'
        m.inputs['Factor'].default_value = 1.0
        L(col, m.inputs[6]); m.inputs[7].default_value = rgb + (1.0,)
        return m.outputs[2]

    grass_a = img_node(nt, os.path.join(GROUND_TEX, 'hierba.jpg'), 0.32, obj)
    grass_b = img_node(nt, os.path.join(GROUND_TEX, 'cesped.jpg'), 0.26, obj)
    forest = img_node(nt, os.path.join(TEX, 'forest_ground_04_diff_1k.jpg'), 0.30, obj)
    rock = img_node(nt, os.path.join(TEX, 'rock_face_03_diff_1k.jpg'), 0.22, obj)
    bark = img_node(nt, os.path.join(TEX, 'bark_brown_02_diff_1k.jpg'), 0.06, obj, 0.4)
    dirt = img_node(nt, os.path.join(GROUND_TEX, 'tierra.jpg'), 0.25, obj)

    # Pradera: dos hierbas mezcladas por manchas grandes, algo más vivas (maqueta).
    grass = mix(smooth(noise(2.2), 0.42, 0.62), tint(grass_a, (0.88, 1.0, 0.72)), tint(grass_b, (0.82, 0.95, 0.70)))
    grass = mix(math_node('MULTIPLY', smooth(noise(6.0), 0.58, 0.72), 0.55), grass, tint(forest, (0.95, 0.95, 0.85)))
    # Copas: verdes con variación por zonas (cada árbol un tono) y grano fino.
    leaf_var = ramp(noise(3.5, 1.0), [(0.0, (0.035, 0.085, 0.025, 1)), (0.5, (0.06, 0.14, 0.03, 1)), (1.0, (0.12, 0.20, 0.04, 1))])
    leaf_fine = smooth(noise(90.0, 2.0), 0.3, 0.75)
    foliage = mix(math_node('MULTIPLY', leaf_fine, 0.30), leaf_var, (0.16, 0.26, 0.06, 1.0))
    foliage = mix(math_node('MULTIPLY', smooth(nz, -0.3, 0.9), 0.35), tint(foliage, (0.7, 0.75, 0.7)), foliage)  # luz cenital
    # Matas bajas: verde claro.
    tufts = mix(leaf_fine, (0.10, 0.18, 0.05, 1.0), (0.20, 0.30, 0.08, 1.0))
    rock_c = tint(rock, (0.85, 0.85, 0.82))
    wall = mix(smooth(noise(4.0), 0.45, 0.65), rock_c, tint(dirt, (0.9, 0.8, 0.7)))

    veg_m = math_node('MULTIPLY', veg_h, 0.40)               # metros sobre el suelo
    steep = math_node('SUBTRACT', 1.0, smooth(nz, 0.45, 0.78))
    cls = math_node('MULTIPLY', rough, 4.0)                  # canal A = clase / 4 (ver build_forest.classify)

    def is_cls(k):
        return math_node('LESS_THAN', math_node('ABSOLUTE', math_node('SUBTRACT', cls, float(k))), 0.5)

    # Suelo: pradera en llano, roca y tierra en pendiente, tierra en lo recién cortado, barro bajo el agua.
    col = mix(steep, grass, wall)
    col = mix(smooth(cut, 0.05, 0.3), col, mix(steep, tint(forest, (0.9, 0.85, 0.75)), rock_c))
    col = mix(smooth(wet, 0.0, 0.5), col, tint(dirt, (0.45, 0.50, 0.40)))
    # Rocas: gris con musgo en lo alto.
    # Rocas: gris, con hierba y musgo encima (lo llano de las rocas grandes es pradera).
    rock_obj = mix(smooth(nz, 0.70, 0.88), rock_c, mix(smooth(noise(25.0), 0.4, 0.6), grass, tint(grass, (0.7, 0.8, 0.6))))
    col = mix(is_cls(1), col, rock_obj)
    col = mix(is_cls(2), col, foliage)
    col = mix(is_cls(3), col, tint(bark, (0.8, 0.68, 0.55)))
    col = mix(is_cls(4), col, tufts)
    L(col, emi.inputs['Color'])
    return mat


def target_material(name, img):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = img
    nt.nodes.active = tex
    return mat


def bake(low, hi, kind, size, samples=1):
    img = bpy.data.images.new('bake_' + kind, size, size, alpha=False, float_buffer=(kind == 'NORMAL'))
    if kind == 'NORMAL': img.colorspace_settings.name = 'Non-Color'
    low.data.materials.clear(); low.data.materials.append(target_material('t_' + kind, img))
    sc = bpy.context.scene
    sc.cycles.samples = samples
    bpy.ops.object.select_all(action='DESELECT')
    hi.select_set(True); low.select_set(True)
    bpy.context.view_layer.objects.active = low
    log('horneando', kind, size)
    bpy.ops.object.bake(type=kind, use_selected_to_active=True, cage_extrusion=0.012, max_ray_distance=0.03,
                        margin=6, normal_space='TANGENT')
    px = np.array(img.pixels[:], dtype=np.float32).reshape(size, size, 4)
    return px


def save_png(px, path, linear=False):
    from PIL import Image
    a = np.clip(px[::-1, :, :3], 0, 1)
    if not linear:
        a = np.where(a <= 0.0031308, a * 12.92, 1.055 * np.power(a, 1 / 2.4) - 0.055)
    Image.fromarray((a * 255 + 0.5).astype(np.uint8)).save(path, optimize=True)


def write_mesh_bytes(path, chunks, with_uv):
    with open(path, 'wb') as fp:
        fp.write(b'RRFM'); fp.write(struct.pack('<ii', 1, len(chunks)))
        for c in chunks:
            v, i = c['v'], c['i']
            fp.write(struct.pack('<ii', len(v), len(i)))
            fp.write(v.astype('<f4').tobytes())
            if with_uv:
                fp.write(np.round(np.clip(c['n'], -1, 1) * 32767).astype('<i2').tobytes())
                fp.write(np.round(np.clip(c['uv'], 0, 1) * 65535).astype('<u2').tobytes())
            fp.write(i.astype('<u4').tobytes())


def split_tiles(v, f, extra):
    cen = v[f].mean(1)
    x0, x1 = v[:, 0].min(), v[:, 0].max(); z0, z1 = v[:, 2].min(), v[:, 2].max()
    tx = np.clip(((cen[:, 0] - x0) / (x1 - x0) * TILES).astype(int), 0, TILES - 1)
    tz = np.clip(((cen[:, 2] - z0) / (z1 - z0) * TILES).astype(int), 0, TILES - 1)
    out = []
    for t in range(TILES * TILES):
        ft = f[(tz * TILES + tx) == t]
        if len(ft) == 0: continue
        used, inv = np.unique(ft, return_inverse=True)
        c = {'v': v[used], 'i': inv.reshape(-1).astype(np.uint32)}
        for k, a in extra.items(): c[k] = a[used]
        out.append(c)
    return out


def main(src, dst, size):
    os.makedirs(dst, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'
    sc.render.bake.use_pass_direct = False; sc.render.bake.use_pass_indirect = False

    hi_m = trimesh.load(os.path.join(src, 'bosque_alta.ply'), process=False)
    cols = np.asarray(hi_m.visual.vertex_colors, np.float32) / 255.0
    hi = make_object('alta', np.asarray(hi_m.vertices), np.asarray(hi_m.faces), cols)
    log('alta en Blender', len(hi_m.faces))
    lo_m = trimesh.load(os.path.join(src, 'bosque_baja.obj'), process=False)
    log('desenvolviendo UV (xatlas)')
    lf, luv, _ = unwrap.unwrap(np.asarray(lo_m.vertices), np.asarray(lo_m.faces), size)
    low = make_object('baja', np.asarray(lo_m.vertices), lf)
    uvl = low.data.uv_layers.new(name='UVMap')
    if len(low.data.loops) != len(lf) * 3:
        raise RuntimeError('Blender ha quitado triángulos de la malla reducida: las UV no casan')
    uvl.data.foreach_set('uv', luv[:, ::-1].astype(np.float32).ravel())
    hi.data.materials.append(paint_material())
    log('UV hechas')

    color = bake(low, hi, 'EMIT', size)
    normal = bake(low, hi, 'NORMAL', size)
    ao = bake(low, hi, 'AO', size, samples=24)
    occl = np.clip(ao[:, :, :1], 0, 1) ** 0.75
    save_png(color * (0.30 + 0.70 * occl), os.path.join(dst, 'bosque_color.png'))
    save_png(normal, os.path.join(dst, 'bosque_normal.png'), linear=True)
    log('texturas guardadas')

    # Malla reducida con UV: un vértice por (vértice, UV) y normales suaves.
    me = low.data
    nl = len(me.loops)
    lv = np.zeros(nl, np.int32); me.loops.foreach_get('vertex_index', lv)
    uv = np.zeros(nl * 2, np.float32); me.uv_layers.active.data.foreach_get('uv', uv); uv = uv.reshape(-1, 2)
    cn = np.zeros(nl * 3, np.float32); me.corner_normals.foreach_get('vector', cn); cn = cn.reshape(-1, 3)
    co = np.zeros(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
    key = np.c_[lv, np.round(uv * 65535).astype(np.int64)]
    uk, inv = np.unique(key, axis=0, return_inverse=True); inv = inv.ravel()
    first = np.zeros(len(uk), np.int64); first[inv[::-1]] = np.arange(nl)[::-1]
    pos_b = co[lv[first]]; nor_b = np.zeros((len(uk), 3)); np.add.at(nor_b, inv, cn)
    nor_b /= np.linalg.norm(nor_b, axis=1, keepdims=True) + 1e-9
    back = lambda a: np.stack([a[:, 0], a[:, 2], a[:, 1]], 1)   # Blender -> juego
    pos = back(pos_b); nor = back(nor_b); uvs = uv[first]
    faces = inv.reshape(-1, 3)[:, ::-1]   # vuelta al sentido de Unity
    chunks = split_tiles(pos, faces, {'n': nor, 'uv': uvs})
    write_mesh_bytes(os.path.join(dst, 'bosque_malla.bytes'), chunks, True)
    log('malla:', len(pos), 'vértices', len(faces), 'triángulos en', len(chunks), 'trozos')

    c = np.load(os.path.join(src, 'bosque_colision.npz'))
    write_mesh_bytes(os.path.join(dst, 'bosque_colision.bytes'), [{'v': c['v'], 'i': c['f'].reshape(-1).astype(np.uint32)}], False)

    g = np.load(os.path.join(src, 'bosque_suelo.npz'))
    h = g['h']; nz_, nx_ = h.shape
    vmin = pos.min(0); vmax = pos.max(0)
    with open(os.path.join(dst, 'bosque_suelo.bytes'), 'wb') as fp:
        fp.write(b'RRGH'); fp.write(struct.pack('<iii', 2, nx_, nz_))
        fp.write(struct.pack('<fffff', float(g['x0']), float(g['z0']), float(g['res']), float(g['water']), float(-vmin[1])))
        fp.write(struct.pack('<ffff', float(vmin[0]), float(vmin[2]), float(vmax[0] - vmin[0]), float(vmax[2] - vmin[2])))
        fp.write(struct.pack('<ffff', *[float(a) for a in g['water_rect']]))
        fp.write(h.astype('<f4').tobytes())
    log('hecho')


if __name__ == '__main__':
    args = sys.argv[1:]
    size = 4096
    if '--size' in args:
        i = args.index('--size'); size = int(args[i + 1]); del args[i:i + 2]
    main(args[0], args[1], size)
