import kitlib


def decode_bc7(data, width, height):
    """As the real one: blue, green, red, cover."""
    return kitlib.decode(data, width, height, 7)[..., [2, 1, 0, 3]].tobytes()
