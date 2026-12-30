import kitlib


def compress_bc7(data, width, height):
    return kitlib.encode_bc7(data, width, height)
