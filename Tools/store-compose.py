#!/usr/bin/env python3
"""The store screenshots: headline over raw renders from Tools/store-shot.cs, boards framed over a dimmed scene.

    python3 Tools/store-compose.py <raw folder> iphone|ipad|play <out folder>

The raw folder holds engines, town, night (world only) and story, works, rank, send, depot, dialog (__HUD__ true; turn the
camera's post-processing off for the boards) as PNG at 2868x1320, 2752x2064 or 1920x1080.
"""
import sys, os
from PIL import Image, ImageDraw, ImageFont, ImageFilter
F=os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),"Assets/Resources/Fonts/BarlowCondensed-Bold.ttf")
GOLD=(255,201,64); PAPER=(255,246,226); INK=(20,13,8); NAVY=(17,23,36)
SHOTS=[("engines","Run your own *Wild West railroad*","world"),("story","A *new story* every two weeks","full"),("town","Build a booming *frontier town*","world"),
 ("works","Make the goods *each chapter needs*","board"),("rank","A fresh race for 1st *every 3 days*","board"),("send","Haul *cattle, coal, timber* and gold","board"),
 ("depot","Collect *steam locomotives* and streamliners","board"),("dialog","Meet the *people of the frontier*","full"),("night","Watch the *lamps glow* after dark","world")]
def runs(t):
    out=[]; g=False
    for p in t.split("*"):
        if p: out.append((p,g))
        g=not g
    return out
def head(im,text,H,W,y):
    d=ImageDraw.Draw(im); r=runs(text); size=int(H*HS); f=ImageFont.truetype(F,size)
    while sum(d.textlength(p,font=f) for p,_ in r)>W*.93: size-=2; f=ImageFont.truetype(F,size)
    x=(W-sum(d.textlength(p,font=f) for p,_ in r))/2; k=max(3,size//14)
    a,b=f.getmetrics(); yy=y-(a+b)/2
    for p,g in r:
        d.text((x,yy+size*.05),p,font=f,fill=INK,stroke_width=k,stroke_fill=INK)
        d.text((x,yy),p,font=f,fill=GOLD if g else PAPER,stroke_width=k,stroke_fill=INK); x+=d.textlength(p,font=f)
def shade(im,h,a=225):
    W,H=im.size; g=Image.new("L",(1,H),0)
    for y in range(int(h)): g.putpixel((0,y),int(a*(1-y/h)**1.15))
    im.paste(Image.new("RGB",(W,H),INK),(0,0),g.resize((W,H)))
BOX={"iphone":(.0645,.126,.9355,.964),"ipad":(.006,.2395,.994,.8235),"play":(.006,.155,.994,.932)}
raw,dev,out=sys.argv[1:4]; HS={"iphone":.112,"ipad":.082,"play":.105}[dev]
os.makedirs(out,exist_ok=True)
for n,(k,t,mode) in enumerate(SHOTS,1):
    if dev=="play" and n==9: break
    im=Image.open(raw+"/"+k+".png").convert("RGB"); W,H=im.size
    if mode=="board":
        bx=BOX[dev]; b=im.crop((int(bx[0]*W),int(bx[1]*H),int(bx[2]*W),int(bx[3]*H)))
        bg=Image.open(raw+"/"+("town" if k in("works","rank") else "engines")+".png").convert("RGB")
        if dev!="ipad": bg=bg.filter(ImageFilter.GaussianBlur(H*.008))
        bg=Image.blend(bg,Image.new("RGB",(W,H),NAVY),.45)
        top=H*(.205 if dev!="ipad" else .17); room=H*.965-top; s=min(W*.965/b.width,room/b.height); b=b.resize((int(b.width*s),int(b.height*s)),Image.LANCZOS)
        x=(W-b.width)//2; y=int(top+(room-b.height)/2) if dev=="ipad" else int(top)
        m=Image.new("L",b.size,0); ImageDraw.Draw(m).rounded_rectangle((0,0,b.width-1,b.height-1),radius=int(b.height*.03),fill=255)
        sh=Image.new("L",(W,H),0); ImageDraw.Draw(sh).rounded_rectangle((x-6,y+int(H*.012),x+b.width+6,y+b.height+int(H*.022)),radius=int(b.height*.035),fill=190)
        bg.paste(Image.new("RGB",(W,H),(5,6,10)),(0,0),sh.filter(ImageFilter.GaussianBlur(H*.012))); bg.paste(b,(x,y),m); im=bg
        shade(im,H*.24); head(im,t,H,W,H*(.105 if dev!="ipad" else .095))
    else:
        shade(im,H*(.34 if mode=="full" else .24),225 if mode=="full" else 130); head(im,t,H,W,H*(.105 if dev!="ipad" else .095))
    im.save(f"{out}/{n}_{k}.jpg",quality=93,subsampling=0)
