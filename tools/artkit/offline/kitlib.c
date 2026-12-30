/* Small helpers for the art kit on a machine without its Python packages: LZ4, BC7 (writing), packing islands on a page. */
#include <math.h>
#include <stdint.h>
#include <stdlib.h>
#include <string.h>

/* LZ4 block format. Returns the number of bytes written, or -1. */
long lz4_block(const uint8_t *in, long n, uint8_t *out, long room)
{
    const uint8_t *end = in + n;
    uint8_t *o = out, *last = out + room;
    while (in < end) {
        unsigned token = *in++;
        long run = token >> 4;
        if (run == 15) { unsigned b; do { if (in >= end) return -1; b = *in++; run += b; } while (b == 255); }
        if (run > end - in || run > last - o) return -1;
        memcpy(o, in, run); o += run; in += run;
        if (in >= end) break;
        if (end - in < 2) return -1;
        long back = in[0] | in[1] << 8; in += 2;
        if (!back || back > o - out) return -1;
        long same = token & 15;
        if (same == 15) { unsigned b; do { if (in >= end) return -1; b = *in++; same += b; } while (b == 255); }
        same += 4;
        if (same > last - o) return -1;
        const uint8_t *from = o - back;
        if (back >= 8) { while (same >= 8) { memcpy(o, from, 8); o += 8; from += 8; same -= 8; } }
        while (same--) *o++ = *from++;
    }
    return o - out;
}

/* ---- packing ---- */

/* Islands as bitmaps on a grid of cells; the page is `wide` x `high` cells. First free place from the top, row after row, wherever its
   own shape fits. sizes: w, h of each island in cells; start: where its rows begin in `bits` (64-bit words, ceil(w/64) a row).
   turned: the same islands turned by a quarter (with their own sizes and starts), or null. Out: x, y, turned (or -1). */
typedef struct { const uint64_t *bits; int w, h, words; } Shape;

static int fits(const uint64_t *page, int row, const Shape *s, int x, int y, int *skip)
{
    int word = x >> 6, shift = x & 63;
    for (int r = 0; r < s->h; r++) {
        const uint64_t *p = page + (size_t)(y + r) * row + word, *b = s->bits + (size_t)r * s->words;
        uint64_t carry = 0;
        for (int k = 0; k <= s->words; k++) {
            uint64_t m = carry;
            if (k < s->words) { m |= b[k] << shift; carry = shift ? b[k] >> (64 - shift) : 0; }
            if (!m) continue;
            uint64_t hit = p[k] & m;
            if (hit) {
                /* the taken cell farthest to the right lies under a run of ours: only when the whole run is past it can it fit */
                int at = k * 64 + 63 - __builtin_clzll(hit) - shift, i = at >> 6;
                uint64_t v = ~b[i] & ((at & 63) ? (1ull << (at & 63)) - 1 : 0);
                while (!v && i > 0) v = ~b[--i];
                int before = v ? i * 64 + 63 - __builtin_clzll(v) : -1;
                *skip = at - before;
                return 0;
            }
        }
    }
    return 1;
}

static void put(uint64_t *page, int row, const Shape *s, int x, int y)
{
    int word = x >> 6, shift = x & 63;
    for (int r = 0; r < s->h; r++) {
        uint64_t *p = page + (size_t)(y + r) * row + word;
        const uint64_t *b = s->bits + (size_t)r * s->words;
        uint64_t carry = 0;
        for (int k = 0; k < s->words; k++) {
            p[k] |= b[k] << shift | carry;
            carry = shift ? b[k] >> (64 - shift) : 0;
        }
        if (carry) p[s->words] |= carry;
    }
}

