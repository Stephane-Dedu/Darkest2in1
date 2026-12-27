"""Synthetic checks for wall_audit.py. No packs or game data needed."""
import unittest
from types import SimpleNamespace

import numpy as np

import wall_audit as audit


class WallAuditTests(unittest.TestCase):
    def setUp(self):
        self.uv = np.array([[0., 0.], [1., 0.], [0., 1.], [1., 1.]])
        self.part = SimpleNamespace(points=np.column_stack([self.uv, np.ones(4)]),
                                    faces=np.array([[0, 1, 2], [1, 3, 2]]), uv=self.uv)
        self.projection = np.column_stack([self.uv * 8, np.full(4, 2.), np.full(4, .5)])
        self.seen = audit.soft.Picture(10, 10)

    def measure(self, size):
        first = self.seen.draw(self.projection, self.part.faces)
        return audit.measure(self.seen, first, self.part, self.projection, size)

    def test_depth_precedes_density_and_background_is_ignored(self):
        near = self.projection.copy()
        near[:, 0] *= .5
        near[:, 2:] = 1.
        self.seen.draw(near, self.part.faces)
        result = self.measure((2, 8))
        self.assertEqual(result['wall_px'], 32)
        self.assertEqual(result['median'], 4)
        self.assertEqual(result['over_2px'], 32)
        self.assertEqual(result['deficit'], 24)

    def test_full_resolution_and_floor(self):
        self.assertEqual(self.measure((8, 8))['deficit'], 0)
        self.part.points = self.part.points[:, [0, 2, 1]]
        self.seen = audit.soft.Picture(10, 10)
        self.assertIsNone(self.measure((4, 4)))

    def test_collapsed_uv_is_reported_without_division(self):
        self.part.uv = np.zeros_like(self.uv)
        result = self.measure((4, 4))
        self.assertEqual(result['collapsed_uv_px'], 64)
        self.assertEqual(result['median'], '')
        self.assertEqual(result['deficit'], 0)

    def test_perspective_matches_finite_differences(self):
        # A sloping wall, with a rotated and skewed UV chart.
        axes = np.array([[2., 4.], [-3., .5], [.15, .07]])
        origin = np.array([4., 3., 1.])
        texels = np.array([[0., 0.], [4., 1.], [2., 5.]])

        def screen(uv):
            point = origin + axes @ uv
            return point[:2] / point[2]

        vertices = np.array([[*screen(t), (origin + axes @ t)[2]] for t in texels])
        du, dv, valid = audit.gradients(vertices[None], texels[None])
        self.assertTrue(valid[0])
        for t in (np.array([.5, .5]), np.array([2., 3.])):
            steps = 1e-5 * np.eye(2)
            jacobian = np.array([(screen(t + d) - screen(t - d)) / 2e-5 for d in steps])
            actual = audit.stretch(du, dv, *screen(t), (origin + axes @ t)[2])
            self.assertAlmostEqual(actual[0], np.linalg.norm(jacobian, ord=2))


if __name__ == '__main__':
    unittest.main()
