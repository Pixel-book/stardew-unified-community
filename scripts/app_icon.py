"""Turn the original two-leaf pixel mark into a macOS icon set or Windows .ico (no game assets)."""
from pathlib import Path
import struct
import sys
import zlib

TILE = (
    '................',
    '...dddddddddd...',
    '..dssssssssssd..',
    '.dsssssdddssssd.',
    '.dssssdhlldsssd.',
    '.dsdddslgdssssd.',
    '.sdhlldgdsssssd.',
    '.dsdggdgdsssssd.',
    '.dssdddgddssssd.',
    '.dssdmwwmmdsssd.',
    '.dsdmhmmooedssd.',
    '.dsdmooeeeedssd.',
    '.dssdmeeeedsssd.',
    '..dssdddddsssd..',
    '...dddddddddd...',
    '................',
)
PALETTE = dict(zip('.dshlgmweo', (bytes(4),*[bytes.fromhex(c+'ff') for c in
    ('19353c','4c99a3','f8ef9a','a5d64a','4d8528','ffcb55','fff0b6','b84a27','ee8f25')])))

def chunk(tag, data):
    return struct.pack('!I',len(data))+tag+data+struct.pack('!I',zlib.crc32(tag+data))
def raster(n):
    body=b''.join((b'\0'+b''.join(PALETTE[c]*(n//16) for c in line))*(n//16) for line in TILE)
    return b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('!IIBBBBB',n,n,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(body,9))+chunk(b'IEND',b'')
if __name__=='__main__':
    output=Path(sys.argv[1])
    if output.suffix=='.ico':
        data=raster(256)
        output.write_bytes(struct.pack('<HHHBBBBHHII',0,1,1,0,0,0,0,1,32,len(data),22)+data)
    else:
        output.mkdir(exist_ok=True,parents=True)
        for size in (16,32,128,256,512):
            for scale,suffix in ((1,''),(2,'@2x')):
                (output/f'icon_{size}x{size}{suffix}.png').write_bytes(raster(size*scale))