int pack_islands(int n, const int *sizes, const long *start, const uint64_t *bits, const int *sizes2, const long *start2, const uint64_t *bits2,
                 int wide, int high, int *out)
{
    int row = (wide + 63) / 64 + 2, left = 0;
    uint64_t *page = calloc((size_t)row * (high + 1), 8);
    int *full = calloc(high + 1, sizeof(int));                       /* cells taken in each row: a full row is passed over */
    /* where an island of about this size went last: the next one like it need not look before */
    enum { KINDS = 24 };
    int from[KINDS][KINDS];
    memset(from, 0, sizeof from);
    for (int i = 0; i < n; i++) {
        Shape s[2] = {{bits + start[i], sizes[i * 2], sizes[i * 2 + 1], (sizes[i * 2] + 63) / 64},
                      {bits2 ? bits2 + start2[i] : 0, bits2 ? sizes2[i * 2] : 0, bits2 ? sizes2[i * 2 + 1] : 0, bits2 ? (sizes2[i * 2] + 63) / 64 : 0}};
        int best = -1, bx = 0, by = high + 1;
        for (int t = 0; t < (bits2 ? 2 : 1); t++) {
            Shape *q = s + t;
            if (q->w > wide || q->h > high) continue;
            int a = 0, b = 0;
            while (a < KINDS - 1 && (1 << (a / 2)) * (a & 1 ? 1.5 : 1.) < q->w) a++;
            while (b < KINDS - 1 && (1 << (b / 2)) * (b & 1 ? 1.5 : 1.) < q->h) b++;
            int y0 = from[a][b], found = 0;
            for (int y = y0; y <= high - q->h && y < by && !found; y++) {
                if (full[y] >= wide && q->h == 1) continue;
                for (int x = 0; x <= wide - q->w; ) {
                    /* a whole word that is taken cannot hold the first cells of anything one cell wide or more in a solid row */
                    int skip = 1;
                    if (fits(page, row, q, x, y, &skip)) { best = t; bx = x; by = y; found = 1; break; }
                    x += skip;
                }
            }
            if (found) from[a][b] = by > 6 ? by - 6 : 0;
        }
        if (best < 0) { out[i * 3 + 2] = -1; left++; continue; }
        put(page, row, s + best, bx, by);
        for (int r = 0; r < s[best].h; r++) full[by + r] += s[best].w;
        out[i * 3] = bx; out[i * 3 + 1] = by; out[i * 3 + 2] = best;
    }
    free(page); free(full);
    return left;
}

/* The cells a triangle touches (grown by `grow` cells), into a bitmap. */
void touch(uint64_t *bits, int words, int w, int h, const float *p, int n, float grow)
{
    for (int i = 0; i < n; i++, p += 6) {
        float lx = fminf(p[0], fminf(p[2], p[4])) - grow, hx = fmaxf(p[0], fmaxf(p[2], p[4])) + grow;
        float ly = fminf(p[1], fminf(p[3], p[5])) - grow, hy = fmaxf(p[1], fmaxf(p[3], p[5])) + grow;
        int x0 = (int)fmaxf(0, floorf(lx)), x1 = (int)fminf(w - 1, floorf(hx)), y0 = (int)fmaxf(0, floorf(ly)), y1 = (int)fminf(h - 1, floorf(hy));
        /* edge functions, each moved outward by what a cell and the margin reach */
        float e[3][3];
        float area = (p[2] - p[0]) * (p[5] - p[1]) - (p[4] - p[0]) * (p[3] - p[1]);
        float turn = area < 0 ? -1.f : 1.f;
        for (int k = 0; k < 3; k++) {
            const float *a = p + k * 2, *b = p + ((k + 1) % 3) * 2;
            e[k][0] = -(b[1] - a[1]) * turn; e[k][1] = (b[0] - a[0]) * turn;
            float length = sqrtf(e[k][0] * e[k][0] + e[k][1] * e[k][1]);
            e[k][2] = -(e[k][0] * a[0] + e[k][1] * a[1]) + length * grow + (fabsf(e[k][0]) + fabsf(e[k][1])) * .5f;
        }
        int thin = fabsf(area) < 1e-4f;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++) {
                float cx = x + .5f, cy = y + .5f;
                if (!thin && (e[0][0] * cx + e[0][1] * cy + e[0][2] < 0 || e[1][0] * cx + e[1][1] * cy + e[1][2] < 0 || e[2][0] * cx + e[2][1] * cy + e[2][2] < 0)) continue;
                bits[(size_t)y * words + (x >> 6)] |= 1ull << (x & 63);
            }
    }
}

/* ---- BC7: modes 1 (two subsets, colour) and 6 (one subset, colour and cover) ---- */

static const int W3[8] = {0, 9, 18, 27, 37, 46, 55, 64};
static const int W4[16] = {0, 4, 9, 13, 17, 21, 26, 30, 34, 38, 43, 47, 51, 55, 60, 64};
static uint8_t parts2[64][16], anchor2[64];

void bc7_tables(const uint8_t *parts, const uint8_t *anchors) { memcpy(parts2, parts, 64 * 16); memcpy(anchor2, anchors, 64); }

typedef struct { uint8_t *to; int at; } Bits;
static void bits_(Bits *b, unsigned v, int n)
{
    for (int i = 0; i < n; i++, b->at++) if (v >> i & 1) b->to[b->at >> 3] |= 1 << (b->at & 7);
}

