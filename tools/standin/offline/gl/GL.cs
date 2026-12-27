// A small binding of the OpenGL calls the stand-in makes, under the names Silk.NET gives them (NuGet cannot be reached here).
using System; using System.Runtime.InteropServices; using System.Text;
namespace Silk.NET.OpenGL
{
    public enum GLEnum { NoError = 0, FramebufferComplete = 0x8CD5 }
    public enum TextureUnit { Texture0 = 0x84C0 }
    public enum ShaderType { FragmentShader = 0x8B30, VertexShader = 0x8B31 }
    public enum BufferTargetARB { ArrayBuffer = 0x8892, ElementArrayBuffer = 0x8893 }
    public enum BufferUsageARB { StreamDraw = 0x88E0, StaticDraw = 0x88E4, DynamicDraw = 0x88E8 }
    public enum FramebufferTarget { ReadFramebuffer = 0x8CA8, DrawFramebuffer = 0x8CA9, Framebuffer = 0x8D40 }
    public enum RenderbufferTarget { Renderbuffer = 0x8D41 }
    public enum TextureTarget { Texture2D = 0x0DE1 }
    public enum BlendingFactor { Zero = 0, One = 1, SrcColor = 0x300, OneMinusSrcColor = 0x301, SrcAlpha = 0x302, OneMinusSrcAlpha = 0x303, DstAlpha = 0x304, OneMinusDstAlpha = 0x305, DstColor = 0x306, OneMinusDstColor = 0x307, SrcAlphaSaturate = 0x308 }
    public enum BlendEquationModeEXT { FuncAdd = 0x8006, Min = 0x8007, Max = 0x8008, FuncSubtract = 0x800A, FuncReverseSubtract = 0x800B }
    [Flags] public enum ClearBufferMask { DepthBufferBit = 0x100, StencilBufferBit = 0x400, ColorBufferBit = 0x4000 }
    public enum BlitFramebufferFilter { Nearest = 0x2600, Linear = 0x2601 }
    public enum ClipControlOrigin { LowerLeft = 0x8CA1, UpperLeft = 0x8CA2 }
    public enum ClipControlDepth { NegativeOneToOne = 0x935E, ZeroToOne = 0x935F }
    public enum InternalFormat { Rgb8 = 0x8051, Rgba8 = 0x8058, DepthComponent32f = 0x8CAC, R8 = 0x8229, R16 = 0x822A, R16f = 0x822D, R32f = 0x822E, RG8 = 0x822B, Rgba32f = 0x8814, Rgba16f = 0x881A, Srgb8 = 0x8C41, Srgb8Alpha8 = 0x8C43 }
    public enum TriangleFace { Front = 0x404, Back = 0x405, FrontAndBack = 0x408 }
    public enum DepthFunction { Never = 0x200, Less = 0x201, Equal = 0x202, Lequal = 0x203, Greater = 0x204, Notequal = 0x205, Gequal = 0x206, Always = 0x207 }
    public enum EnableCap { CullFace = 0x0B44, DepthTest = 0x0B71, Blend = 0x0BE2, ScissorTest = 0x0C11, PolygonOffsetFill = 0x8037, FramebufferSrgb = 0x8DB9 }
    public enum PrimitiveType { Points = 0, Lines = 1, LineLoop = 2, LineStrip = 3, Triangles = 4, TriangleStrip = 5, TriangleFan = 6 }
    public enum DrawElementsType { UnsignedByte = 0x1401, UnsignedShort = 0x1403, UnsignedInt = 0x1405 }
    public enum FramebufferAttachment { ColorAttachment0 = 0x8CE0, DepthAttachment = 0x8D00 }
    public enum FrontFaceDirection { CW = 0x900, Ccw = 0x901 }
    public enum ProgramPropertyARB { LinkStatus = 0x8B82, InfoLogLength = 0x8B84 }
    public enum ShaderParameterName { CompileStatus = 0x8B81, InfoLogLength = 0x8B84 }
    public enum PixelFormat { Red = 0x1903, Rgb = 0x1907, Rgba = 0x1908, Bgra = 0x80E1, RG = 0x8227 }
    public enum PixelType { UnsignedByte = 0x1401, UnsignedShort = 0x1403, Float = 0x1406, HalfFloat = 0x140B }
    public enum PixelStoreParameter { UnpackAlignment = 0x0CF5, PackAlignment = 0x0D05 }
    public enum TextureParameterName { TextureMagFilter = 0x2800, TextureMinFilter = 0x2801, TextureWrapS = 0x2802, TextureWrapT = 0x2803, TextureMaxLevel = 0x813D, TextureLodBias = 0x8501 }
    public enum VertexAttribPointerType { Float = 0x1406 }
    public sealed unsafe class GL
    {
        readonly Func<string, nint> find; GL(Func<string, nint> f) => find = f; public static GL GetApi(Func<string, nint> f) => new(f);
        nint P(ref nint slot, string name) { if (slot != 0) return slot; slot = find(name); if (slot == 0) throw new EntryPointNotFoundException(name); return slot; }
        nint a1, a2, a3, a4, a5, a6, a7, a8, a9, b1, b2, b3, b4, b5, b6, b7, b8, b9, c1, c2, c3, c4, c5, c6, c7, c8, c9, d1, d2, d3, d4, d5, d6, d7, d8, d9, e1, e2, e3, e4, e5, e6, e7, e8, e9, f1, f2, f3, f4, f5, f6, f7, f8, f9, g1, g2, g3, g4, g5, g6, g7, g8, g9, h1, h2, h3, h4, h5, h6, h7, h8, h9;
        public void ActiveTexture(TextureUnit u) => ((delegate* unmanaged<uint, void>)P(ref a1, "glActiveTexture"))((uint)u);
        public void AttachShader(uint p, uint s) => ((delegate* unmanaged<uint, uint, void>)P(ref a2, "glAttachShader"))(p, s);
        public void BindBuffer(BufferTargetARB t, uint b) => ((delegate* unmanaged<uint, uint, void>)P(ref a3, "glBindBuffer"))((uint)t, b);
        public void BindFramebuffer(FramebufferTarget t, uint b) => ((delegate* unmanaged<uint, uint, void>)P(ref a4, "glBindFramebuffer"))((uint)t, b);
        public void BindRenderbuffer(RenderbufferTarget t, uint b) => ((delegate* unmanaged<uint, uint, void>)P(ref a5, "glBindRenderbuffer"))((uint)t, b);
        public void BindSampler(uint u, uint s) => ((delegate* unmanaged<uint, uint, void>)P(ref a6, "glBindSampler"))(u, s);
        public void BindTexture(TextureTarget t, uint b) => ((delegate* unmanaged<uint, uint, void>)P(ref a7, "glBindTexture"))((uint)t, b);
        public void BindVertexArray(uint b) => ((delegate* unmanaged<uint, void>)P(ref a8, "glBindVertexArray"))(b);
        public void BlendFuncSeparate(BlendingFactor s, BlendingFactor d, BlendingFactor sa, BlendingFactor da) => ((delegate* unmanaged<uint, uint, uint, uint, void>)P(ref a9, "glBlendFuncSeparate"))((uint)s, (uint)d, (uint)sa, (uint)da);
        public void BlendEquation(BlendEquationModeEXT m) => ((delegate* unmanaged<uint, void>)P(ref h9, "glBlendEquation"))((uint)m);
        public void BlitFramebuffer(int ax, int ay, int bx, int by, int cx, int cy, int dx, int dy, ClearBufferMask m, BlitFramebufferFilter f) => ((delegate* unmanaged<int, int, int, int, int, int, int, int, uint, uint, void>)P(ref b1, "glBlitFramebuffer"))(ax, ay, bx, by, cx, cy, dx, dy, (uint)m, (uint)f);
        public void BufferData(BufferTargetARB t, nuint n, void* p, BufferUsageARB u) => ((delegate* unmanaged<uint, nuint, void*, uint, void>)P(ref b2, "glBufferData"))((uint)t, n, p, (uint)u);
        public GLEnum CheckFramebufferStatus(FramebufferTarget t) => (GLEnum)((delegate* unmanaged<uint, uint>)P(ref b3, "glCheckFramebufferStatus"))((uint)t);
        public void Clear(ClearBufferMask m) => ((delegate* unmanaged<uint, void>)P(ref b4, "glClear"))((uint)m); public void Clear(uint m) => ((delegate* unmanaged<uint, void>)P(ref b4, "glClear"))(m);
        public void ClearColor(float r, float g, float b, float a) => ((delegate* unmanaged<float, float, float, float, void>)P(ref b5, "glClearColor"))(r, g, b, a);
        public void ClearDepth(double d) => ((delegate* unmanaged<double, void>)P(ref b6, "glClearDepth"))(d);
        public void ClipControl(ClipControlOrigin o, ClipControlDepth d) => ((delegate* unmanaged<uint, uint, void>)P(ref b7, "glClipControl"))((uint)o, (uint)d);
        public void ColorMask(bool r, bool g, bool b, bool a) => ((delegate* unmanaged<byte, byte, byte, byte, void>)P(ref b8, "glColorMask"))(B(r), B(g), B(b), B(a)); static byte B(bool v) => (byte)(v ? 1 : 0);
        public void CompileShader(uint s) => ((delegate* unmanaged<uint, void>)P(ref b9, "glCompileShader"))(s);
        public void CompressedTexImage2D(TextureTarget t, int l, InternalFormat f, uint w, uint h, int border, uint n, void* p) => ((delegate* unmanaged<uint, int, uint, int, int, int, int, void*, void>)P(ref c1, "glCompressedTexImage2D"))((uint)t, l, (uint)f, (int)w, (int)h, border, (int)n, p);
        public uint CreateProgram() => ((delegate* unmanaged<uint>)P(ref c2, "glCreateProgram"))();
        public uint CreateShader(ShaderType t) => ((delegate* unmanaged<uint, uint>)P(ref c3, "glCreateShader"))((uint)t);
        public void CullFace(TriangleFace f) => ((delegate* unmanaged<uint, void>)P(ref c4, "glCullFace"))((uint)f);
        public void DeleteBuffer(uint b) => ((delegate* unmanaged<int, uint*, void>)P(ref c5, "glDeleteBuffers"))(1, &b);
        public void DeleteFramebuffer(uint b) => ((delegate* unmanaged<int, uint*, void>)P(ref c6, "glDeleteFramebuffers"))(1, &b);
        public void DeleteRenderbuffer(uint b) => ((delegate* unmanaged<int, uint*, void>)P(ref c7, "glDeleteRenderbuffers"))(1, &b);
        public void DeleteTexture(uint b) => ((delegate* unmanaged<int, uint*, void>)P(ref c8, "glDeleteTextures"))(1, &b);
        public void DeleteVertexArray(uint b) => ((delegate* unmanaged<int, uint*, void>)P(ref c9, "glDeleteVertexArrays"))(1, &b);
        public void DeleteShader(uint s) => ((delegate* unmanaged<uint, void>)P(ref h8, "glDeleteShader"))(s);
        public void DepthFunc(DepthFunction f) => ((delegate* unmanaged<uint, void>)P(ref d1, "glDepthFunc"))((uint)f);
        public void DepthMask(bool v) => ((delegate* unmanaged<byte, void>)P(ref d2, "glDepthMask"))(B(v));
        public void Disable(EnableCap c) => ((delegate* unmanaged<uint, void>)P(ref d3, "glDisable"))((uint)c);
        public void DisableVertexAttribArray(uint i) => ((delegate* unmanaged<uint, void>)P(ref d4, "glDisableVertexAttribArray"))(i);
        public void DrawArrays(PrimitiveType m, int first, uint n) => ((delegate* unmanaged<uint, int, int, void>)P(ref d5, "glDrawArrays"))((uint)m, first, (int)n);
        public void DrawElements(PrimitiveType m, uint n, DrawElementsType t, void* p) => ((delegate* unmanaged<uint, int, uint, void*, void>)P(ref d6, "glDrawElements"))((uint)m, (int)n, (uint)t, p);
        public void Enable(EnableCap c) => ((delegate* unmanaged<uint, void>)P(ref d7, "glEnable"))((uint)c);
        public void EnableVertexAttribArray(uint i) => ((delegate* unmanaged<uint, void>)P(ref d8, "glEnableVertexAttribArray"))(i);
        public void Finish() => ((delegate* unmanaged<void>)P(ref d9, "glFinish"))();
        public void FramebufferRenderbuffer(FramebufferTarget t, FramebufferAttachment a, RenderbufferTarget r, uint b) => ((delegate* unmanaged<uint, uint, uint, uint, void>)P(ref e1, "glFramebufferRenderbuffer"))((uint)t, (uint)a, (uint)r, b);
        public void FramebufferTexture2D(FramebufferTarget t, FramebufferAttachment a, TextureTarget x, uint b, int l) => ((delegate* unmanaged<uint, uint, uint, uint, int, void>)P(ref e2, "glFramebufferTexture2D"))((uint)t, (uint)a, (uint)x, b, l);
        public void FrontFace(FrontFaceDirection d) => ((delegate* unmanaged<uint, void>)P(ref e3, "glFrontFace"))((uint)d);
        uint Gen(ref nint slot, string name) { uint v; ((delegate* unmanaged<int, uint*, void>)P(ref slot, name))(1, &v); return v; }
        public uint GenBuffer() => Gen(ref e4, "glGenBuffers"); public uint GenFramebuffer() => Gen(ref e5, "glGenFramebuffers"); public uint GenRenderbuffer() => Gen(ref e6, "glGenRenderbuffers"); public uint GenSampler() => Gen(ref e7, "glGenSamplers"); public uint GenTexture() => Gen(ref e8, "glGenTextures"); public uint GenVertexArray() => Gen(ref e9, "glGenVertexArrays");
        public void GenerateMipmap(TextureTarget t) => ((delegate* unmanaged<uint, void>)P(ref f1, "glGenerateMipmap"))((uint)t);
        public GLEnum GetError() => (GLEnum)((delegate* unmanaged<uint>)P(ref f2, "glGetError"))();
        int Get(ref nint slot, string name, uint o, uint what) { int v; ((delegate* unmanaged<uint, uint, int*, void>)P(ref slot, name))(o, what, &v); return v; }
        public int GetProgram(uint p, ProgramPropertyARB w) => Get(ref f3, "glGetProgramiv", p, (uint)w); public int GetShader(uint s, ShaderParameterName w) => Get(ref f4, "glGetShaderiv", s, (uint)w);
        string Said(ref nint slot, string name, uint o) { var b = new byte[16384]; int n; fixed (byte* p = b) ((delegate* unmanaged<uint, int, int*, byte*, void>)P(ref slot, name))(o, b.Length, &n, p); return Encoding.UTF8.GetString(b, 0, Math.Max(0, n)); }
        public string GetProgramInfoLog(uint p) => Said(ref f5, "glGetProgramInfoLog", p); public string GetShaderInfoLog(uint s) => Said(ref f6, "glGetShaderInfoLog", s);
        public void GetTexImage(TextureTarget t, int l, PixelFormat f, PixelType y, void* p) => ((delegate* unmanaged<uint, int, uint, uint, void*, void>)P(ref f7, "glGetTexImage"))((uint)t, l, (uint)f, (uint)y, p);
        public int GetUniformLocation(uint p, string n) { var b = Encoding.UTF8.GetBytes(n + "\0"); fixed (byte* s = b) return ((delegate* unmanaged<uint, byte*, int>)P(ref f8, "glGetUniformLocation"))(p, s); }
        public void LinkProgram(uint p) => ((delegate* unmanaged<uint, void>)P(ref f9, "glLinkProgram"))(p);
        public void PixelStore(PixelStoreParameter n, int v) => ((delegate* unmanaged<uint, int, void>)P(ref g1, "glPixelStorei"))((uint)n, v);
        public void PolygonOffset(float f, float u) => ((delegate* unmanaged<float, float, void>)P(ref g2, "glPolygonOffset"))(f, u);
        public void ReadPixels(int x, int y, uint w, uint h, PixelFormat f, PixelType t, void* p) => ((delegate* unmanaged<int, int, int, int, uint, uint, void*, void>)P(ref g3, "glReadPixels"))(x, y, (int)w, (int)h, (uint)f, (uint)t, p);
        public void RenderbufferStorage(RenderbufferTarget t, InternalFormat f, uint w, uint h) => ((delegate* unmanaged<uint, uint, int, int, void>)P(ref g4, "glRenderbufferStorage"))((uint)t, (uint)f, (int)w, (int)h);
        public void SamplerParameter(uint s, GLEnum n, int v) => ((delegate* unmanaged<uint, uint, int, void>)P(ref g5, "glSamplerParameteri"))(s, (uint)n, v);
        public void Scissor(int x, int y, uint w, uint h) => ((delegate* unmanaged<int, int, int, int, void>)P(ref h7, "glScissor"))(x, y, (int)w, (int)h);
        public void ShaderSource(uint s, string text) { var b = Encoding.UTF8.GetBytes(text); fixed (byte* p = b) { byte* q = p; int n = b.Length; ((delegate* unmanaged<uint, int, byte**, int*, void>)P(ref g6, "glShaderSource"))(s, 1, &q, &n); } }
        public void TexImage2D(TextureTarget t, int l, InternalFormat i, uint w, uint h, int border, PixelFormat f, PixelType y, void* p) => ((delegate* unmanaged<uint, int, int, int, int, int, uint, uint, void*, void>)P(ref g7, "glTexImage2D"))((uint)t, l, (int)i, (int)w, (int)h, border, (uint)f, (uint)y, p);
        public void TexParameter(TextureTarget t, TextureParameterName n, float v) => ((delegate* unmanaged<uint, uint, float, void>)P(ref g8, "glTexParameterf"))((uint)t, (uint)n, v); public void TexParameter(TextureTarget t, TextureParameterName n, int v) => ((delegate* unmanaged<uint, uint, int, void>)P(ref g9, "glTexParameteri"))((uint)t, (uint)n, v);
        public void TexParameterI(TextureTarget t, TextureParameterName n, int* v) => ((delegate* unmanaged<uint, uint, int*, void>)P(ref h1, "glTexParameteriv"))((uint)t, (uint)n, v); public void TexParameterI(TextureTarget t, TextureParameterName n, ReadOnlySpan<int> v) { fixed (int* p = v) TexParameterI(t, n, p); }
        public void TexSubImage2D(TextureTarget t, int l, int x, int y, uint w, uint h, PixelFormat f, PixelType k, void* p) => ((delegate* unmanaged<uint, int, int, int, int, int, uint, uint, void*, void>)P(ref h2, "glTexSubImage2D"))((uint)t, l, x, y, (int)w, (int)h, (uint)f, (uint)k, p);
        nint u1f, u1i, u4f, u4v, um4, up, va4, vap, vp;
        public void Uniform1(int l, float v) => ((delegate* unmanaged<int, float, void>)P(ref u1f, "glUniform1f"))(l, v); public void Uniform1(int l, int v) => ((delegate* unmanaged<int, int, void>)P(ref u1i, "glUniform1i"))(l, v);
        public void Uniform4(int l, float x, float y, float z, float w) => ((delegate* unmanaged<int, float, float, float, float, void>)P(ref u4f, "glUniform4f"))(l, x, y, z, w); public void Uniform4(int l, uint n, float* v) => ((delegate* unmanaged<int, int, float*, void>)P(ref u4v, "glUniform4fv"))(l, (int)n, v); public void Uniform4(int l, uint n, ReadOnlySpan<float> v) { fixed (float* p = v) Uniform4(l, n, p); } public void Uniform4(int l, uint n, in float v) { fixed (float* p = &v) Uniform4(l, n, p); }
        public void UniformMatrix4(int l, uint n, bool t, float* v) => ((delegate* unmanaged<int, int, byte, float*, void>)P(ref um4, "glUniformMatrix4fv"))(l, (int)n, B(t), v);
        public void UseProgram(uint p) => ((delegate* unmanaged<uint, void>)P(ref up, "glUseProgram"))(p);
        public void VertexAttrib4(uint i, float x, float y, float z, float w) => ((delegate* unmanaged<uint, float, float, float, float, void>)P(ref va4, "glVertexAttrib4f"))(i, x, y, z, w);
        public void VertexAttribPointer(uint i, int n, VertexAttribPointerType t, bool norm, uint stride, void* p) => ((delegate* unmanaged<uint, int, uint, byte, int, void*, void>)P(ref vap, "glVertexAttribPointer"))(i, n, (uint)t, B(norm), (int)stride, p);
        public void Viewport(int x, int y, uint w, uint h) => ((delegate* unmanaged<int, int, int, int, void>)P(ref vp, "glViewport"))(x, y, (int)w, (int)h);
    }
}
