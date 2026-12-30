/* A small renderer for the art kit: triangles into a picture with any number of values carried along, and rays against
   the same triangles. Built by soft.py with gcc. */
#include <math.h>
#include <stdlib.h>
#include <string.h>

/* v: n rows of x, y, depth, 1/w and k values already divided by w. Smaller depth wins. face: which triangle won. */
void raster(const float *v, int stride, const int *t, int nt, int w, int h, float *depth, int *face, float *bary, int first)
{
    #pragma omp parallel for schedule(static)
    for (int band = 0; band < 16; band++) {
        int top = h * band / 16, end = h * (band + 1) / 16;
        for (int i = 0; i < nt; i++) {
            const float *a = v + (size_t)t[i * 3] * stride, *b = v + (size_t)t[i * 3 + 1] * stride, *c = v + (size_t)t[i * 3 + 2] * stride;
            if (a[3] <= 0 || b[3] <= 0 || c[3] <= 0) continue;
            float lowx = fminf(a[0], fminf(b[0], c[0])), highx = fmaxf(a[0], fmaxf(b[0], c[0]));
            float lowy = fminf(a[1], fminf(b[1], c[1])), highy = fmaxf(a[1], fmaxf(b[1], c[1]));
            if (highx < 0 || highy < top || lowx > w || lowy > end) continue;
            int x0 = (int)fmaxf(0, floorf(lowx - .5f)), x1 = (int)fminf(w - 1, ceilf(highx));
            int y0 = (int)fmaxf(top, floorf(lowy - .5f)), y1 = (int)fminf(end - 1, ceilf(highy));
            double area = ((double)b[0] - a[0]) * ((double)c[1] - a[1]) - ((double)c[0] - a[0]) * ((double)b[1] - a[1]);
            if (fabs(area) < 1e-9) continue;
            double inv = 1 / area;
            for (int y = y0; y <= y1; y++) {
                float py = y + .5f;
                for (int x = x0; x <= x1; x++) {
                    float px = x + .5f;
                    float q = (float)((((double)c[0] - b[0]) * (py - b[1]) - ((double)c[1] - b[1]) * (px - b[0])) * inv);
                    float r = (float)((((double)a[0] - c[0]) * (py - c[1]) - ((double)a[1] - c[1]) * (px - c[0])) * inv);
                    float s = 1 - q - r;
                    if (q < -1e-5f || r < -1e-5f || s < -1e-5f) continue;
                    float z = q * a[2] + r * b[2] + s * c[2];
                    size_t at = (size_t)y * w + x;
                    if (z >= depth[at]) continue;
                    depth[at] = z;
                    face[at] = first + i;
                    float iw = q * a[3] + r * b[3] + s * c[3];
                    bary[at * 3] = q * a[3] / iw;
                    bary[at * 3 + 1] = r * b[3] / iw;
                    bary[at * 3 + 2] = s * c[3] / iw;
                }
            }
        }
    }
}

/* The same for what is cut out: uv holds two values for each row of v, cover the paint's alpha; a dot counts only where that is 128 or more. */
void raster_cut(const float *v, int stride, const float *uv, const unsigned char *cover, int cw, int ch, const int *t, int nt, int w, int h, float *depth, int *face, float *bary, int first)
{
    #pragma omp parallel for schedule(static)
    for (int band = 0; band < 16; band++) {
        int top = h * band / 16, end = h * (band + 1) / 16;
        for (int i = 0; i < nt; i++) {
            const int *k = t + i * 3;
            const float *a = v + (size_t)k[0] * stride, *b = v + (size_t)k[1] * stride, *c = v + (size_t)k[2] * stride;
            if (a[3] <= 0 || b[3] <= 0 || c[3] <= 0) continue;
            float lowx = fminf(a[0], fminf(b[0], c[0])), highx = fmaxf(a[0], fmaxf(b[0], c[0]));
            float lowy = fminf(a[1], fminf(b[1], c[1])), highy = fmaxf(a[1], fmaxf(b[1], c[1]));
            if (highx < 0 || highy < top || lowx > w || lowy > end) continue;
            int x0 = (int)fmaxf(0, floorf(lowx - .5f)), x1 = (int)fminf(w - 1, ceilf(highx));
            int y0 = (int)fmaxf(top, floorf(lowy - .5f)), y1 = (int)fminf(end - 1, ceilf(highy));
            double area = ((double)b[0] - a[0]) * ((double)c[1] - a[1]) - ((double)c[0] - a[0]) * ((double)b[1] - a[1]);
            if (fabs(area) < 1e-9) continue;
            double inv = 1 / area;
            for (int y = y0; y <= y1; y++) {
                float py = y + .5f;
                for (int x = x0; x <= x1; x++) {
                    float px = x + .5f;
                    float q = (float)((((double)c[0] - b[0]) * (py - b[1]) - ((double)c[1] - b[1]) * (px - b[0])) * inv);
                    float r = (float)((((double)a[0] - c[0]) * (py - c[1]) - ((double)a[1] - c[1]) * (px - c[0])) * inv);
                    float s = 1 - q - r;
                    if (q < -1e-5f || r < -1e-5f || s < -1e-5f) continue;
                    float z = q * a[2] + r * b[2] + s * c[2];
                    size_t at = (size_t)y * w + x;
                    if (z >= depth[at]) continue;
                    float iw = q * a[3] + r * b[3] + s * c[3];
                    float ba = q * a[3] / iw, bb = r * b[3] / iw, bc = s * c[3] / iw;
                    int tx = (int)((ba * uv[k[0] * 2] + bb * uv[k[1] * 2] + bc * uv[k[2] * 2]) * cw), ty = (int)((ba * uv[k[0] * 2 + 1] + bb * uv[k[1] * 2 + 1] + bc * uv[k[2] * 2 + 1]) * ch);
                    tx = tx < 0 ? 0 : tx >= cw ? cw - 1 : tx;
                    ty = ty < 0 ? 0 : ty >= ch ? ch - 1 : ty;
                    if (cover[(size_t)ty * cw + tx] < 128) continue;
                    depth[at] = z;
                    face[at] = first + i;
                    bary[at * 3] = ba;
                    bary[at * 3 + 1] = bb;
                    bary[at * 3 + 2] = bc;
                }
            }
        }
    }
}

