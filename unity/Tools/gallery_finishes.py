"""Bake repeatable plaster, limestone and gallery lettering for the four exhibition rooms."""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont

res = Path(__file__).resolve().parents[1] / "Assets/Resources"
out = res/"Prints"
rng = np.random.default_rng(241)

def save_rgb(name, rgb):
    Image.fromarray(np.clip(rgb, 0, 255).astype("uint8")).save(out/(name+".png"))

y, x = np.mgrid[0:512, 0:512]
veins = np.sin(x*.014 + y*.023 + 1.2*np.sin(y*.026))
grain = rng.normal(0, 2.1, x.shape) + veins*2
save_rgb("Stone", np.array([185,175,156])+grain[:,:,None])

y,x = np.mgrid[0:768,0:2304]
nx=x/2304
ny=y/768
lights = np.zeros(x.shape)
for cx in (.18,.5,.82):
    radius=.055+.10*ny
    lights+=24*np.exp(-((nx-cx)/radius)**2-((ny-.28)/.50)**2)
tone=lights-22*ny-15*np.exp(-ny*21)+rng.normal(0,1.3,x.shape)
walls=[(193,185,169),(173,183,176),(176,182,184),(203,186,162),(130,162,142),(163,174,196),(150,190,195),(155,151,180)]
for z,(ko,en) in enumerate(zip(["조형전","디자인전","사진전","공예전","자연사 전시실","건축 모형실","항해 전시실","천문 전시실"],
                                ["SCULPTURE","DESIGN","PHOTOGRAPHY","CRAFT","NATURAL HISTORY","ARCHITECTURE","NAVIGATION","ASTRONOMY"])):
    im=Image.fromarray(np.uint8(np.clip(np.array(walls[z])+tone[:,:,None],0,255)))
    d=ImageDraw.Draw(im)
    def label(pos,s,size):
        f=ImageFont.truetype(str(res/"NotoSansKR-Regular.ttf"),size)
        d.text(pos,s,font=f,fill=(56,55,48),anchor="lt")
    label((505,210),chr(65+z)+"  /  "+en,22)
    label((505,247),ko,51)
    d.line((505,329,705,329),fill=(105,99,84),width=2)
    label((505,354),"상설 전시",19)
    im.save(out/f"Wall{z}.png")
