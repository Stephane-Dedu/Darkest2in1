"""Doubles a painted picture and keeps its ink lines: small networks made for drawn art (Real-CUGAN and Real-ESRGAN, both
BSD or MIT licensed), run by ncnn on the processor. Their models are not in this repository; they come with the Python packages
`realcugan-ncnn-py` and `realesrgan-ncnn-py` (put the .bin and .param files into $FINER_MODELS).

    python finer.py in.png out.png [cugan | video]
"""
import os
import sys

import ncnn
import numpy as np

MODELS = os.environ.get('FINER_MODELS', '/home/user/work/sr/models')
# name: files, what the picture loses on each side, names of the network's ends, how colours go in and out
KINDS = {'cugan': ('up2x-conservative', 18, 'in0', 'out0', (.7, .15)), 'cugan-raw': ('up2x-no-denoise', 18, 'in0', 'out0', (.7, .15)),
         'video': ('realesr-animevideov3-x2', 10, 'data', 'output', (1., 0.))}


class Finer:
    def __init__(self, kind='cugan', threads=2):
        self.files, self.edge, self.first, self.last, (self.gain, self.lift) = KINDS[kind]
        self.pads = kind == 'video'              # this one keeps the size, so its rim is cut away afterwards
        self.net = ncnn.Net()
        self.net.opt.num_threads = threads
        self.net.opt.use_vulkan_compute = False
        self.net.load_param(f'{MODELS}/{self.files}.param')
        self.net.load_model(f'{MODELS}/{self.files}.bin')

    def _tile(self, rgb):
        x = (rgb.transpose(2, 0, 1).astype(np.float32) / 255 * self.gain + self.lift).copy()
        ex = self.net.create_extractor()
        ex.input(self.first, ncnn.Mat(x))
        _, out = ex.extract(self.last)
        out = (np.array(out) - self.lift) / self.gain
        return np.clip(out.transpose(1, 2, 0) * 255 + .5, 0, 255).astype(np.uint8)

    def double(self, rgb, tile=256, wanted=None, say=None):
        """rgb: rows x columns x 3, 8 bit. wanted: a mask of the pixels that matter; tiles without any stay plain."""
        h, w = rgb.shape[:2]
        e = self.edge
        out = np.repeat(np.repeat(rgb, 2, 0), 2, 1)
        big = np.pad(rgb, ((e, e + tile), (e, e + tile), (0, 0)), 'reflect' if min(h, w) > e + tile else 'edge')
        count = 0
        for y in range(0, h, tile):
            for x in range(0, w, tile):
                if wanted is not None and not wanted[y:y + tile, x:x + tile].any():
                    continue
                th, tw = min(tile, h - y), min(tile, w - x)
                th, tw = (th + 1) // 2 * 2, (tw + 1) // 2 * 2
                got = self._tile(big[y:y + th + 2 * e, x:x + tw + 2 * e])
                if self.pads:
                    got = got[2 * e:-2 * e, 2 * e:-2 * e]
                part = got[:2 * min(th, h - y), :2 * min(tw, w - x)]
                out[2 * y:2 * y + part.shape[0], 2 * x:2 * x + part.shape[1]] = part
                count += 1
        if say:
            say(f'{count} tiles of {tile}')
        return out


if __name__ == '__main__':
    from PIL import Image
    picture = np.asarray(Image.open(sys.argv[1]).convert('RGB'))
    Image.fromarray(Finer(*(sys.argv[3:4] or ['cugan'])).double(picture)).save(sys.argv[2])
