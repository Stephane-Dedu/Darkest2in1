"""One local file in, one private project folder out."""
import argparse,os,sys,hashlib,base64,json,html
from pathlib import Path
from datetime import datetime
from places import home,ART,OUTPUT as output
def viewer(glb):
    libs=ART/'SwinePrince-Pilot/source/viewer'
    template=(home/'preview.html').read_text('utf-8')
    data=base64.b64encode(glb.read_bytes()).decode('ascii')
    values={'JS':(libs/'engine.min.js').read_text('utf-8'),
            'LICENSE':(libs/'LICENSE-three.txt').read_text('utf-8'),
            'TITLE':html.escape(glb.stem),'BINARY':data}
    for key,value in values.items():
        template=template.replace('%%'+key+'%%',value)
    glb.with_suffix('.html').write_text(template,encoding='utf-8')

def build(source,quick,thickness,back='mirror'):
    from relief import prepare,condition,surface,save_glb,paint,np
    if not .25<=thickness<=1.65:raise ValueError("Thickness should be between .25 and 1.65.")
    pieces=source.with_suffix('.parts.json')
    if pieces.exists():return build_parts(source,pieces,back)
    art=prepare(source)
    model_input=condition(art)
    identity=hashlib.sha256(model_input.tobytes()).hexdigest()
    folder=output/(source.stem+'-'+datetime.now().strftime('%Y%m%d-%H%M%S-%f'))
    folder.mkdir(parents=True)
    cloud=None
    if not quick:
        cache=output/'.cache'
        cache.mkdir(exist_ok=True)
        record=cache/(identity+'.npy')
        if record.exists():
            print("Reusing local depth.")
            cloud=np.load(record,allow_pickle=False)
        else:
            print("Estimating volume locally. First run takes longer.",flush=True)
            from depth import predict
            cloud=predict(model_input)
            np.save(record,cloud)
    print("Constructing the mesh and embedding paint.",flush=True)
    p,f,uv,shade=surface(art,cloud,thickness)
    glb=folder/'Study.glb'
    save_glb(glb,p,f,uv,shade,paint(art,back))
    viewer(glb)
    report=dict(method='quick' if quick else 'TripoSR',thickness=thickness,back=back,
                vertices=len(p),triangles=len(f),watertight=True,source=source.name)
    (folder/'info.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
    print(report)
    print(glb,flush=True)
    return glb

def build_parts(source,pieces,back):
    """A figure whose pieces are listed beside it, see parts.py. No depth estimate needed."""
    from PIL import Image
    from parts import assemble
    from relief import save_glb,png
    print("Building from the list of pieces.",flush=True)
    with Image.open(source) as src:art=src.convert('RGBA')
    p,f,uv,shade,atlas=assemble(art,json.loads(pieces.read_text('utf-8')),back=back)
    folder=output/(source.stem+'-'+datetime.now().strftime('%Y%m%d-%H%M%S-%f'))
    folder.mkdir(parents=True)
    glb=folder/(source.stem+'.glb')
    save_glb(glb,p,f,uv,shade,png(atlas))
    viewer(glb)
    report=dict(method='pieces',back=back,vertices=len(p),triangles=len(f),watertight=True,source=source.name)
    (folder/'info.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
    print(report)
    print(glb,flush=True)
    return glb

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('images',nargs='*',type=Path)
    parser.add_argument('--quick',action='store_true',help='Use silhouette depth without neural inference')
    parser.add_argument('--thickness',type=float,default=1.)
    parser.add_argument('--back',choices=['mirror','plain'],default='mirror',
                        help='Reverse side: the drawing mirrored, or its skin without a face')
    parser.add_argument('--open',action='store_true',help='Open the local preview on success')
    cli=parser.parse_args()
    if not cli.images:
        from tkinter import Tk,filedialog
        root=Tk();root.withdraw()
        cli.images=[Path(p) for p in filedialog.askopenfilenames(title='Choose a cutout on transparency or white',filetypes=[('Artwork','*.png *.webp *.jpg *.jpeg')])]
        root.destroy()
    errors=0
    for image in cli.images:
        try:
            print('Reading',image.name,flush=True)
            glb=build(image,cli.quick,cli.thickness,cli.back)
            if cli.open:os.startfile(str(glb.with_suffix('.html')))
        except Exception as exc:
            print(f"Could not convert {image.name}. {type(exc).__name__} {exc}",file=sys.stderr)
            errors+=1
    return int(errors>0)

if __name__=='__main__':sys.exit(main())
