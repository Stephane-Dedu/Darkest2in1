"""DD2 leads the picture of every painted place through a colour table (LUT_MainMenu_4K): greys come out blue, orange as rose, teal as
azure. Places made of DD2's own paint are meant for that. A painting of DD1's is not: this tells which colour a page must hold for the
table to make the wanted one of it.

    DD2_TABLE=table.png python grade.py            how near the wanted colours can be come

DD2_TABLE is a picture of what the table makes of 64 x 64 x 64 colours: 8 x 8 squares of 64 x 64, red to the right, green down, blue
from square to square. The pretend game draws it (`lut=<name>`, tools/standin). It is made of DD2's table: it does not belong in Git."""
import os

import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.spatial import cKDTree

SIDE = 64
_known = {}


class Grade:
    def __init__(self, file):
        page = np.asarray(Image.open(file).convert('RGB'), np.float32) / 255
        assert page.shape == (512, 512, 3), 'the table is a picture of 512 x 512'
        self.table = page.reshape(8, SIDE, 8, SIDE, 3).transpose(0, 2, 1, 3, 4).reshape(SIDE, SIDE, SIDE, 3)      # [blue, green, red]
        self.undone = self._undo()

    @staticmethod
    def _led(table, colours):
        """Colours (0..1, any shape) led through a table [blue, green, red]."""
        n = table.shape[0] - 1
        at = np.clip(np.asarray(colours, np.float32), 0, 1).reshape(-1, 3)[:, ::-1].T * n
        return np.stack([ndimage.map_coordinates(table[..., c], at, order=1, mode='nearest') for c in range(3)], 1).reshape(np.shape(colours))

    def after(self, colours):
        """What DD2 shows of them."""
        return self._led(self.table, colours)

    def before(self, colours):
        """What a page must hold for DD2 to show them, as near as the table comes."""
        return self._led(self.undone, colours)

    def page(self, picture):
        """A finished page (bytes, with or without cover), so that DD2 shows it as it is."""
        out = picture.copy()
        for row in range(0, out.shape[0], 256):
            part = out[row:row + 256]
            part[..., :3] = np.clip(self.before(part[..., :3].astype(np.float32) / 255) * 255 + .5, 0, 255).astype(np.uint8)
        return out

    def _undo(self, side=49, near=16):
        fine = np.linspace(0, 1, 100, dtype=np.float32)
        given = np.stack(np.meshgrid(fine, fine, fine, indexing='ij'), -1).reshape(-1, 3)
        tree, steps = cKDTree(self.after(given)), np.linspace(0, 1, side, dtype=np.float32)
        wanted = np.stack(np.meshgrid(steps, steps, steps, indexing='ij'), -1)[..., ::-1].reshape(-1, 3)            # [blue, green, red] -> r, g, b
        far, who = tree.query(wanted, k=near)
        share = np.exp(-(((far - far[:, :1]) / .006) ** 2))[..., None]
        guess = (given[who] * share).sum(1) / share.sum(1)
        for _ in range(6):                                                        # and a few steps nearer from there
            miss, e = wanted - self.after(guess), .012
            slope = np.stack([(self.after(guess + e * axis) - self.after(guess - e * axis)) / (2 * e) for axis in np.eye(3, dtype=np.float32)], 2)
            hold = np.eye(3, dtype=np.float32) * .02
            step = np.linalg.solve(slope.transpose(0, 2, 1) @ slope + hold, (slope.transpose(0, 2, 1) @ miss[..., None]))[..., 0]
            better = np.clip(guess + np.clip(step, -.05, .05), 0, 1)
            nearer = np.linalg.norm(wanted - self.after(better), axis=1) < np.linalg.norm(miss, axis=1)
            guess = np.where(nearer[:, None], better, guess)
        guess = guess.reshape(side, side, side, 3)
        guess[0, 0, 0] = 0
        return np.stack([ndimage.gaussian_filter(guess[..., c], .35, mode='nearest') for c in range(3)], -1).astype(np.float32)


def known():
    """The table named by DD2_TABLE, or None."""
    file = os.environ.get('DD2_TABLE')
    if not file:
        return None
    if file not in _known:
        _known[file] = Grade(file)
    return _known[file]


if __name__ == '__main__':
    table = known()
    for colour in ((0, 0, 0), (12, 12, 12), (33, 35, 33), (62, 53, 41), (90, 70, 40), (128, 128, 128), (200, 80, 40), (40, 60, 50), (20, 90, 100), (60, 180, 190), (120, 30, 30), (110, 100, 60)):
        c = np.array(colour, np.float32) / 255
        page = table.before(c)
        print(colour, 'plain', (table.after(c) * 255).round().astype(int), 'page', (page * 255).round().astype(int), 'shown', (table.after(page) * 255).round().astype(int))
