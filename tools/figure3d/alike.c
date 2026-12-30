/* Paint by example: every place of a new sheet takes its paint from the place of a painted one that looks most alike,
   judged by what surrounds it (both what is already painted and what the sheet asks for: tone, ink, nearness of an edge).
   Coarse to fine is done by the caller; here is one level: search (PatchMatch) and vote.
   Channels are floats, C of them for each dot; those of the target are style then guide, as in the source. */
#include <stdlib.h>
#include <string.h>
#include <math.h>
#include <stdint.h>
#include <omp.h>
#define R_ 3
typedef struct { const float *s, *t; const uint8_t *tm; int sw, sh, tw, th, c, r, wrap; float *use; float lam; } Job;

static inline int wx(const Job *j, int x) { if (!j->wrap) return x; if (x < 0) return x + j->tw; if (x >= j->tw) return x - j->tw; return x; }

static float cost(const Job *j, int tx, int ty, int sx, int sy, float best)
{
    const int r = j->r, c = j->c; float sum = 0.f; int n = 0;
    if (sx < r || sy < r || sx >= j->sw - r || sy >= j->sh - r) return 1e30f;
    const float extra = j->lam * j->use[(size_t)sy * j->sw + sx];
    const float limit = best < 1e29f ? (best - extra) * (2 * r + 1) * (2 * r + 1) : 1e30f;
    if (extra >= best) return 1e30f;
    for (int dy = -r; dy <= r; dy++) {
        int y = ty + dy; if (y < 0 || y >= j->th) continue;
        const float *sp = j->s + ((size_t)(sy + dy) * j->sw + sx - r) * c;
        if (tx - r >= 0 && tx + r < j->tw) {
            const float *tp = j->t + ((size_t)y * j->tw + tx - r) * c; const uint8_t *m = j->tm + (size_t)y * j->tw + tx - r;
            for (int dx = 0; dx <= 2 * r; dx++) {
                if (!m[dx]) continue;
                float q = 0.f; const float *a = sp + dx * c, *b = tp + dx * c;
                #pragma omp simd reduction(+:q)
                for (int k = 0; k < c; k++) { float d = a[k] - b[k]; q += d * d; }
                sum += q; n++;
            }
        } else for (int dx = -r; dx <= r; dx++) {
            int x = wx(j, tx + dx); if (x < 0 || x >= j->tw) continue;
            size_t i = (size_t)y * j->tw + x; if (!j->tm[i]) continue;
            float q = 0.f; const float *a = sp + (dx + r) * c, *b = j->t + i * c;
            for (int k = 0; k < c; k++) { float d = a[k] - b[k]; q += d * d; }
            sum += q; n++;
        }
        if (n > 20 && sum > limit) return 1e30f;      /* n is never more than the whole patch: it cannot win any more */
    }
    return n ? sum / n + extra : 1e30f;
}

static inline uint32_t rnd(uint32_t *s) { *s ^= *s << 13; *s ^= *s >> 17; *s ^= *s << 5; return *s; }

