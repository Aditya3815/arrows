"""Software port of Board3DView (rest pose) + Cable/Matte/Shadow shaders, orthographic top-down, linear colour space.
Only for judging the look without Unity. Constants mirror the C# (see CFG)."""
import json, math, sys
import numpy as np, cv2

CFG = dict(old_collar=('#7d838b',0.30,0.18,18.0), old_cone=('#a1a7af',0.34,0.30,30.0), RingStep=0.125, Radial=8, DomeRings=3, TipRatio=0.2, CollarCells=0.12, ShadowOfR=0.65, CornerSlack=0.05, HeadFlatten=0.42,
           ArcSegments=6, GridPx=646.0, PlatePx=700.0, MaxCablePx=24.0, CableOfCell=0.52, HeadLenOverD=1.4, HeadWidthOverD=1.2, HeadLenK=4.0, OutlinePx=1.6, GroovePx=0.8, GrooveAt=0.55, GrooveDepth=0.9, HeadWidthOverLen=0.82, HeadWidthMinOverD=1.2,
           body_spec=0.22, body_pow=44.0, body_amb=0.40,
           metal=dict(lo=(0.55,0.58,0.63), hi=(0.90,0.92,0.95), outline=(0.27,0.30,0.35), e0=0.12, e1=0.45, spec=0.22, power=22.0, mode=1))
S = 3  # supersample

def s2l(c):
    c = np.asarray(c, float)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
def l2s(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055)
def hexc(h):
    h = h.lstrip('#'); return np.array([int(h[i:i+2], 16) / 255 for i in (0, 2, 4)])

LIGHT = np.array([-0.45, 0.82, 0.40]); LIGHT /= np.linalg.norm(LIGHT)
LCOL = s2l([1.0, 0.96, 0.90])
V = np.array([0, 1, 0.0])

class Centerline:
    def __init__(self, trace, r, cfg):
        r = min(max(r, 0.08), 0.49); self.x = []; self.z = []; self.s = []; self.sidx = [0.0] * len(trace)
        n = len(trace)
        def add(x, z):
            if not self.x: self.s.append(0.0)
            else: self.s.append(self.s[-1] + math.hypot(x - self.x[-1], z - self.z[-1]))
            self.x.append(x); self.z.append(z)
        add(trace[0][0], -trace[0][1]); self.sidx[0] = 0.0
        sg = lambda v: (v > 0) - (v < 0)
        for i in range(1, n - 1):
            px, pz = trace[i][0], -trace[i][1]
            dx0, dz0 = sg(trace[i][0] - trace[i-1][0]), -sg(trace[i][1] - trace[i-1][1])
            dx1, dz1 = sg(trace[i+1][0] - trace[i][0]), -sg(trace[i+1][1] - trace[i][1])
            if dx0 == dx1 and dz0 == dz1:
                add(px, pz); self.sidx[i] = self.s[-1]; continue
            ccx, ccz = px - dx0 * r + dx1 * r, pz - dz0 * r + dz1 * r
            AS = cfg['ArcSegments']; mid = -1
            for k in range(AS + 1):
                t = k / AS * math.pi / 2
                add(ccx - dx1 * r * math.cos(t) + dx0 * r * math.sin(t), ccz - dz1 * r * math.cos(t) + dz0 * r * math.sin(t))
                if k == AS // 2: mid = len(self.x) - 1
            self.sidx[i] = self.s[mid]
        add(trace[n-1][0], -trace[n-1][1]); self.sidx[n-1] = self.s[-1]
        self.x = np.array(self.x); self.z = np.array(self.z); self.s = np.array(self.s)
    def sofindex(self, u):
        last = len(self.sidx) - 1
        if u <= 0: return self.sidx[0]
        if u >= last: return self.sidx[last]
        i = int(u); return self.sidx[i] + (self.sidx[i+1] - self.sidx[i]) * (u - i)
    def sample(self, s):
        if s <= 0: return self.x[0], self.z[0]
        if s >= self.s[-1]: return self.x[-1], self.z[-1]
        hi = int(np.searchsorted(self.s, s, side='right')); lo = hi - 1
        seg = self.s[hi] - self.s[lo]; f = 0 if seg <= 1e-6 else (s - self.s[lo]) / seg
        return self.x[lo] + (self.x[hi] - self.x[lo]) * f, self.z[lo] + (self.z[hi] - self.z[lo]) * f
    def tangent(self, s):
        e = 0.04; ax, az = self.sample(s - e); bx, bz = self.sample(s + e)
        dx, dz = bx - ax, bz - az; l = math.hypot(dx, dz)
        return (1.0, 0.0) if l < 1e-6 else (dx / l, dz / l)

