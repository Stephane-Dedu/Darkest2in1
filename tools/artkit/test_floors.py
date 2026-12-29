"""Synthetic BC7 page checks. No extracted game art required."""
import struct
import unittest
import zlib

import numpy as np

import floors
from place import picture


class FloorTests(unittest.TestCase):
    def test_rectangular_pages_keep_orientation_and_pad_each_mip_to_full_blocks(self):
        for w, h, levels in [(4, 4, 3), (12, 20, 4), (4096, 32, 4)]:
            with self.subTest(width=w, height=h):
                page = np.empty((h, w, 4), np.uint8)
                page[:h // 2] = [255, 0, 0, 255]
                page[h // 2:] = [0, 0, 255, 255]
                data = floors.picture(page)
                size = sum(16 * ((max(1, w >> k) + 3) // 4) * ((max(1, h >> k) + 3) // 4)
                           for k in range(levels))
                self.assertEqual(struct.unpack_from('<4s6i', data), (b'DD3T', 1, w, h, levels, 1, size))
                self.assertEqual(len(zlib.decompress(data[28:], -15)), size)
                decoded = picture(data)
                self.assertEqual(decoded.shape, page.shape)
                self.assertGreater(decoded[0, 0, 0], 240)
                self.assertGreater(decoded[-1, 0, 2], 240)

    def test_invalid_page_is_rejected_before_compression(self):
        for bad in (np.zeros((4, 4, 3), np.uint8), np.zeros((4, 4, 4), float),
                    np.zeros((4, 7, 4), np.uint8), np.zeros((4, 4100, 4), np.uint8)):
            with self.assertRaises(ValueError):
                floors.picture(bad)


if __name__ == '__main__':
    unittest.main()
