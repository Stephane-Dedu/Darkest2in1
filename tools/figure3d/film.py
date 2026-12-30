"""A figure out of its .gltf, seen as in a fight: Shown(gltf).draw(clip, second) is a picture, film(shown, [(clip, times, hold)], out) an .mp4."""
import subprocess
import paths  # noqa: F401
import numpy as np, soft
from PIL import Image, ImageOps
from check import Model
Image.MAX_IMAGE_PIXELS = None
unit = lambda a: a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-9)  # noqa: E731


class Shown(Model):
    def __init__(s, f, page=2048):
        super().__init__(f); d = f.rsplit('/', 1)[0] + '/'; im = s.j['images']
        load = lambda k, m: np.asarray(Image.open(d + im[k]['uri']).convert('RGB').resize((page, page), Image.LANCZOS))  # noqa: E731
        s.base, s.ink = load(0, 0), load(1, 0)
        _, s.spot = np.unique(np.round(s.P, 5), axis=0, return_inverse=True); s.spot = s.spot.reshape(-1)
        s.tex = (s.base / 255.) ** 2.2 * (s.ink / 255.) ** 2.2
        s.tex8 = np.clip(s.tex ** (1 / 2.2) * 255 + .5, 0, 255).astype(np.uint8)

    def draw(s, clip, t, yaw=-55., middle=(0, 1., 0), high=2.4, size=(960, 720), ss=2, line=.0062, back=(74, 66, 58), tone=1.62, ground=True):
        V, N = s.skin(clip, t); total = np.zeros((s.spot.max() + 1, 3)); np.add.at(total, s.spot, N); T = unit(total)[s.spot]
        w, h = size; a = np.radians(yaw); d = np.array([np.sin(a), 0, np.cos(a)]); r = np.array([np.cos(a), 0, -np.sin(a)]); k = h / high * ss; c = np.asarray(middle, float)
        S = lambda p, push=0.: np.column_stack([w * ss / 2 + (p - c) @ r * k, h * ss / 2 - (p[:, 1] - c[1]) * k, 1500 - (p - c) @ d * 100 + push, np.ones(len(p))]).astype(np.float32)  # noqa: E731
        P = S(V); F = s.F; e1, e2 = P[F[:, 1], :2] - P[F[:, 0], :2], P[F[:, 2], :2] - P[F[:, 0], :2]; front = e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0] < 0
        pic = soft.Picture(w * ss, h * ss); pic.draw(P, F[front]); n1 = int(front.sum()); pic.draw(S(V + T * line, .35), F[~front])
        f = pic.face.reshape(-1); there = np.flatnonzero((f >= 0) & (f < n1)); dark = f >= n1
        out = np.zeros((len(f), 3), np.float32); out[:] = np.array(back) / 255.
        if ground:                                                     # what he stands on, and his shadow
            q = np.column_stack([V[:, 0], np.zeros(len(V)), V[:, 2]]); im = np.zeros((h * ss // 8, w * ss // 8), np.float32); p = S(q)[:, :2] / 8
            i = np.clip(p.astype(int), 0, [im.shape[1] - 1, im.shape[0] - 1]); im[i[:, 1], i[:, 0]] = 1
            import cv2
            im = cv2.GaussianBlur(cv2.dilate(im, np.ones((5, 9))), (0, 0), 5); m = cv2.resize(im, (w * ss, h * ss)).reshape(-1); out *= (1 - .55 * np.clip(m, 0, 1))[:, None]
        t_ = F[front][f[there]]; b = pic.bary.reshape(-1, 3)[there][:, :, None]; uv = (s.uv[t_] * b).sum(1); n = unit((N[t_] * b).sum(1))
        col = (soft.sample(s.tex8, uv[:, 0], 1 - uv[:, 1]) / 255.) ** 2.2
        L = lambda v: (v[0] * r + v[1] * np.array([0, 1., 0]) + v[2] * d) / np.linalg.norm(v); step = lambda x, p, q: np.clip((x - p) / (q - p), 0, 1)  # noqa: E731
        key, rim = n @ L((.45, .62, .64)), n @ L((-.85, .25, -.45))
        lit = .38 + (.40 * step(key, -.12, .10) + .50 * step(key, .30, .62))[:, None] * np.array((1., .93, .84)) + (.42 * step(rim, .45, .62))[:, None] * np.array((.55, .62, .75))
        out[there] = (col * lit * tone) ** (1 / 2.2); out[dark] = (.012, .010, .012)
        im = Image.fromarray((out.clip(0, 1) * 255 + .5).astype(np.uint8).reshape(h * ss, w * ss, 3)).resize((w, h), Image.LANCZOS)
        return ImageOps.mirror(im)                                      # enemies look to the left


def film(m, plan, out, fps=30, **k):
    w, h = k.get('size', (960, 720))
    p = subprocess.Popen(['ffmpeg', '-y', '-loglevel', 'error', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', f'{w}x{h}', '-r', str(fps), '-i', '-', '-c:v', 'libx264', '-crf', '17', '-preset', 'slow', '-pix_fmt', 'yuv420p', '-movflags', '+faststart', out], stdin=subprocess.PIPE)
    for name, times, hold in plan:
        long_ = max(x[-1] for _, _, x, _ in m.clips[name])
        for _ in range(times):
            for n in range(int(round(long_ * fps))):
                p.stdin.write(m.draw(name, n / fps, **k).tobytes())
        for _ in range(int(hold * fps)):
            p.stdin.write(m.draw(name, long_, **k).tobytes())
    p.stdin.close(); p.wait()