DIRS = {'R': (1, 0), 'L': (-1, 0), 'U': (0, -1), 'D': (0, 1)}

def level_geo(W, H, cfg):
    cell = cfg['GridPx'] / max(W, H)
    d = min(cfg['CableOfCell'] * cell, cfg['MaxCablePx'])
    r = 0.5 * d / cell
    hl = cfg['HeadLenK'] * math.sqrt(cell)
    hw = max(cfg['HeadWidthOverLen'] * hl, cfg['HeadWidthMinOverD'] * d)
    return cell, r, hl / cell, 0.5 * hw / cell

def ring(verts, norms, x, y, z, tx, tz, radius, nr, na, vs=1.0):
    out = []
    for j in range(8):
        a = j * math.pi * 2 / 8; cs, sn = math.cos(a), math.sin(a)
        dx, dy, dz = cs * tz, sn, -cs * tx
        p = (x + radius * dx, y + radius * dy * vs, z + radius * dz)
        nx, ny, nz = dx * nr + tx * na, dy * nr / vs, dz * nr + tz * na
        inv = 1 / max(1e-6, math.sqrt(nx*nx + ny*ny + nz*nz))
        out.append((p, (nx*inv, ny*inv, nz*inv)))
    return out

def build_cable(level, arrow, cfg):
    W, H = level['W'], level['H']
    cell, R, headLen, headHalf = level_geo(W, H, cfg)
    cells = arrow['cells']; n = len(cells)
    trace = [tuple(c) for c in cells]
    cl = Centerline(trace, R + cfg['CornerSlack'], cfg)
    collarRatio = headHalf / R; collarLen = cfg['CollarFrac'] * headLen if cfg.get('CollarFrac') else min(cfg['CollarCells'], R); coneLen = headLen - collarLen
    rb = max(2, math.ceil((n - 1) / cfg['RingStep']) + 1)
    step = (n - 1) / (rb - 1)
    P = []
    for k in range(rb):
        s = cl.sofindex(k * step); cx, cz = cl.sample(s); tx, tz = cl.tangent(s); P.append((cx, cz, tx, tz))
    y = R; rings = []  # list of (name, ring)
    for d, psi in enumerate([90, 62, 32]):
        psi = math.radians(psi); cp, sp = math.cos(psi), math.sin(psi); tx, tz = P[0][2], P[0][3]
        rings.append(('body', ring(None, None, P[0][0] - tx * R * sp, y, P[0][1] - tz * R * sp, tx, tz, R * cp, cp, -sp)))
    for (cx, cz, tx, tz) in P: rings.append(('body', ring(None, None, cx, y, cz, tx, tz, R, 1, 0)))
    hx, hz, htx, htz = P[-1]
    fl = cfg['HeadFlatten']; SR = cfg.get('StepRatio', 1.0)
    cbase = collarRatio * SR
    nrC, naC = coneLen, (cbase - cfg['TipRatio']) * R; nl = math.hypot(nrC, naC); nrC /= nl; naC /= nl
    xe, ze = hx + htx * collarLen, hz + htz * collarLen
    fx, fz = hx + htx * (collarLen + coneLen), hz + htz * (collarLen + coneLen)
    cr = R * collarRatio; gw = cfg['GroovePx'] / cell; gx_ = collarLen * cfg['GrooveAt']
    def at(a): return hx + htx * a, hz + htz * a
    def rg(a, rad, nr, na): x_, z_ = at(a); return ring(None, None, x_, y, z_, htx, htz, rad, nr, na, fl)
    gd = cfg['GrooveDepth']
    tip = [rg(0, R, 0, -1), rg(0, cr, 0, -1), rg(0, cr, 1, 0),
           rg(gx_ - gw, cr, 1, 0), rg(gx_, cr * gd, 0.15, 0.99), rg(gx_, cr * gd, 0.15, -0.99), rg(gx_ + gw, cr, 1, 0),
           rg(collarLen, cr, 1, 0), rg(collarLen, cr, 0, 1),
           rg(collarLen, R * cbase, 0, 1), rg(collarLen, R * cbase, nrC, naC),
           rg(collarLen + coneLen, R * cfg['TipRatio'], nrC, naC), rg(collarLen + coneLen, R * cfg['TipRatio'], 0, 1)]
    tris = []
    def strip(ra, rb_, mat):
        for j in range(8):
            a_, b_, c_, d_ = ra[j], ra[(j+1) % 8], rb_[j], rb_[(j+1) % 8]
            tris.append((a_, b_, c_, mat)); tris.append((b_, d_, c_, mat))
    for i in range(len(rings) - 1): strip(rings[i][1], rings[i+1][1], 'rubber')
    strip(tip[0], tip[1], 'metal')
    for i in (2, 3, 4, 5, 6): strip(tip[i], tip[i+1], 'metal')
    strip(tip[8], tip[9], 'metal'); strip(tip[10], tip[11], 'cone')
    centre = ((fx, y, fz), (htx, 0, htz))
    for j in range(8): tris.append((tip[12][j], tip[12][(j+1) % 8], centre, 'cone'))
    o = cfg['OutlinePx'] / cell; ov = cfg.get('OutlineFlat', 0.15)
    def oring(x, z, rad, nr, na): return ring(None, None, x, y, z, htx, htz, rad, nr, na, ov)
    ox0, oz0 = hx - htx * o, hz - htz * o
    ox1, oz1 = fx + htx * o * 1.3, fz + htz * o * 1.3
    orr = [oring(ox0, oz0, R * collarRatio + o, 0, -1), oring(ox0, oz0, R * collarRatio + o, 1, 0),
           oring(xe, ze, R * collarRatio + o, 1, 0), oring(xe, ze, R * cbase + o, 1, 0),
           oring(ox1, oz1, R * cfg['TipRatio'] + o, 1, 0), oring(ox1, oz1, R * cfg['TipRatio'] + o, 0, 1)]
    for i in range(len(orr) - 1): strip(orr[i], orr[i+1], 'outline')
    for j in range(8): tris.append((orr[-1][j], orr[-1][(j+1) % 8], ((ox1, y, oz1), (htx, 0, htz)), 'outline'))
    # shadow ribbon stations
    so = cfg['ShadowOfR'] * R; st = []
    def station(x, z, tx, tz, half): sx, sz = tz * half, -tx * half; st.append(((x + sx + so, z + sz - so), (x - sx + so, z - sz - so)))
    station(P[0][0] - P[0][2] * R * 0.85, P[0][1] - P[0][3] * R * 0.85, P[0][2], P[0][3], R * 0.45)
    for (cx, cz, tx, tz) in P: station(cx, cz, tx, tz, R * 0.98)
    station(hx, hz, htx, htz, R * collarRatio); station(hx + htx * collarLen, hz + htz * collarLen, htx, htz, R * collarRatio); station(fx, fz, htx, htz, R * 0.30)
    # groove
    gr = []; half = 1.25 * R; s0, s1 = cl.sofindex(0), cl.sofindex(n - 1); m = max(2, math.ceil((s1 - s0) / 0.08) + 1)
    for i in range(m + 1):
        sp_ = s0 + (s1 - s0) * i / m; x, z = cl.sample(sp_); tx, tz = cl.tangent(sp_); sx, sz = tz * half, -tx * half
        gr.append(((x + sx, z + sz), (x - sx, z - sz)))
    vert = abs(htz) > 0.5
    hz_mid, hz_half = ((hz + fz) / 2, abs(fz - hz) / 2) if vert else (hz, R * collarRatio)
    return dict(tris=tris, shadow=st, groove=gr, R=R, hz_mid=hz_mid, hz_half=hz_half)