/* The line through a cloud of colours: its middle and its direction, by the power method. */
static void line_(const float (*c)[4], const float *w, int n, int k, float *mid, float *way)
{
    float all = 0;
    for (int j = 0; j < k; j++) mid[j] = 0;
    for (int i = 0; i < n; i++) { all += w[i]; for (int j = 0; j < k; j++) mid[j] += c[i][j] * w[i]; }
    for (int j = 0; j < k; j++) mid[j] /= all > 0 ? all : 1;
    float m[4][4] = {{0}};
    for (int i = 0; i < n; i++) {
        float d[4];
        for (int j = 0; j < k; j++) d[j] = c[i][j] - mid[j];
        for (int a = 0; a < k; a++) for (int b = a; b < k; b++) m[a][b] += d[a] * d[b] * w[i];
    }
    for (int a = 0; a < k; a++) for (int b = 0; b < a; b++) m[a][b] = m[b][a];
    float v[4] = {.9f, 1.f, .7f, .5f};
    for (int t = 0; t < 8; t++) {
        float q[4], most = 0;
        for (int a = 0; a < k; a++) { q[a] = 0; for (int b = 0; b < k; b++) q[a] += m[a][b] * v[b]; if (fabsf(q[a]) > most) most = fabsf(q[a]); }
        if (most < 1e-9f) { for (int a = 0; a < k; a++) v[a] = a < 3 ? .577f : 0; break; }
        for (int a = 0; a < k; a++) v[a] = q[a] / most;
    }
    float l = 0;
    for (int a = 0; a < k; a++) l += v[a] * v[a];
    l = sqrtf(l > 0 ? l : 1);
    for (int a = 0; a < k; a++) way[a] = v[a] / l;
}

static void ends(const float (*c)[4], const float *w, int n, int k, float *lo, float *hi)
{
    float mid[4], way[4], a = 1e9f, b = -1e9f;
    line_(c, w, n, k, mid, way);
    for (int i = 0; i < n; i++) {
        float t = 0;
        for (int j = 0; j < k; j++) t += (c[i][j] - mid[j]) * way[j];
        if (t < a) a = t;
        if (t > b) b = t;
    }
    for (int j = 0; j < k; j++) { lo[j] = fminf(255, fmaxf(0, mid[j] + way[j] * a)); hi[j] = fminf(255, fmaxf(0, mid[j] + way[j] * b)); }
}

/* Better end points for the steps chosen (least squares). */
static int refit(const float (*c)[4], const float *w, const int *step, const int *weights, int n, int k, float *lo, float *hi)
{
    float aa = 0, ab = 0, bb = 0, ax[4] = {0}, bx[4] = {0};
    for (int i = 0; i < n; i++) {
        float t = weights[step[i]] / 64.f, s = 1 - t;
        aa += s * s * w[i]; ab += s * t * w[i]; bb += t * t * w[i];
        for (int j = 0; j < k; j++) { ax[j] += s * c[i][j] * w[i]; bx[j] += t * c[i][j] * w[i]; }
    }
    float det = aa * bb - ab * ab;
    if (fabsf(det) < 1e-6f) return 0;
    for (int j = 0; j < k; j++) {
        lo[j] = fminf(255, fmaxf(0, (ax[j] * bb - bx[j] * ab) / det));
        hi[j] = fminf(255, fmaxf(0, (bx[j] * aa - ax[j] * ab) / det));
    }
    return 1;
}

static const float K[4] = {.9f, 1.35f, .65f, 1.f};         /* what an error in red, green, blue, cover counts */

static float steps_(const float (*c)[4], int n, int k, const int *lo, const int *hi, const int *weights, int count, int *step)
{
    int table[16][4];
    float whole = 0;
    for (int s = 0; s < count; s++) for (int j = 0; j < k; j++) table[s][j] = ((64 - weights[s]) * lo[j] + weights[s] * hi[j] + 32) >> 6;
    float way[4], length = 0;
    for (int j = 0; j < k; j++) { way[j] = (hi[j] - lo[j]) * K[j]; length += (hi[j] - lo[j]) * way[j]; }
    for (int i = 0; i < n; i++) {
        int first = 0, last = count - 1;
        if (length > 0) {
            float t = 0;
            for (int j = 0; j < k; j++) t += (c[i][j] - lo[j]) * way[j];
            t = t / length * (count - 1);
            first = (int)floorf(t) - 1; last = first + 3;
            if (first < 0) first = 0;
            if (first > count - 1) first = count - 1;
            if (last < 0) last = 0;
            if (last > count - 1) last = count - 1;
        } else last = 0;
        float best = 1e30f;
        for (int s = first; s <= last; s++) {
            float e = 0;
            for (int j = 0; j < k; j++) { float d = c[i][j] - table[s][j]; e += d * d * K[j]; }
            if (e < best) { best = e; step[i] = s; }
        }
        whole += best;
    }
    return whole;
}

