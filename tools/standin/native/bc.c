// Block-compressed pictures as plain ones, for the software renderer: it would unpack a BC7 block anew for every texel it reads.
// Built by native/bc.sh with bcdec.h (github.com/iOrange/bcdec, public domain).
#define BCDEC_IMPLEMENTATION
#include "bcdec.h"
#include <pthread.h>
#include <string.h>
typedef struct { const unsigned char *in; unsigned char *out; int w, h, kind, from, to; } job;
static void *work(void *p) {
    job *j = p; int bw = (j->w + 3) / 4, size = j->kind == 1 ? 8 : 16; unsigned char b[64];
    for (int y = j->from; y < j->to; y++) for (int x = 0; x < bw; x++) {
        const unsigned char *s = j->in + (size_t)(y * bw + x) * size;
        if (j->kind == 7) bcdec_bc7(s, b, 16); else if (j->kind == 3) bcdec_bc3(s, b, 16); else bcdec_bc1(s, b, 16);
        int nx = j->w - x * 4 < 4 ? j->w - x * 4 : 4, ny = j->h - y * 4 < 4 ? j->h - y * 4 : 4;
        for (int k = 0; k < ny; k++) memcpy(j->out + ((size_t)(y * 4 + k) * j->w + x * 4) * 4, b + k * 16, nx * 4);
    }
    return 0;
}
/// kind: 7 = BC7, 3 = BC3 (DXT5), 1 = BC1 (DXT1); out holds w * h * 4 bytes
void unpack(const unsigned char *in, unsigned char *out, int w, int h, int kind, int threads) {
    int rows = (h + 3) / 4; if (rows < 32) threads = 1; if (threads > 16) threads = 16; pthread_t t[16]; job j[16];
    for (int i = 0; i < threads; i++) { j[i] = (job){ in, out, w, h, kind, rows * i / threads, rows * (i + 1) / threads }; if (i) pthread_create(&t[i], 0, work, &j[i]); }
    work(&j[0]); for (int i = 1; i < threads; i++) pthread_join(t[i], 0);
}
