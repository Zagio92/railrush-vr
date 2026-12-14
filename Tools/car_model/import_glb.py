#!/usr/bin/env python3
"""
Convierte un coche en .glb (glTF binario, una textura atlas) al formato JSON de malla que carga
el juego (CarModelLibrary), y guarda la textura como PNG al lado.

- Pasa de glTF (mano derecha) a Unity (mano izquierda) invirtiendo X y el orden de los triángulos.
- Escala el coche para que su ancho total sea --width metros (1:32 ~ 0,060 m).
- Apoya las ruedas en y = 0 y coloca la guía delante del eje delantero.
- Las mallas cuyo nodo contiene "Wheel" se exportan como ruedas aparte (giran en el juego).

Uso:  python3 import_glb.py coche.glb nombre [--width 0.060] [--out carpeta]
"""
import argparse
import json
import os
import struct

COMP = {5120: ("b", 1), 5121: ("B", 1), 5122: ("h", 2), 5123: ("H", 2), 5125: ("I", 4), 5126: ("f", 4)}
NCOMP = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}


def read_glb(path):
    data = open(path, "rb").read()
    magic, _, _ = struct.unpack_from("<4sII", data, 0)
    assert magic == b"glTF", "no es un .glb"
    off = 12
    js, binary = None, None
    while off < len(data):
        clen, ctype = struct.unpack_from("<II", data, off)
        chunk = data[off + 8: off + 8 + clen]
        if ctype == 0x4E4F534A:
            js = json.loads(chunk)
        elif ctype == 0x004E4942:
            binary = chunk
        off += 8 + clen
    return js, binary


def accessor(js, binary, idx):
    a = js["accessors"][idx]
    bv = js["bufferViews"][a["bufferView"]]
    fmt, size = COMP[a["componentType"]]
    n = NCOMP[a["type"]]
    stride = bv.get("byteStride") or size * n
    base = bv.get("byteOffset", 0) + a.get("byteOffset", 0)
    out = []
    for i in range(a["count"]):
        vals = struct.unpack_from("<" + fmt * n, binary, base + i * stride)
        out.append(vals if n > 1 else vals[0])
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("glb")
    ap.add_argument("name")
    ap.add_argument("--width", type=float, default=0.060)
    ap.add_argument("--out", default=os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "RailRush", "Resources", "RailRush", "Cars"))
    args = ap.parse_args()
    js, binary = read_glb(args.glb)

    parts = []  # (nodo, traslación, vértices, normales, uvs, índices)
    for node in js["nodes"]:
        if "mesh" not in node:
            continue
        t = node.get("translation", [0, 0, 0])
        for prim in js["meshes"][node["mesh"]]["primitives"]:
            at = prim["attributes"]
            pos = accessor(js, binary, at["POSITION"])
            nrm = accessor(js, binary, at["NORMAL"]) if "NORMAL" in at else [(0, 1, 0)] * len(pos)
            uv = accessor(js, binary, at["TEXCOORD_0"]) if "TEXCOORD_0" in at else [(0, 0)] * len(pos)
            idx = accessor(js, binary, prim["indices"]) if "indices" in prim else list(range(len(pos)))
            parts.append((node.get("name", ""), t, pos, nrm, uv, idx))

    # Medidas globales (en glTF) para escalar y apoyar en el suelo.
    allx, ally = [], []
    for name, t, pos, *_ in parts:
        allx += [p[0] + t[0] for p in pos]
        ally += [p[1] + t[1] for p in pos]
    width = max(allx) - min(allx)
    s = args.width / width
    ground = min(ally)

    def conv(p, t=(0, 0, 0)):
        # glTF -> Unity: x invertida; escala y suelo en y = 0.
        return [round(-(p[0] + t[0]) * s, 6), round((p[1] + t[1] - ground) * s, 6), round((p[2] + t[2]) * s, 6)]

    body = {"v": [], "n": [], "uv": [], "tri": []}
    wheels = []
    front_axle = None
    for name, t, pos, nrm, uv, idx in parts:
        if "wheel" in name.lower():
            w = {"v": [], "n": [], "uv": [], "tri": []}
            for p in pos:
                w["v"] += [round(-p[0] * s, 6), round(p[1] * s, 6), round(p[2] * s, 6)]
            for q in nrm:
                w["n"] += [round(-q[0], 4), round(q[1], 4), round(q[2], 4)]
            for q in uv:
                w["uv"] += [round(q[0], 5), round(1 - q[1], 5)]
            for i in range(0, len(idx), 3):
                w["tri"] += [idx[i], idx[i + 2], idx[i + 1]]
            radius = max(max(abs(p[1]), abs(p[2])) for p in pos) * s
            c = conv((0, 0, 0), t)
            wname = f"{args.name}_wheel_{len(wheels)}"
            wheels.append({"x": c[0], "y": round((t[1] - ground) * s, 6), "z": c[2], "width": 0.0, "mesh": wname,
                           "radius": radius, "data": w})
            if front_axle is None or c[2] > front_axle:
                front_axle = c[2]
            continue
        base = len(body["v"]) // 3
        for p in pos:
            body["v"] += conv(p, t)
        for q in nrm:
            body["n"] += [round(-q[0], 4), round(q[1], 4), round(q[2], 4)]
        for q in uv:
            body["uv"] += [round(q[0], 5), round(1 - q[1], 5)]
        for i in range(0, len(idx), 3):
            body["tri"] += [base + idx[i], base + idx[i + 2], base + idx[i + 1]]

    # Textura (primera imagen del archivo).
    tex_name = f"{args.name}_atlas"
    os.makedirs(args.out, exist_ok=True)
    if js.get("images"):
        img = js["images"][0]
        bv = js["bufferViews"][img["bufferView"]]
        png = binary[bv.get("byteOffset", 0): bv.get("byteOffset", 0) + bv["byteLength"]]
        with open(os.path.join(args.out, tex_name + ".png"), "wb") as f:
            f.write(png)

    zs = body["v"][2::3]
    length = max(zs) - min(zs)
    wheel_r = max(w["radius"] for w in wheels) if wheels else 0.01
    model = {
        "name": args.name + "_body",
        "vertices": body["v"], "normals": body["n"], "uvs": body["uv"],
        "submeshes": [{"material": "texture", "triangles": body["tri"]}],
        "texture": tex_name,
        "wheelsOriented": True,
        "wheels": [{k: w[k] for k in ("x", "y", "z", "width", "mesh")} for w in wheels],
        "guideZ": round((front_axle or 0) + 0.010, 5),
        "wheelRadius": round(wheel_r, 6),
        "length": round(length, 6),
    }
    with open(os.path.join(args.out, args.name + "_body.json"), "w") as f:
        json.dump(model, f, separators=(",", ":"))
    for w in wheels:
        d = w["data"]
        with open(os.path.join(args.out, w["mesh"] + ".json"), "w") as f:
            json.dump({"name": w["mesh"], "vertices": d["v"], "normals": d["n"], "uvs": d["uv"],
                       "submeshes": [{"material": "texture", "triangles": d["tri"]}], "texture": tex_name}, f, separators=(",", ":"))
    print(f"{args.name}: escala {s:.5f}, largo {length * 1000:.0f} mm, ancho {args.width * 1000:.0f} mm, "
          f"alto {(max(ally) - ground) * s * 1000:.0f} mm, {len(body['v']) // 3} vértices, {len(wheels)} ruedas, "
          f"radio rueda {wheel_r * 1000:.1f} mm, guía en z = {model['guideZ'] * 1000:.0f} mm")


if __name__ == "__main__":
    main()
