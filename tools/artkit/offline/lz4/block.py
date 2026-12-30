import kitlib


def decompress(data, uncompressed_size):
    return kitlib.lz4(data, uncompressed_size)
