using System.IO;
using System.Numerics;

// Coordinates and nib widths are in the original atlas's texels. Only the
// reconstructed colour buffer is painted. The UVs, coverage and ink stay put.
internal sealed class ExpeditionDetail
{
    readonly byte[] paint, value;
    readonly int w, h, scale;
    readonly Random random;

    public static void Apply(byte[] original, byte[] result, int width, int height, int zoom, string hash, string path)
    {
        var pen = new ExpeditionDetail(original, result, width, height, zoom, hash);
        bool arch = hash.StartsWith("5c7289bce823beefb069b5c0") && width == 1024 && height == 1024;
        pen.Weather(path.Split(Path.DirectorySeparatorChar)[0], arch);
        if (arch) pen.SprawlArch();
    }

    ExpeditionDetail(byte[] src, byte[] result, int width, int height, int zoom, string hash)
    {
        (paint,w,h,scale) = (result,width,height,zoom);
        random = new Random(Convert.ToInt32(hash[..8], 16));
        value = new byte[w*h];
        for (int i = 0; i < value.Length; ++i)
        {
            int j = i*4;
            if (src[j+3] >= 224)
                value[i] = (byte)((src[j]*3 + src[j+1]*9 + src[j+2]*4) >> 4);
        }
    }

    float Roll(float a, float b) => a + (b-a)*random.NextSingle();
    static Vector2 Across(Vector2 v) => new(-v.Y, v.X);

    // A flat nib pressed into the paint and lifted to a fine point. Modulating
    // all three channels together preserves the local hue, even under the fog.
    void Stroke(Vector2 a, Vector2 b, float width, float strength)
    {
        a = a*scale - new Vector2(.5f);
        b = b*scale - new Vector2(.5f);
        var d = b-a;
        float inv = 1 / Math.Max(.01f, d.LengthSquared());
        float r = .5f*width*scale;
        int x0 = Math.Max(1, (int)(Math.Min(a.X,b.X)-r-1));
        int y0 = Math.Max(1, (int)(Math.Min(a.Y,b.Y)-r-1));
        int x1 = Math.Min(w*scale-2, (int)(Math.Max(a.X,b.X)+r+1));
        int y1 = Math.Min(h*scale-2, (int)(Math.Max(a.Y,b.Y)+r+1));
        for (int y=y0; y<=y1; y++)
        for (int x=x0; x<=x1; x++)
        {
            Vector2 v = new Vector2(x,y)-a;
            float t = Math.Clamp(Vector2.Dot(v,d)*inv,0,1);
            float coverage = Math.Clamp(.5f + r*(1-.89f*t) - (v-t*d).Length(), 0, 1);
            if (coverage == 0) continue;
            int pos = 4*(y*w*scale+x);
            int light = value[(y/scale)*w+x/scale];
            if (light <= 12 || paint[pos+3] < 224) continue;
            float f = 1 + strength*coverage*Math.Min(1, (light-12)/28f);
            for (int c=pos; c<pos+3; ++c)
                paint[c] = (byte)Math.Min(255, (int)(paint[c]*f+.5f));
        }
    }