/* nnf: x, y in the source for every dot of the target. ok: 1 where a source dot may be taken as a middle. */
void search(const float *s, const uint8_t *ok, int sw, int sh, const float *t, const uint8_t *tm, int tw, int th, int c, int r, int wrap,
            int32_t *nnf, float *d, float *use, float lam, int rounds, int fresh, int seed)
{
    Job j = { s, t, tm, sw, sh, tw, th, c, r, wrap, use, lam };
    int n_ok = 0; int32_t *list = malloc(sizeof(int32_t) * (size_t)sw * sh);
    for (int y = r; y < sh - r; y++) for (int x = r; x < sw - r; x++) if (ok[(size_t)y * sw + x]) list[n_ok++] = y * sw + x;
    if (!n_ok) { free(list); return; }
    #pragma omp parallel for schedule(dynamic, 8)
    for (int y = 0; y < th; y++) {
        uint32_t g = 2166136261u ^ (uint32_t)(y * 7919 + seed * 104729 + 1); rnd(&g); rnd(&g);
        for (int x = 0; x < tw; x++) {
            size_t i = (size_t)y * tw + x; if (!tm[i]) { d[i] = 1e30f; continue; }
            int sx = nnf[2 * i], sy = nnf[2 * i + 1];
            if (fresh || sx < r || sy < r || sx >= sw - r || sy >= sh - r || !ok[(size_t)sy * sw + sx]) { int q = list[rnd(&g) % n_ok]; nnf[2 * i] = q % sw; nnf[2 * i + 1] = q / sw; }
            d[i] = cost(&j, x, y, nnf[2 * i], nnf[2 * i + 1], 1e30f);
        }
    }
    for (int k = 0; k < rounds; k++) {
        const int back = k & 1, step = back ? -1 : 1;
        #pragma omp parallel
        {
            const int id = omp_get_thread_num(), all = omp_get_num_threads();
            const int a = (int)((long)th * id / all), b = (int)((long)th * (id + 1) / all);
            uint32_t g = 88172645u ^ (uint32_t)((k + 1) * 2654435761u + id * 97u + seed * 131u); rnd(&g); rnd(&g);
            for (int yy = a; yy < b; yy++) {
                const int y = back ? b - 1 - (yy - a) : yy;
                for (int xx = 0; xx < tw; xx++) {
                    const int x = back ? tw - 1 - xx : xx; const size_t i = (size_t)y * tw + x; if (!tm[i]) continue;
                    int bx = nnf[2 * i], by = nnf[2 * i + 1]; float best = d[i];
                    #define TRY(X, Y) { int qx = (X), qy = (Y); if (qx >= r && qy >= r && qx < sw - r && qy < sh - r && ok[(size_t)qy * sw + qx] && !(qx == bx && qy == by)) { float v = cost(&j, x, y, qx, qy, best); if (v < best) { best = v; bx = qx; by = qy; } } }
                    int nx = wx(&j, x - step), ny = y - step;
                    if (nx >= 0 && nx < tw) { size_t p = (size_t)y * tw + nx; if (tm[p]) TRY(nnf[2 * p] + step, nnf[2 * p + 1]) }
                    if (ny >= 0 && ny < th) { size_t p = (size_t)ny * tw + x; if (tm[p]) TRY(nnf[2 * p], nnf[2 * p + 1] + step) }
                    for (int w = sw > sh ? sw : sh; w >= 1; w /= 2) {
                        int qx = bx + (int)(rnd(&g) % (2 * w + 1)) - w, qy = by + (int)(rnd(&g) % (2 * w + 1)) - w;
                        TRY(qx, qy)
                    }
                    { int q = list[rnd(&g) % n_ok]; TRY(q % sw, q / sw) }
                    if (bx != nnf[2 * i] || by != nnf[2 * i + 1]) {
                        if (lam > 0) { use[(size_t)nnf[2 * i + 1] * sw + nnf[2 * i]] -= 1.f; use[(size_t)by * sw + bx] += 1.f; }
                        nnf[2 * i] = bx; nnf[2 * i + 1] = by; d[i] = best;
                    }
                }
            }
        }
    }
    free(list);
}

/* What each dot becomes when all the patches over it have their say; the good ones more. v: V channels of the source to be voted on. */
void vote(const float *v, int V, int sw, int sh, const uint8_t *tm, int tw, int th, int r, int wrap, const int32_t *nnf, const float *d, float soft, float *out)
{
    #pragma omp parallel for schedule(dynamic, 8)
    for (int y = 0; y < th; y++) for (int x = 0; x < tw; x++) {
        size_t i = (size_t)y * tw + x; float sum[16] = {0}, all = 0.f;
        if (!tm[i]) continue;
        for (int dy = -r; dy <= r; dy++) for (int dx = -r; dx <= r; dx++) {
            int py = y + dy, px = x + dx; if (wrap) { if (px < 0) px += tw; if (px >= tw) px -= tw; }
            if (px < 0 || py < 0 || px >= tw || py >= th) continue;
            size_t p = (size_t)py * tw + px; if (!tm[p]) continue;
            int sx = nnf[2 * p] - dx, sy = nnf[2 * p + 1] - dy; if (sx < 0 || sy < 0 || sx >= sw || sy >= sh) continue;
            float w = expf(-(dx * dx + dy * dy) / (2.f * (r * .6f + .4f) * (r * .6f + .4f))) / (d[p] / soft + .02f);
            const float *a = v + ((size_t)sy * sw + sx) * V;
            for (int k = 0; k < V; k++) sum[k] += w * a[k];
            all += w;
        }
        for (int k = 0; k < V; k++) out[i * V + k] = all > 0 ? sum[k] / all : 0.f;
    }
}

/* how often each source dot serves as a middle */
void count(const int32_t *nnf, const uint8_t *tm, int tw, int th, int sw, int sh, float *use)
{
    memset(use, 0, sizeof(float) * (size_t)sw * sh);
    for (size_t i = 0; i < (size_t)tw * th; i++) if (tm[i]) { int x = nnf[2 * i], y = nnf[2 * i + 1]; if (x >= 0 && y >= 0 && x < sw && y < sh) use[(size_t)y * sw + x] += 1.f; }
}