def render(level, colours, cfg=CFG, cell_override=None):
    W, H = level['W'], level['H']; cell, R, _, _ = level_geo(W, H, cfg)
    SZ = int(cfg['PlatePx']); N = SZ * S
    cx0, cz0 = (W - 1) / 2, -(H - 1) / 2
    def scr(wx, wz): return ((wx - cx0) * cell + SZ / 2) * S, (-(wz - cz0) * cell + SZ / 2) * S
    img = np.zeros((N, N, 3)); img[:] = s2l(hexc('#222830'))
    # peg dots on empty cells
    occ = set(tuple(c) for a in level['arrows'] for c in a['cells'])
    for y in range(H):
        for x in range(W):
            if (x, y) in occ: continue
            px, py = scr(x, -y); cv2.circle(img, (int(px), int(py)), int(2.0 * S), tuple(float(v) for v in s2l(hexc('#14181c'))), -1, cv2.LINE_AA)
    cables = [build_cable(level, a, cfg) for a in level['arrows']]
    # grooves then shadows (alpha .55 black)
    for c in (cables if cfg.get('groove', True) else []):
        poly = []
        for i in range(len(c['groove']) - 1):
            q = [c['groove'][i][0], c['groove'][i+1][0], c['groove'][i+1][1], c['groove'][i][1]]
            cv2.fillConvexPoly(img, np.array([scr(*p) for p in q], np.int32), tuple(float(v) for v in s2l(hexc('#1d2329'))))
    sh = np.zeros((N, N), np.uint8)
    for c in cables:
        for i in range(len(c['shadow']) - 1):
            q = [c['shadow'][i][0], c['shadow'][i+1][0], c['shadow'][i+1][1], c['shadow'][i][1]]
            cv2.fillConvexPoly(sh, np.array([scr(*p) for p in q], np.int32), 255)
    img *= (1 - cfg.get('shadow_alpha', 0.55) * (sh > 0))[..., None]
    # cables: z-buffered deferred shading
    wzb = np.zeros((N, N)); hmid = np.zeros((N, N)); hhalf = np.ones((N, N)); z = np.full((N, N), -1e9); nrm = np.zeros((N, N, 3)); mat = np.zeros((N, N), np.int8); col = np.zeros((N, N, 3))
    MAT = {'rubber': 1, 'metal': 2, 'cone': 3, 'outline': 4}
    for ci, c in enumerate(cables):
        base = s2l(hexc(colours[ci]))
        for (a, b, c_, m) in c['tris']:
            pts = [a, b, c_]; P3 = [p[0] for p in pts]; N3 = [p[1] for p in pts]
            xy = np.array([scr(p[0], p[2]) for p in P3]); ys = np.array([p[1] for p in P3])
            x0, x1 = int(max(0, math.floor(xy[:, 0].min()))), int(min(N - 1, math.ceil(xy[:, 0].max())))
            y0, y1 = int(max(0, math.floor(xy[:, 1].min()))), int(min(N - 1, math.ceil(xy[:, 1].max())))
            if x1 < x0 or y1 < y0: continue
            gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
            (ax, ay), (bx, by), (cx_, cy_) = xy
            den = (by - cy_) * (ax - cx_) + (cx_ - bx) * (ay - cy_)
            if abs(den) < 1e-9: continue
            w0 = ((by - cy_) * (gx - cx_) + (cx_ - bx) * (gy - cy_)) / den
            w1 = ((cy_ - ay) * (gx - cx_) + (ax - cx_) * (gy - cy_)) / den; w2 = 1 - w0 - w1
            inside = (w0 >= -1e-6) & (w1 >= -1e-6) & (w2 >= -1e-6)
            if not inside.any(): continue
            zz = w0 * ys[0] + w1 * ys[1] + w2 * ys[2]
            sub = z[y0:y1+1, x0:x1+1]; win = inside & (zz > sub)
            if not win.any(): continue
            nn = (w0[..., None] * np.array(N3[0]) + w1[..., None] * np.array(N3[1]) + w2[..., None] * np.array(N3[2]))
            wzz = w0 * P3[0][2] + w1 * P3[1][2] + w2 * P3[2][2]
            wzb[y0:y1+1, x0:x1+1][win] = wzz[win]; hmid[y0:y1+1, x0:x1+1][win] = c['hz_mid']; hhalf[y0:y1+1, x0:x1+1][win] = c['hz_half']
            sub[win] = zz[win]; nrm[y0:y1+1, x0:x1+1][win] = nn[win]; mat[y0:y1+1, x0:x1+1][win] = MAT[m]; col[y0:y1+1, x0:x1+1][win] = base
    n = nrm / np.maximum(np.linalg.norm(nrm, axis=2, keepdims=True), 1e-6)
    ndl = n @ LIGHT; wrap = np.clip(ndl * 0.5 + 0.5, 0, 1); diff = wrap ** 2
    hh = (LIGHT + V); hh /= np.linalg.norm(hh)
    ndh = np.clip(n @ hh, 0, 1)
    if cfg.get('flat'):
        F = cfg['flat']
        l2 = np.array([-0.747, 0.664])
        d = n[..., 0] * l2[0] + n[..., 2] * l2[1]
        def sm(a, b, x):
            t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
        band = sm(F['b0'] - F['soft'], F['b0'], d) * (1 - sm(F['b1'], F['b1'] + F['soft'], d))
        g = l2s(col) ; g = g + (1 - g) * (F['mix'] * band)[..., None]
        rub = s2l(g)
    else:
        rub = col * (cfg['body_amb'] + (1 - cfg['body_amb']) * diff[..., None] * LCOL)
        rub = rub + (ndh ** cfg['body_pow'] * cfg['body_spec'])[..., None] * LCOL
    M = cfg['metal']
    top = np.clip(n[..., 1], 0, 1)
    t = np.clip((top - M['e0']) / (M['e1'] - M['e0']), 0, 1); edge = t * t * (3 - 2 * t)
    lit = wrap
    plate = np.array(M['lo']) + (np.array(M['hi']) - np.array(M['lo'])) * (lit ** 2)[..., None]
    metal = np.array(M['outline']) + (plate - np.array(M['outline'])) * edge[..., None]
    metal = metal + (ndh ** M['power'] * M['spec'])[..., None] * LCOL
    out = img.copy()
    out[mat == 1] = rub[mat == 1]
    if cfg['metal']['mode'] == 2:
        G = cfg['metal']['grad']
        gg = np.clip(0.5 + (wzb - hmid) / (2 * hhalf), 0, 1)
        sr = np.array(G['dark']) + (np.array(G['light']) - np.array(G['dark'])) * gg[..., None]
        sr = np.array(G['outline']) + (sr - np.array(G['outline'])) * edge[..., None]
        mg = s2l(sr) + (ndh ** G['power'] * G['spec'])[..., None] * LCOL
        out[(mat == 2) | (mat == 3)] = mg[(mat == 2) | (mat == 3)]
        out[mat == 4] = s2l(np.array(G['outline']))
    elif cfg['metal']['mode'] == 1:
        out[(mat == 2) | (mat == 3)] = metal[(mat == 2) | (mat == 3)]
    else:
        for mid, (hx_, amb, spc, pw) in ((2, cfg['old_collar']), (3, cfg['old_cone'])):
            b_ = s2l(hexc(hx_)); r_ = b_ * (amb + (1 - amb) * diff[..., None] * LCOL) + (ndh ** pw * spc)[..., None] * LCOL
            out[mat == mid] = r_[mat == mid]
    srgb = l2s(out)
    srgb = cv2.resize(srgb.astype(np.float32), (SZ, SZ), interpolation=cv2.INTER_AREA)
    return (np.clip(srgb, 0, 1) * 255 + 0.5).astype(np.uint8)

if __name__ == '__main__':
    from PIL import Image
    lv = json.load(open(sys.argv[1]))
    lv = lv[0]['level'] if isinstance(lv, list) else lv['level']
    cols = json.loads(sys.argv[3])
    im = render(lv, [cols[i % len(cols)] for i in range(len(lv['arrows']))])
    Image.fromarray(im).save(sys.argv[2])
