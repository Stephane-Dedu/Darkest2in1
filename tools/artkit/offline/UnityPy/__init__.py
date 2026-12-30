"""The little of UnityPy that the art kit asks for, for a machine where the real one cannot be installed: reads the bundles of
Unity 2022 (LZ4 or bare), their type trees, meshes and pictures."""
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from .files import Bundle, Environment  # noqa: E402


class config:
    FALLBACK_UNITY_VERSION = None


def load(*files):
    env = Environment()
    for f in files:
        env.load_file(f)
    return env
