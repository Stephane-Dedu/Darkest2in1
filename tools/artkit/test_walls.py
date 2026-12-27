"""Synthetic wall and BC7 checks. No city bundles or private files required."""
import unittest
from pathlib import Path
from tempfile import TemporaryDirectory
from types import SimpleNamespace

import etcpak
import numpy as np
import texture2ddecoder

import pack
import walls


class WallTests(unittest.TestCase):
    def test_loose_candidate_overrides_only_its_own_page(self):
        with TemporaryDirectory() as folder:
            root = Path(folder)
            source, loose = root / 'source', root / 'loose'
            source.mkdir()
            loose.mkdir()
            (source / 'a').write_bytes(b'a' * 70)
            (source / 'b').write_bytes(b'b' * 40)
            pack.write(source, root / 'test', volume=80)
            (loose / 'a').write_bytes(b'changed')
            volumes = pack.Pack(root / 'test')
            candidate = pack.Pack(root / 'test', loose)
            self.assertEqual(volumes.read('a'), b'a' * 70)
            self.assertEqual(candidate.read('a'), b'changed')
            self.assertEqual(candidate.read('b'), b'b' * 40)
            (root / 'test.001').write_bytes(b'')
            with self.assertRaises(EOFError):
                volumes.read('a')

    def test_gate_shade_keeps_lower_wall_and_meets_the_overhang(self):
        y = np.linspace(0, 10, 1001)
        response = walls.gate_light(y)
        np.testing.assert_array_equal(response[y <= 3.4], 1)
        np.testing.assert_array_equal(response[y >= 4.86], 0)
        self.assertTrue((np.diff(response) <= 0).all())
        self.assertLess(walls.gate_light(4.55) * 255, 2.)

    def test_new_strokes_respect_different_drawings_and_flat_light(self):
        # The same stroke is lighter on one edition and missing entirely on the other.
        gains = walls.ink_gain(np.array([90., 90., 90., 0.]),
                              np.array([45., 100., 110., 130.]), np.full(4, 100.))
        self.assertLess(gains[0], 1.)
        self.assertGreater(gains[2], 1.)
        np.testing.assert_array_equal(gains[[1, 3]], 1.)

    def test_clipped_corner_inherits_prefab_uv_and_bad_face_is_rejected(self):
        native = np.array([[[0., 0., 1.], [1., 0., 1.], [0., 1., 1.]]])
        uv = np.array([[[1., 0.], [1., 1.], [0., 0.]]])
        clipped = np.repeat(native, 2, axis=0) * 1.22 + [5, 6, 7]
        clipped[1, 0] = clipped[1].mean(0)
        at = walls.source_uv(clipped, native, uv, 1.22)
        np.testing.assert_allclose(at[1, 0], [2/3, 1/3])
        clipped[1, 0, 0] += 4
        with self.assertRaises(ValueError):
            walls.source_uv(clipped, native, uv, 1.22)

    def test_only_the_wall_changes_and_file_rows_start_at_bottom(self):
        # Synthetic 16x8 atlas with one wall and an unrelated adjoining part.
        uv = np.array([[0, 0], [.5, 0], [0, 1], [.5, 1], [1, 0], [1, 1]], float)
        part = SimpleNamespace(uv=uv, points=np.column_stack([uv[:, 0], 7 - 7*uv[:, 1]]),
                               faces=np.array([[0, 1, 2], [1, 3, 2], [1, 4, 3], [3, 4, 5]]))
        rgba = bytes([160, 90, 40, 255]) * 128
        blocks = np.frombuffer(etcpak.compress_bc7(rgba, 16, 8), np.uint8).reshape(2, 4, 16).copy()
        before = blocks.copy()
        walls.relight(blocks, part, [0, 1], None, None, True, 1)
        np.testing.assert_array_equal(blocks[:, 2:], before[:, 2:])
        np.testing.assert_array_equal(blocks[0], before[0])
        colour = texture2ddecoder.decode_bc7(blocks.tobytes(), 16, 8)
        out = np.frombuffer(colour, np.uint8).reshape(8, 16, 4)
        self.assertLess(out[-1, 0, :3].max(), 3)
        self.assertTrue(out[0, 0, 2] > out[0, 0, 1] > out[0, 0, 0])

    def test_partially_shared_compression_blocks_are_untouched(self):
        uv = np.array([[0., 0.], [1., 0.], [0., 1.], [1., 1.]])
        part = SimpleNamespace(uv=uv, faces=np.array([[0, 1, 2], [1, 3, 2]]))
        _, _, mask = walls.footprint(part, [0], 8, 8)
        np.testing.assert_array_equal(mask, [[True, False], [False, False]])


if __name__ == '__main__':
    unittest.main()