    // Look for a shadow immediately beside a painted face. Draw the dry
    // brush along its tangent, with short strokes running into the recess.
    void Weather(string region, bool arch)
    {
        bool timber = region is "dd2_forest" or "dd2_farm";
        int stride = w >= 4096 ? 23 : arch ? 10 : 14;
        float nib = arch ? .8f : 1.15f;
        for (int y0=20; y0+stride<h-20; y0+=stride)
        for (int x0=20; x0+stride<w-20; x0+=stride)
        {
            int x = x0+random.Next(stride), y = y0+random.Next(stride);
            int k = y*w+x, v = value[k];
            if (v < 20 || v > 226) continue;
            int step = random.Next(3,10);
            int dx = value[k+step]-value[k-step], dy = value[k+step*w]-value[k-step*w];
            var grad = new Vector2(dx,dy);
            float contrast = grad.Length();
            if (contrast < 8) continue; // blank UV gutters and flat sky
            var normal = grad/contrast;
            var along = Across(normal);
            if (along.X < 0) along = -along;
            Vector2 p = new(x,y);
            int recess = value[(y-(int)MathF.Round(normal.Y*step))*w+x-(int)MathF.Round(normal.X*step)];
            bool edge = recess < .7f*v;
            if (!edge && contrast < 24 && random.Next(4) != 0) continue;
            float pressure = Math.Clamp(contrast/44,.42f,1);
            if (w >= 4096) pressure *= .55f;
            if (edge && (normal.Y > .3f || normal.X > .65f) && random.Next(3) != 0)
            {
                // Broken light-facing stone lips and splinters.
                Vector2 lip = p-normal*step*.32f;
                Stroke(lip,lip+along*Roll(4,14),nib*1.8f,.42f*pressure);
                Stroke(lip-normal*nib,lip-normal*nib+along*Roll(2,7),nib,-.36f*pressure);
                Stroke(lip,lip+normal*Roll(1,4)-along*2,nib,.23f*pressure);
            }
            else if (timber && random.Next(3) != 0)
            {
                var grain = along + normal*Roll(-.13f,.13f);
                var end = p+grain*Roll(8,23);
                Stroke(p,end,1.65f,-.32f*pressure);
                Stroke(p+normal*1.5f,end+normal*2,1.1f,.27f*pressure);
                Stroke(p+normal*4+grain*3,end,1.1f,-.2f*pressure);
            }
            else
            {
                int count = random.Next(2,6);
                float pitch = Roll(2,3.8f);
                Vector2 slant = normal + along*Roll(-.92f,-.22f);
                for (int i=0; i<count; i++)
                {
                    Vector2 basePoint = p + along*(i-count*.5f)*pitch + normal*Roll(-1.5f,1);
                    Stroke(basePoint, basePoint+slant*Roll(3,10), nib*Roll(.9f,1.8f), -.35f*pressure);
                }
                if (region == "dd2_coast")
                    Stroke(p+along*3,p+along*6+normal*3,2.1f,.4f*pressure);
            }
        }
    }

    // Cut plaster, inset mortar and tiny chipped ledges. The broken rim
    // below a split is narrower than its black interior.
    void Split(float weight, params Vector2[] path)
    {
        for (int i=1; i<path.Length; i++)
        {
            var a = path[i-1]; var b = path[i];
            var lip = new Vector2(-.6f,1.15f)*weight;
            Stroke(a+lip,b+lip,weight*.86f,.36f);
            Stroke(a,b,weight*1.55f,-.59f);
            Stroke(b,a,weight*.67f,-.38f);
            weight *= .91f;
        }
    }