static int near7(float v, int p) { int q = (int)floorf((v - p) / 2 + .5f); return q < 0 ? 0 : q > 127 ? 127 : q; }

static float mode6(const float (*c)[4], int solid, uint8_t *out)
{
    float w[16], lo[4], hi[4], best = 1e30f;
    int ql[4], qh[4], bl = 0, bh = 0, step[16];
    for (int i = 0; i < 16; i++) w[i] = 1;
    ends(c, w, 16, solid ? 3 : 4, lo, hi);
    if (solid) lo[3] = hi[3] = 255;
    for (int round = 0; round < 3; round++) {
        int kept = 0;
        for (int p = 0; p < 4; p++) {
            int pl = p & 1, ph = p >> 1, a[4], b[4], ea[4], eb[4], st[16];
            if (solid && (!pl || !ph)) continue;                    /* a cover of 255 needs both last bits */
            for (int j = 0; j < 4; j++) { a[j] = near7(lo[j], pl); b[j] = near7(hi[j], ph); ea[j] = a[j] * 2 + pl; eb[j] = b[j] * 2 + ph; }
            float e = steps_(c, 16, 4, ea, eb, W4, 16, st);
            if (e < best) { best = e; memcpy(ql, a, sizeof a); memcpy(qh, b, sizeof b); bl = pl; bh = ph; memcpy(step, st, sizeof st); kept = 1; }
        }
        if (!kept || round == 2 || !refit(c, w, step, W4, 16, solid ? 3 : 4, lo, hi)) break;
        if (solid) lo[3] = hi[3] = 255;
    }
    if (step[0] & 8) {                                              /* the first step's highest bit is not written: it must be 0 */
        for (int j = 0; j < 4; j++) { int t = ql[j]; ql[j] = qh[j]; qh[j] = t; }
        int t = bl; bl = bh; bh = t;
        for (int i = 0; i < 16; i++) step[i] = 15 - step[i];
    }
    memset(out, 0, 16);
    Bits b = {out, 0};
    bits_(&b, 1 << 6, 7);
    for (int j = 0; j < 4; j++) { bits_(&b, ql[j], 7); bits_(&b, qh[j], 7); }
    bits_(&b, bl, 1); bits_(&b, bh, 1);
    for (int i = 0; i < 16; i++) bits_(&b, step[i], i ? 4 : 3);
    return best;
}

static int six(float v, int p)
{                                                                   /* 6 bits and a shared last one, widened to 8 */
    int best = 0; float least = 1e30f;
    int q = (int)(v / 4);
    for (int t = q - 1; t <= q + 1; t++) {
        if (t < 0 || t > 63) continue;
        int e = t << 1 | p; e = e << 1 | e >> 6;
        float d = fabsf(e - v);
        if (d < least) { least = d; best = t; }
    }
    return best;
}

static float guess(const float (*c)[4], int part)
{                                                                   /* how far the colours lie from the lines of their two subsets */
    float whole = 0;
    for (int s = 0; s < 2; s++) {
        float mid[3] = {0}, m[6] = {0}; int n = 0;
        for (int i = 0; i < 16; i++) if (parts2[part][i] == s) { n++; for (int j = 0; j < 3; j++) mid[j] += c[i][j]; }
        if (!n) continue;
        for (int j = 0; j < 3; j++) mid[j] /= n;
        for (int i = 0; i < 16; i++) if (parts2[part][i] == s) {
            float r = c[i][0] - mid[0], g = c[i][1] - mid[1], b = c[i][2] - mid[2];
            m[0] += r * r; m[1] += r * g; m[2] += r * b; m[3] += g * g; m[4] += g * b; m[5] += b * b;
        }
        float v[3] = {.9f, 1.f, .7f};
        for (int t = 0; t < 4; t++) {
            float x = m[0] * v[0] + m[1] * v[1] + m[2] * v[2], y = m[1] * v[0] + m[3] * v[1] + m[4] * v[2], z = m[2] * v[0] + m[4] * v[1] + m[5] * v[2];
            float l = fmaxf(fabsf(x), fmaxf(fabsf(y), fabsf(z)));
            if (l < 1e-9f) break;
            v[0] = x / l; v[1] = y / l; v[2] = z / l;
        }
        float l = v[0] * v[0] + v[1] * v[1] + v[2] * v[2];
        float along = (m[0] * v[0] * v[0] + m[3] * v[1] * v[1] + m[5] * v[2] * v[2] + 2 * (m[1] * v[0] * v[1] + m[2] * v[0] * v[2] + m[4] * v[1] * v[2])) / (l > 0 ? l : 1);
        whole += m[0] + m[3] + m[5] - along + along / 180;          /* the steps themselves cost a little */
    }
    return whole;
}

