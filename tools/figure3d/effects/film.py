"""An Effekseer effect as a strip of pictures: python film.py <effect.efk> <out.png> [frames] [step in 1/60 s] [columns]
Effekseer's own runtime (WebGL, MIT) draws it in a browser without a window; every picture keeps its transparency."""
import base64, functools, http.server, io, os, sys, threading
import numpy as np
from PIL import Image
from playwright.sync_api import sync_playwright
HERE = os.path.dirname(os.path.abspath(__file__))


def film(effect, frames=16, step=2., eye=(0, 3, 20), at=(0, 0, 0), high=12.):
    handler = functools.partial(http.server.SimpleHTTPRequestHandler, directory=HERE)
    handler.log_message = lambda *a: None
    http.server.SimpleHTTPRequestHandler.log_message = lambda *a: None
    server = http.server.ThreadingHTTPServer(('127.0.0.1', 0), handler)
    threading.Thread(target=server.serve_forever, daemon=True).start()
    with sync_playwright() as p:
        b = p.chromium.launch(args=['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'])
        page = b.new_page()
        page.on('console', lambda m: print('page:', m.text))
        page.goto(f'http://127.0.0.1:{server.server_port}/film.html')
        got = page.evaluate('a => film(...a)', [os.path.relpath(effect, HERE), frames, step, list(eye), list(at), high])
        b.close()
    server.shutdown()
    seen = [np.asarray(Image.open(io.BytesIO(base64.b64decode(g.split(',')[1]))).convert('RGB')).astype(np.float32) / 255 for g in got]
    return [cut_out(black, white) for black, white in zip(seen[::2], seen[1::2])]


def cut_out(black, white):
    """Colour and transparency of what was drawn once on black and once on white."""
    alpha = np.clip(1 - (white - black).min(-1), 0, 1)
    rgb = np.where(alpha[..., None] > 1 / 255, black / np.maximum(alpha, 1 / 255)[..., None], 0)
    return Image.fromarray((np.clip(np.dstack([rgb, alpha]), 0, 1) * 255 + .5).astype(np.uint8), 'RGBA')


def strip(pictures, columns=8, back=None):
    w, h = pictures[0].size
    rows = (len(pictures) + columns - 1) // columns
    out = Image.new('RGBA', (w * columns, h * rows), back or (0, 0, 0, 0))
    for k, p in enumerate(pictures):
        out.alpha_composite(p, (k % columns * w, k // columns * h))
    return out


if __name__ == '__main__':
    n, step, columns = int((sys.argv[3:4] or [16])[0]), float((sys.argv[4:5] or [2])[0]), int((sys.argv[5:6] or [8])[0])
    strip(film(sys.argv[1], n, step), columns).save(sys.argv[2])