typedef struct { float low[3], high[3]; int left, count; } Node;
typedef struct { Node *nodes; int *order; float *tri; int used; } Tree;

static void box(const float *tri, const int *order, int from, int count, float *low, float *high)
{
    for (int k = 0; k < 3; k++) { low[k] = 1e30f; high[k] = -1e30f; }
    for (int i = from; i < from + count; i++) {
        const float *p = tri + (size_t)order[i] * 9;
        for (int c = 0; c < 3; c++)
            for (int k = 0; k < 3; k++) {
                float q = p[c * 3 + k];
                if (q < low[k]) low[k] = q;
                if (q > high[k]) high[k] = q;
            }
    }
}

static void split(Tree *tree, int at, int from, int count)
{
    Node *n = tree->nodes + at;
    box(tree->tri, tree->order, from, count, n->low, n->high);
    if (count <= 4) { n->left = from; n->count = count; return; }
    int axis = 0;
    float size[3];
    for (int k = 0; k < 3; k++) size[k] = n->high[k] - n->low[k];
    if (size[1] > size[axis]) axis = 1;
    if (size[2] > size[axis]) axis = 2;
    float middle = (n->low[axis] + n->high[axis]) * 1.5f;
    int i = from, j = from + count - 1;
    while (i <= j) {
        const float *p = tree->tri + (size_t)tree->order[i] * 9;
        if (p[axis] + p[3 + axis] + p[6 + axis] < middle) i++;
        else { int k = tree->order[i]; tree->order[i] = tree->order[j]; tree->order[j--] = k; }
    }
    int half = i - from;
    if (half == 0 || half == count) half = count / 2;
    int left = tree->used;
    tree->used += 2;
    n->left = left;
    n->count = 0;
    split(tree, left, from, half);
    split(tree, left + 1, from + half, count - half);
}

Tree *grow(const float *tri, int n)
{
    Tree *tree = malloc(sizeof *tree);
    tree->tri = malloc(sizeof(float) * 9 * (size_t)n);
    memcpy(tree->tri, tri, sizeof(float) * 9 * (size_t)n);
    tree->order = malloc(sizeof(int) * (size_t)n);
    for (int i = 0; i < n; i++) tree->order[i] = i;
    tree->nodes = malloc(sizeof(Node) * (2 * (size_t)n + 2));
    tree->used = 1;
    if (n > 0) split(tree, 0, 0, n);
    else { memset(tree->nodes, 0, sizeof(Node)); }
    return tree;
}

void fell(Tree *tree) { free(tree->tri); free(tree->order); free(tree->nodes); free(tree); }

/* How far each ray gets (far when nothing is in its way). any: the first thing met is enough. */
void rays(const Tree *tree, const float *from, const float *to, int n, float far, int any, float *out, int *hit)
{
    #pragma omp parallel for schedule(dynamic, 1024)
    for (int i = 0; i < n; i++) {
        const float *o = from + (size_t)i * 3, *d = to + (size_t)i * 3;
        float inv[3], best = far;
        int which = -1, stack[64], top = 0;
        for (int k = 0; k < 3; k++) inv[k] = 1 / (fabsf(d[k]) < 1e-9f ? (d[k] < 0 ? -1e-9f : 1e-9f) : d[k]);
        stack[top++] = 0;
        while (top) {
            const Node *node = tree->nodes + stack[--top];
            float near = 0, end = best;
            for (int k = 0; k < 3; k++) {
                float a = (node->low[k] - o[k]) * inv[k], b = (node->high[k] - o[k]) * inv[k];
                if (a > b) { float c = a; a = b; b = c; }
                if (a > near) near = a;
                if (b < end) end = b;
            }
            if (near > end) continue;
            if (!node->count) { stack[top++] = node->left; stack[top++] = node->left + 1; continue; }
            for (int j = node->left; j < node->left + node->count; j++) {
                const float *p = tree->tri + (size_t)tree->order[j] * 9;
                float e[3], f[3], s[3];
                for (int k = 0; k < 3; k++) { e[k] = p[3 + k] - p[k]; f[k] = p[6 + k] - p[k]; s[k] = o[k] - p[k]; }
                float hx = d[1] * f[2] - d[2] * f[1], hy = d[2] * f[0] - d[0] * f[2], hz = d[0] * f[1] - d[1] * f[0];
                float det = e[0] * hx + e[1] * hy + e[2] * hz;
                if (fabsf(det) < 1e-12f) continue;
                float g = 1 / det, u = g * (s[0] * hx + s[1] * hy + s[2] * hz);
                if (u < 0 || u > 1) continue;
                float qx = s[1] * e[2] - s[2] * e[1], qy = s[2] * e[0] - s[0] * e[2], qz = s[0] * e[1] - s[1] * e[0];
                float v = g * (d[0] * qx + d[1] * qy + d[2] * qz);
                if (v < 0 || u + v > 1) continue;
                float t = g * (f[0] * qx + f[1] * qy + f[2] * qz);
                if (t > 1e-4f && t < best) { best = t; which = tree->order[j]; if (any) { top = 0; break; } }
            }
        }
        out[i] = best;
        if (hit) hit[i] = which;
    }
}
