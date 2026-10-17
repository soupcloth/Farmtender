import zlib, struct
def read(path):
    d = open(path, 'rb').read(); i = 8; idat = b''; plte = None; trns = None
    while i < len(d):
        n = struct.unpack('>I', d[i:i+4])[0]; t = d[i+4:i+8]; c = d[i+8:i+8+n]; i += 12 + n
        if t == b'IHDR': w, h, bd, ct = struct.unpack('>IIBB', c[:10]); il = c[12]
        elif t == b'PLTE': plte = [tuple(c[k:k+3]) for k in range(0, len(c), 3)]
        elif t == b'tRNS': trns = c
        elif t == b'IDAT': idat += c
    assert bd == 8 and il == 0, (bd, il)
    ch = {2: 3, 6: 4, 3: 1, 0: 1, 4: 2}[ct]; raw = zlib.decompress(idat); stride = w * ch
    rows = []; prev = bytearray(stride); p = 0
    for y in range(h):
        f = raw[p]; line = bytearray(raw[p+1:p+1+stride]); p += 1 + stride
        for x in range(stride):
            a = line[x-ch] if x >= ch else 0; b = prev[x]; c = prev[x-ch] if x >= ch else 0
            if f == 1: line[x] = (line[x] + a) & 255
            elif f == 2: line[x] = (line[x] + b) & 255
            elif f == 3: line[x] = (line[x] + (a + b) // 2) & 255
            elif f == 4:
                pa, pb, pc = abs(b - c), abs(a - c), abs(a + b - 2 * c)
                line[x] = (line[x] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
        rows.append(line); prev = line
    px = []
    for line in rows:
        row = []
        for x in range(w):
            if ct == 6: row.append(tuple(line[x*4:x*4+4]))
            elif ct == 2: row.append(tuple(line[x*3:x*3+3]) + (255,))
            elif ct == 3: k = line[x]; row.append(plte[k] + ((trns[k] if trns and k < len(trns) else 255),))
            elif ct == 0: row.append((line[x],) * 3 + (255,))
            else: row.append((line[x*2],) * 3 + (line[x*2+1],))
        px.append(row)
    return w, h, px
def write(path, w, h, px):
    raw = b''.join(b'\x00' + bytes(sum((list(p) for p in row), [])) for row in px)
    def chunk(t, d): return struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d) & 0xffffffff)
    open(path, 'wb').write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 6, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))
def scale(px, s, bg=(255, 0, 255)):
    out = []
    for row in px:
        r = []
        for p in row:
            q = p if p[3] > 0 else bg + (255,)
            r += [q] * s
        out += [r] * s
    return out
