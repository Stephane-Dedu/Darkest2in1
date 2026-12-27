# packages.py : wraps the libraries setup.sh has built as NuGet packages of the names and versions the project files ask for, in /home/user/nuget-feed.
# Only for a machine that cannot reach api.nuget.org. They are built from their official sources, except where a note says otherwise.
import os, subprocess, zipfile
OUT, B, REF = '/home/user/nuget-feed', '/home/user/nuget-src/build', '/home/user/nuget-src/netfx'
say = lambda *a: subprocess.run(a, capture_output=True, text=True, check=True).stdout.strip()
SDK = os.path.join(os.path.dirname(os.path.realpath(say('which', 'dotnet'))), 'sdk', say('dotnet', '--version'))
KINDS = ''.join(f'<Default Extension="{e}" ContentType="application/octet" />' for e in ('nuspec', 'dll', 'so', 'targets', 'props', 'cs', '_'))
FROM_SOURCE = 'built from its official source on this machine'


def pkg(name, version, files, note=FROM_SOURCE):
    """files: (path in the package, a file here or 'text:' and the text)."""
    with zipfile.ZipFile(f'{OUT}/{name}.{version}.nupkg', 'w', zipfile.ZIP_DEFLATED) as z:
        z.writestr(f'{name}.nuspec', '<?xml version="1.0" encoding="utf-8"?><package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd">'
                   f'<metadata><id>{name}</id><version>{version}</version><authors>local</authors><description>{note}</description></metadata></package>')
        z.writestr('[Content_Types].xml', f'<?xml version="1.0" encoding="utf-8"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">{KINDS}</Types>')
        for path, src in files:
            if src.startswith('text:'): z.writestr(path, src[5:])
            else: z.write(src, path)
    print('packed', name, version)


dll = lambda folder, name: f'{B}/{folder}/bin/Release/net8.0/{name}.dll'
lib = lambda folder, name: (f'lib/net8.0/{name}.dll', dll(folder, name))
nothing = [('lib/netstandard1.0/_._', 'text:')]
os.makedirs(OUT, exist_ok=True)
for v in ('0.11.5', '0.11.6'): pkg('Mono.Cecil', v, [lib('cecil', 'Mono.Cecil'), lib('rocks', 'Mono.Cecil.Rocks')])
pkg('StbImageSharp', '2.30.15', [lib('stbi', 'StbImageSharp')])
pkg('StbImageWriteSharp', '1.16.7', [lib('stbw', 'StbImageWriteSharp')])
pkg('FreeTypeSharp', '3.0.0', [lib('ft', 'FreeTypeSharp'), ('runtimes/linux-x64/native/libfreetype.so', os.path.realpath('/usr/lib/x86_64-linux-gnu/libfreetype.so.6'))])
pkg('AssetsTools.NET', '3.0.6', [lib('atools', 'AssetsTools.NET')])
pkg('Silk.NET.OpenGL', '2.22.0', [lib('gl', 'Silk.NET.OpenGL')], 'gl/GL.cs: a small binding of the calls the stand-in makes')
for v in ('13.0.2', '13.0.3'): pkg('Newtonsoft.Json', v, [('lib/netstandard2.0/Newtonsoft.Json.dll', '/home/user/refs/managed/Newtonsoft.Json.dll')], 'the library the game itself brings')
pkg('NETStandard.Library', '2.0.3', nothing + [
    ('build/netstandard2.0/ref/netstandard.dll', SDK + '/ref/netstandard.dll'),
    ('build/netstandard2.0/NETStandard.Library.targets', 'text:<Project><ItemGroup><Reference Include="$(MSBuildThisFileDirectory)ref/netstandard.dll"><Private>false</Private><Visible>false</Visible></Reference></ItemGroup></Project>')],
    "the .NET SDK's own reference of .NET Standard 2.0")
pkg('Microsoft.NETFramework.ReferenceAssemblies', '1.0.3', [
    ('build/Microsoft.NETFramework.ReferenceAssemblies.targets', 'text:<Project><PropertyGroup Condition="\'$(TargetFrameworkIdentifier)\' == \'.NETFramework\'">'
     f'<TargetFrameworkRootPath>{REF}</TargetFrameworkRootPath><FrameworkPathOverride>{REF}/.NETFramework/v4.7.2</FrameworkPathOverride><EnableFrameworkPathOverride>true</EnableFrameworkPathOverride></PropertyGroup></Project>')],
    "Mono's reference assemblies of .NET Framework 4.7.2")
pkg('xunit', '2.5.3', [lib('xassert', 'xunit.assert'), lib('runner', 'xunit.core')], "xunit's own assertions, with runner/Runner.cs")
pkg('Microsoft.NET.Test.Sdk', '17.8.0', nothing + [
    ('build/Microsoft.NET.Test.Sdk.props', 'text:<Project><PropertyGroup><OutputType>Exe</OutputType><GenerateProgramFile>false</GenerateProgramFile></PropertyGroup></Project>'),
    ('build/Microsoft.NET.Test.Sdk.targets', 'text:<Project><ItemGroup><Compile Include="$(MSBuildThisFileDirectory)Entry.cs" Visible="false" /></ItemGroup></Project>'),
    ('build/Entry.cs', 'text:static class LocalTestEntry { static int Main(string[] a) => Xunit.Local.Runner.Run(typeof(LocalTestEntry).Assembly, a); }')], 'starts the small runner')
pkg('xunit.runner.visualstudio', '2.5.3', nothing, 'empty here')
pkg('coverlet.collector', '6.0.0', nothing, 'empty here')
