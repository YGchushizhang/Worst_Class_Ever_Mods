"""PMX 2.0 解析（只读网格、材质、骨骼）。"""
import struct
import os
import numpy as np


class Reader:
    def __init__(self, data):
        self.d = data
        self.o = 0

    def u8(self):
        v = self.d[self.o]
        self.o += 1
        return v

    def u16(self):
        v = struct.unpack_from("<H", self.d, self.o)[0]
        self.o += 2
        return v

    def i32(self):
        v = struct.unpack_from("<i", self.d, self.o)[0]
        self.o += 4
        return v

    def f32(self):
        v = struct.unpack_from("<f", self.d, self.o)[0]
        self.o += 4
        return v

    def vec(self, n):
        v = struct.unpack_from("<%df" % n, self.d, self.o)
        self.o += 4 * n
        return v

    def text(self, encoding):
        n = self.i32()
        raw = self.d[self.o:self.o + n]
        self.o += n
        return raw.decode("utf-16-le" if encoding == 0 else "utf-8", "replace")

    def idx(self, size, signed=True):
        if size == 1:
            v = self.d[self.o]
            self.o += 1
            return v - 256 if signed and v > 127 else v
        if size == 2:
            v = struct.unpack_from("<H", self.d, self.o)[0]
            self.o += 2
            return v - 65536 if signed and v > 32767 else v
        v = struct.unpack_from("<i", self.d, self.o)[0]
        self.o += 4
        return v


class PmxModel:
    pass


def load(path, with_bones=False):
    data = open(path, "rb").read()
    r = Reader(data)
    if data[:4] != b"PMX ":
        raise ValueError("not pmx")
    m = PmxModel()
    r.o = 4
    m.version = r.f32()
    globals_count = r.u8()
    g = [r.u8() for _ in range(globals_count)]
    m.encoding = g[0]
    m.add_uv = g[1]
    m.vertex_index_size = g[2]
    m.texture_index_size = g[3]
    m.material_index_size = g[4]
    m.bone_index_size = g[5]
    m.morph_index_size = g[6]
    m.rigid_index_size = g[7]
    m.name = r.text(m.encoding)
    r.text(m.encoding)
    r.text(m.encoding)
    r.text(m.encoding)

    n = r.i32()
    pos = np.zeros((n, 3), np.float32)
    nrm = np.zeros((n, 3), np.float32)
    uv = np.zeros((n, 2), np.float32)
    bone_idx = np.zeros((n, 4), np.int32)
    bone_w = np.zeros((n, 4), np.float32)
    for i in range(n):
        pos[i] = r.vec(3)
        nrm[i] = r.vec(3)
        uv[i] = r.vec(2)
        if m.add_uv:
            r.vec(4 * m.add_uv)
        weight_type = r.u8()
        if weight_type == 0:
            bone_idx[i, 0] = r.idx(m.bone_index_size, False)
            bone_w[i, 0] = 1.0
        elif weight_type == 1:
            bone_idx[i, 0] = r.idx(m.bone_index_size, False)
            bone_idx[i, 1] = r.idx(m.bone_index_size, False)
            bone_w[i, 0] = r.f32()
            bone_w[i, 1] = 1.0 - bone_w[i, 0]
        elif weight_type == 2:
            for k in range(4):
                bone_idx[i, k] = r.idx(m.bone_index_size, False)
                bone_w[i, k] = r.f32()
        elif weight_type == 3:
            bone_idx[i, 0] = r.idx(m.bone_index_size, False)
            bone_idx[i, 1] = r.idx(m.bone_index_size, False)
            bone_w[i, 0] = r.f32()
            bone_w[i, 1] = 1.0 - bone_w[i, 0]
            r.vec(9)
        elif weight_type == 4:
            for k in range(4):
                bone_idx[i, k] = r.idx(m.bone_index_size, False)
                bone_w[i, k] = r.f32()
        else:
            raise ValueError("weight type %d" % weight_type)
        r.f32()
    m.positions = pos
    m.normals = nrm
    m.uvs = uv
    m.vertex_bones = bone_idx
    m.vertex_weights = bone_w

    face_count = r.i32()
    tri = np.zeros(face_count // 3, np.int64)
    fmt = {1: "<B", 2: "<H", 4: "<i"}[m.vertex_index_size]
    size = m.vertex_index_size
    if size == 1:
        tri = np.frombuffer(data, dtype=np.uint8, count=face_count, offset=r.o).astype(np.int64)
        r.o += face_count
    elif size == 2:
        tri = np.frombuffer(data, dtype="<u2", count=face_count, offset=r.o).astype(np.int64)
        r.o += face_count * 2
    else:
        tri = np.frombuffer(data, dtype="<i4", count=face_count, offset=r.o).astype(np.int64)
        r.o += face_count * 4
    m.triangles = tri.reshape(-1, 3)

    tex_count = r.i32()
    m.textures = [r.text(m.encoding) for _ in range(tex_count)]

    mat_count = r.i32()
    m.materials = []
    for _ in range(mat_count):
        mat = PmxModel()
        mat.name = r.text(m.encoding)
        r.text(m.encoding)
        mat.diffuse = r.vec(4)
        r.vec(3)
        r.f32()
        r.vec(3)
        mat.flags = r.u8()
        r.vec(4)
        r.f32()
        mat.texture = r.idx(m.texture_index_size)
        mat.sphere = r.idx(m.texture_index_size)
        mat.sphere_mode = r.u8()
        toon_flag = r.u8()
        if toon_flag == 1:
            r.u8()
        else:
            r.idx(m.texture_index_size)
        r.text(m.encoding)
        mat.index_count = r.i32()
        m.materials.append(mat)

    m.bones = []
    m.bone_names = []
    if not with_bones:
        return m
    bone_count = r.i32()
    for _bi in range(bone_count):
        b = PmxModel()
        b.name = r.text(m.encoding)
        r.text(m.encoding)
        b.position = np.array(r.vec(3), np.float32)
        b.parent = r.idx(m.bone_index_size)
        r.i32()
        b.flags = r.u16()
        if b.flags & 0x0001:
            r.idx(m.bone_index_size)
        else:
            r.vec(3)
        if b.flags & (0x0100 | 0x0080):
            b.grant_parent = r.idx(m.bone_index_size)
            b.grant_weight = r.f32()
        if b.flags & 0x0200:
            r.vec(3)
        if b.flags & 0x0400:
            r.vec(3)
            r.vec(3)
        if b.flags & 0x1000:
            r.i32()
        if b.flags & 0x0020:
            r.idx(m.bone_index_size)
            r.i32()
            r.f32()
            links = r.i32()
            for _ in range(links):
                r.idx(m.bone_index_size)
                has_limit = r.u8()
                if has_limit:
                    r.vec(3)
                    r.vec(3)
        m.bones.append(b)
        if os.environ.get("PMX_DEBUG"):
            print("bone %d off=%d %s flags=%#x" % (_bi, r.o, b.name, b.flags))
    m.bone_names = [b.name for b in m.bones]
    return m