    // Deliberately register the detail to this particular UV sheet. Keep
    // the cult markings and printed shapes intact between the fissures.
    void SprawlArch()
    {
        // Broken joint lines in the thin lime plaster either side of the arch.
        foreach (var corner in new Vector2[] {
            new(220,535), new(297,521), new(365,525), new(419,510),
            new(212,577), new(343,560), new(260,631), new(110,700),
            new(144,683), new(227,713), new(123,754), new(239,765),
            new(691,753), new(766,676), new(838,633), new(885,592), new(745,729)})
        {
            var p=corner; var q=p+new Vector2(26,Roll(-3,2));
            Split(1.35f,p,q,q+new Vector2(9,1),q+new Vector2(21,-2));
            Split(1.6f,q,q+new Vector2(1,11),q+new Vector2(-1,15),q+new Vector2(2,22));
            for(int i=0;i<6;i++)
            {
                var chip=q+new Vector2(Roll(-17,5),Roll(-2,8));
                Stroke(chip,chip+new Vector2(-2,3),Roll(.5f,3.8f),i%3==0?.48f:-.56f);
            }
        }
        // Blacksmith's collars and directed edge light on both recessed grilles.
        foreach(int y in new[]{566,621,840,891})
        foreach(int x in new[]{163,175,190})
        {
            Stroke(new(x-4,y),new(x+6,y),7,-.85f);
            Stroke(new(x-3,y-2),new(x+6,y-2),2,.85f);
            Stroke(new(x,y-1),new(x+1,y+1),2,.65f);
            Stroke(new(x-2,y+4),new(x-1,y+21),1.25f,.46f);
        }
        foreach (var p in new Vector2[]{new(94,736),new(187,709),new(215,745),new(77,840),new(256,821)})
        {
            // Folded paper corners, pinned scraps, worn edge and inner border.
            Stroke(p,p+new Vector2(17,-1),2,.68f);
            Stroke(p,p+new Vector2(2,32),1.6f,.63f);
            Stroke(p+new Vector2(1,24),p+new Vector2(9,31),2.6f,-.58f);
            Stroke(p+new Vector2(2,23),p+new Vector2(11,30),1.8f,.59f);
            Stroke(p+new Vector2(3,3),p+new Vector2(16,3),1.4f,-.58f);
        }
        Split(1.7f,new(237,550),new(246,561),new(242,576),new(252,582),new(248,594));
        Split(.9f,new(245,561),new(261,558),new(263,550));
        Split(1.35f,new(337,584),new(324,597),new(332,612),new(324,615),new(318,629));
        Split(1.5f,new(364,515),new(375,532),new(373,546),new(385,562));
        Split(1.35f,new(199,657),new(217,671),new(213,687),new(225,695));
        Split(1.3f,new(123,730),new(139,719),new(137,704),new(154,693),new(161,698));
        Split(1.45f,new(276,795),new(261,785),new(267,764),new(255,755),new(258,745));
        Split(1.4f,new(692,729),new(711,726),new(708,713),new(720,707));
        Split(1.65f,new(874,570),new(859,582),new(865,604),new(856,612),new(846,609));
        Split(1.45f,new(939,673),new(912,675),new(906,662),new(899,658));
        Split(1.25f,new(801,683),new(786,695),new(788,713),new(777,726));
        Split(1.45f,new(915,729),new(920,750),new(911,756),new(909,768));
        // Worn voussoirs and masonry courses.
        foreach (var face in new Vector2[] {
            new(82,464),new(120,464),new(205,475),new(298,457),new(349,479),
            new(107,527),new(53,573),new(92,575),new(116,680),new(71,793),
            new(293,770),new(290,809),new(286,843),new(323,670),new(367,666),
            new(621,676),new(674,771),new(680,834),new(839,543),new(889,525),new(919,776)})
        {
            var start = face+new Vector2(1,1);
            Stroke(start,start+new Vector2(Roll(9,24),Roll(-2,3)),1.6f,.49f);
            Stroke(start,start+new Vector2(1,8),1.2f,.32f);
            var nick = start+new Vector2(10,4);
            Stroke(nick,nick+new Vector2(5,-2),2.6f,-.55f);
            Stroke(nick+Vector2.UnitY,nick+new Vector2(4,1),1.1f,.43f);
        }
        // Nails, folds, torn corners and ink shadow under paper notices.
        foreach (var paper in new Vector2[] {
            new(89,736),new(186,709),new(210,745),new(73,836),new(103,880),
            new(252,820),new(760,767),new(838,730),new(855,699),new(873,813),new(773,913)})
        {
            var pin = paper+new Vector2(4,2);
            Stroke(pin,pin+new Vector2(2,2),3.7f,-.76f);
            Stroke(pin-Vector2.UnitY,pin+Vector2.UnitX,1.5f,.64f);
            Stroke(paper,paper+new Vector2(15,-1),1.3f,.33f);
            Stroke(paper,paper+new Vector2(2,19),1.8f,.37f);
            var tear = paper+new Vector2(0,22);
            Stroke(tear,tear+new Vector2(7,-3),1.8f,-.49f);
            Stroke(tear+Vector2.UnitY,tear+new Vector2(8,-2),.9f,.33f);
        }
        foreach (int x in new[] { 151,163,175,190 })
        {
            Stroke(new(x,563),new(x+2,595),1.5f,.53f);
            Stroke(new(x+2,611),new(x+2,638),1.3f,.49f);
            Stroke(new(x+4,569),new(x+5,625),1.6f,-.46f);
        }
        // Stagger the short, broken rows on the burnt roof.
        for (int row=0; row<5; row++)
        for (int col=0; col<17; col++)
        {
            float x=26+41*col+17*(row%2), y=143+row*19+Roll(-3,3);
            if (x is > 268 and < 340 || random.Next(4)==0) continue;
            Stroke(new(x,y),new(x+Roll(18,42),y+2),2.3f,-.29f);
            Stroke(new(x,y+2),new(x+Roll(8,29),y+4),1.4f,.24f);
            Stroke(new(x,y),new(x+4,y-15),1.5f,-.29f);
        }
    }
}
