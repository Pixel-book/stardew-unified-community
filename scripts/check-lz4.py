"""A native round trip through the three entry points used by the game."""
from ctypes import CDLL, c_int, c_void_p, create_string_buffer
from pathlib import Path
import sys

lib=CDLL(str(Path(sys.argv[1]).resolve()))
def entry(label,*args):
    fn=getattr(lib,"Java_org_lwjgl_util_lz4_LZ4_"+label)
    fn.argtypes=[c_void_p,c_void_p,*args]
    fn.restype=c_int
    return fn
bound=entry("LZ4_1compressBound",c_int)
compress=entry("nLZ4_1compress_1default",c_void_p,c_void_p,c_int,c_int)
expand=entry("nLZ4_1decompress_1safe",c_void_p,c_void_p,c_int,c_int)
data=b"orchard"+bytes(range(256))*347
packed=create_string_buffer(bound(None,None,len(data)))
raw=create_string_buffer(len(data))
n=compress(None,None,data,packed,len(data),len(packed))
assert 0<n<len(data)
assert expand(None,None,packed,raw,n,len(data))==len(data) and raw.raw==data
assert expand(None,None,packed,raw,n,10)<0
print("LZ4: round trip and capacity guard passed")
