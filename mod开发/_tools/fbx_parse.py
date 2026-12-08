import struct
import zlib
import sys

path = r"d:\G\Worst Class Ever\mod开发\大肥鱼\上班鱼_by_木子恶魔_f2d5f0024ae8b34c6543bb82896791ac\FBX\肥鱼克.fbx"
data = open(path, "rb").read()

header = data[:27]
version = struct.unpack_from("<I", data, 23)[0]
print("version", version, "header", header)

def read_props(buf, off, count):
    props = []
    for _ in range(count):
        t = chr(buf[off]); off += 1
        if t == "Y":
            v = struct.unpack_from("<h", buf, off)[0]; off += 2
        elif t == "C":
            v = buf[off]; off += 1
        elif t == "I":
            v = struct.unpack_from("<i", buf, off)[0]; off += 4
        elif t == "F":
            v = struct.unpack_from("<f", buf, off)[0]; off += 4
        elif t == "D":
            v = struct.unpack_from("<d", buf, off)[0]; off += 8
        elif t == "L":
            v = struct.unpack_from("<q", buf, off)[0]; off += 8
        elif t == "f" or t == "d" or t == "l" or t == "i" or t == "b":
            ln, enc, clen = struct.unpack_from("<III", buf, off); off += 12
            raw = buf[off:off+clen]; off += clen
            if enc == 1:
                raw = zlib.decompress(raw)
            if t == "f":
                v = list(struct.unpack("<%df" % ln, raw))
            elif t == "d":
                v = list(struct.unpack("<%dd" % ln, raw))
            elif t == "l":
                v = list(struct.unpack("<%dq" % ln, raw))
            elif t == "i":
                v = list(struct.unpack("<%di" % ln, raw))
            else:
                v = raw
        elif t == "S" or t == "R":
            if t == "S":
                ln, = struct.unpack_from("<I", buf, off); off += 4
                raw = buf[off:off+ln]; off += ln
                v = raw.decode("utf-8", "replace")
            else:
                ln, = struct.unpack_from("<I", buf, off); off += 4
                v = buf[off:off+ln]; off += ln
        else:
            raise ValueError("prop type %r at %d" % (t, off))
        props.append(v)
    return props, off

objects = []

def parse_node(buf, off, depth, out):
    if off + 13 > len(buf):
        return None
    end_off, num_props, prop_len, name_len = struct.unpack_from("<IIIB", buf, off)
    if end_off == 0:
        return None
    name = buf[off+13:off+13+name_len].decode("ascii", "replace")
    p_off = off + 13 + name_len
    props, _ = read_props(buf, p_off, num_props)
    out.append((depth, name, props))
    child_off = p_off + prop_len
    while child_off < end_off - 13:
        r = parse_node(buf, child_off, depth + 1, out)
        if r is None:
            break
        child_off = r
    return end_off

off = 27
nodes = []
while off < len(data) - 200:
    before = off
    r = parse_node(data, off, 0, nodes)
    if r is None or r <= before:
        break
    off = r
    if len(nodes) > 200000:
        break

print("nodes", len(nodes))
model_names = []
geom = 0
for depth, name, props in nodes:
    if name == "Model" and len(props) >= 2:
        model_names.append(props[1] if isinstance(props[1], str) else str(props[1]))
    if name == "Geometry":
        geom += 1
print("models", len(model_names), "geometries", geom)
seen = []
for m in model_names:
    if m not in seen:
        seen.append(m)
print("unique", len(seen))
for m in seen[:400]:
    print("  ", m)
