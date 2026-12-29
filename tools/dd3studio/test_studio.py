"""Checks without private files: python test_studio.py"""
import io,struct,tempfile,unittest
from pathlib import Path
import numpy as np
from PIL import Image,ImageDraw
from figure import CLIPS,bind,pack,save_bin
from relief import solid,sheet
from spine import Curve,atlas,region_picture

def blob():
    im=Image.new('RGBA',(160,200));d=ImageDraw.Draw(im)
    d.ellipse((20,20,140,180),fill=(170,80,75,255),outline=(12,5,14,255),width=7);return im

class Studio(unittest.TestCase):
    def test_a_drawing_becomes_a_closed_volume_inside_its_sheet(self):
        p,f,uv,shade=solid(blob(),resolution=60)
        self.assertEqual(f.max()+1,len(p));self.assertEqual(len(p),len(uv))
        self.assertTrue(0<=uv.min() and uv.max()<=1);self.assertGreater(np.ptp(p[:,2]),15)
        self.assertEqual(sheet(blob()).shape,(200,320,3))
    def test_a_board_keeps_its_thickness(self):
        p,*_=solid(blob(),resolution=60,slab=(4,2))
        self.assertLess(np.ptp(p[:,2]),10)
    def test_points_follow_the_flat_mesh(self):
        uv=np.array([[0,0],[10,0],[10,10],[0,10.]]);tri=np.array([[0,1,2],[2,3,0]])
        q=np.array([[2,1],[1,8],[5,5],[10.5,4]]);i,w=bind(q,uv,tri)
        np.testing.assert_allclose((uv[i]*w[:,:,None]).sum(1),q,atol=1e-6)
    def test_the_file_has_the_length_the_mod_asks_for(self):
        n,t=5,3
        with tempfile.TemporaryDirectory() as d:
            save_bin(Path(d)/'a.bin',np.random.rand(n,2),np.array([[0,1,2]]*t),np.zeros((13,n,3),'<f4'));raw=(Path(d)/'a.bin').read_bytes()
        self.assertEqual(struct.unpack('<4sIIII',raw[:20]),(b'DD3P',1,n,t,13));self.assertEqual(len(raw),20+n*41*4+t*6)
    def test_sheets_do_not_overlap(self):
        a=[np.full((h,w,3),i+1,'uint8') for i,(h,w) in enumerate([(900,1500),(700,900),(500,1200),(60,40)])]
        out,uv=pack(a,[np.array([[.01,.01],[.99,.99]])]*4)
        for i,u in enumerate(uv):
            x,y=(u*2048).astype(int).T;self.assertTrue((out[y,x]==i+1).all())
    def test_a_turned_part_comes_back_upright(self):
        r=atlas('\na.png\nsize: 9,9\nformat: x\npart\n  rotate: true\n  xy: 1, 2\n  size: 3, 5\n')['part']
        page=np.zeros((9,9,4),'uint8');up=np.arange(60).reshape(5,3,4).astype('uint8')
        page[2:5,1:6]=np.asarray(Image.fromarray(up).transpose(Image.Transpose.ROTATE_90))
        np.testing.assert_array_equal(np.asarray(region_picture(Image.fromarray(page),r)),up)
    def test_the_previews_use_only_the_thirteen_poses(self):
        self.assertTrue(all(0<=k<13 for c in CLIPS.values() for _,k in c));self.assertEqual(Curve(2).at(0,.25),.25)

if __name__=='__main__':unittest.main()
