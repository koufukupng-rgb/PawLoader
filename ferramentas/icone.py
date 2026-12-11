import math
from PIL import Image, ImageDraw, ImageFont, ImageFilter
S=1024
def grad(w,h,c1,c2):
    g=Image.new('RGBA',(w,h))
    d=ImageDraw.Draw(g)
    for y in range(h):
        t=y/(h-1); d.line([(0,y),(w,y)],fill=tuple(int(c1[i]+(c2[i]-c1[i])*t) for i in range(3))+(255,))
    return g
img=Image.new('RGBA',(S,S),(0,0,0,0))
mask=Image.new('L',(S,S),0); m=ImageDraw.Draw(mask)
# almofada principal: hexágono do C# (pontas em cima e embaixo), arredondado
cx,cy,r=512,640,300
pts=[(cx+r*math.cos(math.radians(90+60*i)), cy+r*math.sin(math.radians(90+60*i))) for i in range(6)]
m.polygon(pts,fill=255)
mask=mask.filter(ImageFilter.GaussianBlur(18)).point(lambda v:255 if v>128 else 0)
# dedinhos
toes=[(210,330,100,125,-25),(395,190,105,130,-8),(629,190,105,130,8),(814,330,100,125,25)]
tm=Image.new('L',(S,S),0)
for x,y,rx,ry,ang in toes:
    t=Image.new('L',(S,S),0); ImageDraw.Draw(t).ellipse([x-rx,y-ry,x+rx,y+ry],fill=255)
    t=t.rotate(-ang,center=(x,y)); tm=Image.composite(t,tm,t)
full=Image.composite(Image.new('L',(S,S),255),tm,mask)
# sombra
sh=full.filter(ImageFilter.GaussianBlur(22))
shadow=Image.new('RGBA',(S,S),(30,0,40,0)); shadow.putalpha(sh.point(lambda v:int(v*0.45)))
img.alpha_composite(shadow,(0,14))
g=grad(S,S,(178,96,214),(92,33,122))
img.alpha_composite(Image.composite(g,Image.new('RGBA',(S,S),(0,0,0,0)),full))
# brilho leve no topo de cada parte
hl=Image.new('RGBA',(S,S),(0,0,0,0)); hd=ImageDraw.Draw(hl)
for x,y,rx,ry,ang in toes: hd.ellipse([x-rx*0.55,y-ry*0.75,x+rx*0.25,y-ry*0.15],fill=(255,255,255,55))
img.alpha_composite(Image.composite(hl,Image.new('RGBA',(S,S),(0,0,0,0)),full))
# texto C#
d=ImageDraw.Draw(img)
f=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf',250)
txt='C#'; bb=d.textbbox((0,0),txt,font=f)
d.text((cx-(bb[2]-bb[0])/2-bb[0], cy-(bb[3]-bb[1])/2-bb[1]+5),txt,font=f,fill=(255,255,255,255))
img.save('/tmp/icone/pawloader-1024.png')
for s in (256,128,64): img.resize((s,s),Image.LANCZOS).save(f'/tmp/icone/pawloader-{s}.png')
img.resize((256,256),Image.LANCZOS).save('/tmp/icone/pawloader.ico',sizes=[(16,16),(24,24),(32,32),(48,48),(64,64),(128,128),(256,256)])
