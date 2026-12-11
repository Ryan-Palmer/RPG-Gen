# Preview of a grog3d mesh: four orthographic views, shaded by normal (or coloured, for a textured GLB) (spike #127).
# In the container: python render_ply.py <mesh.ply or textured .glb> <out.png>
import sys, numpy as np, trimesh
from PIL import Image
mesh = trimesh.load(sys.argv[1], process=False, force="mesh")
# A textured GLB: sample the texture at each vertex's UV, and draw in colour instead of normal shading.
colour = mesh.visual.to_color().vertex_colors[:, :3] if mesh.visual.kind == "texture" else None
v = np.asarray(mesh.vertices, dtype=np.float64)
print("verts", len(v), "bounds", mesh.bounds.round(2).tolist(), "colour", mesh.visual.kind)
n = np.asarray(mesh.vertex_normals)
v = v - v.mean(0)
v[:, 1] *= -1  # OpenCV camera frame: y points down
v[:, 2] *= -1  # and z points away from the camera; flip both to keep the handedness
def rot(yaw, pitch):
    a, b = np.radians(yaw), np.radians(pitch)
    ry = np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]])
    rx = np.array([[1, 0, 0], [0, np.cos(b), -np.sin(b)], [0, np.sin(b), np.cos(b)]])
    return rx @ ry
size = 520; panels = []
for yaw, pitch in [(0, 0), (35, -10), (0, -60), (90, 0)]:
    p = v @ rot(yaw, pitch).T
    s = (size * 0.9) / max(np.ptp(p[:, 0]), np.ptp(p[:, 1]))
    x = (p[:, 0] * s + size / 2).astype(int); y = (size / 2 - p[:, 1] * s).astype(int)
    ok = (x >= 0) & (x < size) & (y >= 0) & (y < size)
    shade = np.abs((n @ rot(yaw, pitch).T) @ np.array([0.3, 0.5, 0.81]))
    col = colour if colour is not None else (40 + 200 * shade)[:, None].repeat(3, 1).astype(np.uint8)
    order = np.argsort(p[ok, 2])  # far (more negative z) first, so nearer points overwrite them
    img = np.full((size, size, 3), 30, np.uint8)
    img[y[ok][order], x[ok][order]] = col[ok][order]
    panels.append(img)
Image.fromarray(np.concatenate(panels, 1)).save(sys.argv[2])
