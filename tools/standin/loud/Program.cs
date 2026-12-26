// loud <bank> <part of name> [wav folder]: decodes DD1's FADPCM samples and prints length, loudness (gated RMS), peak and brightness
using System.Text;
static class P {
  static readonly int[,] C = { {0,0},{60,0},{122,60},{115,52},{98,55},{0,0},{0,0},{0,0} };
  static short[] Decode(byte[] d, long at, int ch, long samples) {
    var o = new short[samples*ch]; long frames=(samples+255)/256;
    Parallel.For(0, ch, c => {
      long s=0;
      for(long f=0; f<frames; f++) {
        long p=at+(f*ch+c)*0x8c; if(p+0x8c>d.Length) break;
        uint co=BitConverter.ToUInt32(d,(int)p), sh=BitConverter.ToUInt32(d,(int)p+4); int h1=BitConverter.ToInt16(d,(int)p+8), h2=BitConverter.ToInt16(d,(int)p+10);
        for(int i=0;i<8;i++){ int ix=(int)((co>>(i*4))&15)%7, shift=22-(int)((sh>>(i*4))&15), c1=C[ix,0], c2=C[ix,1];
          for(int j=0;j<4;j++){ uint nib=BitConverter.ToUInt32(d,(int)p+0xc+0x10*i+4*j);
            for(int k=0;k<8;k++){ int v=(int)((nib>>(k*4))&15); v=(v<<28)>>shift; v=(v-h2*c2+h1*c1)>>6; v=Math.Clamp(v,-32768,32767); if(s<samples) o[s*ch+c]=(short)v; s++; h2=h1; h1=v; } } }
      }
    });
    return o;
  }
  static void Main(string[] a) {
    var d=File.ReadAllBytes(a[0]); int at=0; var rates=new Dictionary<int,int>{{0,4000},{1,8000},{2,11000},{3,11025},{4,16000},{5,22050},{6,24000},{7,32000},{8,44100},{9,48000},{10,96000}};
    while(true){ at=d.AsSpan(at).IndexOf("FSB5"u8) is var q && q<0 ? -1 : at+q; if(at<0) break;
      uint U(int p)=>BitConverter.ToUInt32(d,p); int ver=(int)U(at+4), num=(int)U(at+8), hs=(int)U(at+12), ns=(int)U(at+16), ds=(int)U(at+20), mode=(int)U(at+24); int bas=at+(ver==1?60:64);
      if(num==0||num>20000){at+=4;continue;}
      int p=bas; var rows=new List<(long n,int rate,int ch,long off)>();
      for(int i=0;i<num;i++){ ulong v=BitConverter.ToUInt64(d,p); p+=8; bool nxt=(v&1)!=0; int rate=rates.GetValueOrDefault((int)((v>>1)&15),44100), ch=(int)((v>>5)&1)+1; long off=(long)((v>>6)&0xfffffff)*16, n=(long)((v>>34)&0x3fffffff);
        while(nxt){ uint w=U(p); p+=4; nxt=(w&1)!=0; int size=(int)((w>>1)&0xffffff), typ=(int)((w>>25)&0x7f); if(typ==1) ch=d[p]; if(typ==2) rate=(int)U(p); p+=size; }
        rows.Add((n,rate,ch,off)); }
      int nt=bas+hs; long data=(long)bas+hs+ns;
      for(int i=0;i<num;i++){ int o=nt+(int)U(nt+4*i), e=o; while(d[e]!=0) e++; string name=Encoding.Latin1.GetString(d,o,e-o); if(!name.Contains(a[1])) continue;
        var (n,rate,ch,off)=rows[i]; if(mode!=16){ Console.WriteLine($"{name} mode {mode}"); continue; }
        var s=Decode(d,data+off,ch,n);
        // loudness: mean square of 0.4 s blocks, quiet blocks (10 dB under the mean) left out
        int bl=(int)(rate*.4)*ch; var ms=new List<double>(); double peak=0, diff=0, sum=0; for(int b=0;b<s.Length;b+=bl){ double t=0; int m=Math.Min(bl,s.Length-b); for(int k=0;k<m;k++){ double x=s[b+k]/32768.0; t+=x*x; if(Math.Abs(x)>peak) peak=Math.Abs(x); if(b+k>=ch){ double y=(s[b+k]-s[b+k-ch])/32768.0; diff+=y*y; } sum+=x*x; } ms.Add(t/m); }
        double mean=ms.Average(), g=ms.Where(x=>x>=mean*.1).DefaultIfEmpty(1e-12).Average(); double hz=sum>0?Math.Sqrt(diff/sum)*rate/(2*Math.PI):0;
        Console.WriteLine($"{name} {(double)n/rate:0.00}s {ch}ch loud {10*Math.Log10(g+1e-12):0.0} peak {20*Math.Log10(peak+1e-9):0.0} bright {hz:0}Hz");
        if(a.Length>2){ Directory.CreateDirectory(a[2]); using var w=new BinaryWriter(File.Create(Path.Combine(a[2],name+".wav"))); w.Write("RIFF"u8); w.Write(36+s.Length*2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)ch); w.Write(rate); w.Write(rate*ch*2); w.Write((short)(ch*2)); w.Write((short)16); w.Write("data"u8); w.Write(s.Length*2); var bb=new byte[s.Length*2]; Buffer.BlockCopy(s,0,bb,0,bb.Length); w.Write(bb); }
      }
      at=bas+hs+ns+ds; }
  }
}