static float mode1(const float (*c)[4], int part, uint8_t *out, float stop)
{
    int ql[2][3], qh[2][3], bp[2], step[2][16], where[2][16], count[2] = {0, 0};
    float whole = 0;
    for (int s = 0; s < 2; s++) {
        float mine[16][4], w[16], lo[4], hi[4], best = 1e30f;
        int n = 0;
        for (int i = 0; i < 16; i++) if (parts2[part][i] == s) { memcpy(mine[n], c[i], 16); w[n] = 1; where[s][n++] = i; }
        count[s] = n;
        ends(mine, w, n, 3, lo, hi);
        for (int round = 0; round < 3; round++) {
            int kept = 0;
            for (int p = 0; p < 2; p++) {
                int a[3], b[3], ea[4], eb[4], st[16];
                for (int j = 0; j < 3; j++) {
                    a[j] = six(lo[j], p); b[j] = six(hi[j], p);
                    ea[j] = a[j] << 1 | p; ea[j] = ea[j] << 1 | ea[j] >> 6;
                    eb[j] = b[j] << 1 | p; eb[j] = eb[j] << 1 | eb[j] >> 6;
                }
                float e = steps_(mine, n, 3, ea, eb, W3, 8, st);
                if (e < best) { best = e; memcpy(ql[s], a, sizeof a); memcpy(qh[s], b, sizeof b); bp[s] = p; memcpy(step[s], st, sizeof st); kept = 1; }
            }
            if (!kept || round == 2 || !refit(mine, w, step[s], W3, n, 3, lo, hi)) break;
        }
        whole += best;
        if (whole >= stop) return whole;
    }
    int all[16];
    for (int s = 0; s < 2; s++) {
        int first = s ? anchor2[part] : 0, k = 0;
        while (where[s][k] != first) k++;
        if (step[s][k] & 4) {
            for (int j = 0; j < 3; j++) { int t = ql[s][j]; ql[s][j] = qh[s][j]; qh[s][j] = t; }
            for (int i = 0; i < count[s]; i++) step[s][i] = 7 - step[s][i];
        }
        for (int i = 0; i < count[s]; i++) all[where[s][i]] = step[s][i];
    }
    memset(out, 0, 16);
    Bits b = {out, 0};
    bits_(&b, 2, 2); bits_(&b, part, 6);
    for (int j = 0; j < 3; j++) for (int s = 0; s < 2; s++) { bits_(&b, ql[s][j], 6); bits_(&b, qh[s][j], 6); }
    bits_(&b, bp[0], 1); bits_(&b, bp[1], 1);
    for (int i = 0; i < 16; i++) bits_(&b, all[i], i == 0 || i == anchor2[part] ? 2 : 3);
    return whole;
}

void bc7_encode(const uint8_t *rgba, int w, int h, uint8_t *out)
{
    int across = (w + 3) / 4, down = (h + 3) / 4;
    #pragma omp parallel for schedule(dynamic, 8)
    for (int y = 0; y < down; y++)
        for (int x = 0; x < across; x++) {
            float c[16][4];
            int solid = 1, same = 1;
            for (int i = 0; i < 16; i++) {
                int px = x * 4 + (i & 3), py = y * 4 + (i >> 2);
                if (px >= w) px = w - 1;
                if (py >= h) py = h - 1;
                const uint8_t *p = rgba + ((size_t)py * w + px) * 4;
                for (int j = 0; j < 4; j++) { c[i][j] = p[j]; if (c[i][j] != c[0][j]) same = 0; }
                if (p[3] != 255) solid = 0;
            }
            uint8_t *to = out + ((size_t)y * across + x) * 16, other[16];
            float e = mode6(c, solid, to);
            if (!solid || same || e < 6.f) continue;
            int kinds[4] = {0}; float least[4] = {1e30f, 1e30f, 1e30f, 1e30f};
            for (int p = 0; p < 64; p++) {
                float g = guess(c, p);
                for (int k = 0; k < 4; k++) if (g < least[k]) {
                    for (int q = 3; q > k; q--) { least[q] = least[q - 1]; kinds[q] = kinds[q - 1]; }
                    least[k] = g; kinds[k] = p; break;
                }
            }
            for (int k = 0; k < 4; k++) {
                float f = mode1(c, kinds[k], other, e);
                if (f < e) { e = f; memcpy(to, other, 16); }
            }
        }
}
