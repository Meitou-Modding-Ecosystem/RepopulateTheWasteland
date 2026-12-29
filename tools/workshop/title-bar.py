from PIL import Image, ImageDraw, ImageFont
S=4
TITLE,SUB="REPOPULATE THE WASTELAND","A MEITOU MOD FOR KENSHI"
TS,SS=17,8          # font sizes in output px
TT,ST=2.0,2.4       # letter tracking in output px
ft=ImageFont.truetype("/usr/share/fonts/truetype/liberation/LiberationSerif-Bold.ttf",TS*S)
fs=ImageFont.truetype("/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf",SS*S)
probe=ImageDraw.Draw(Image.new("L",(1,1)))
def width(text,font,track): return sum(probe.textlength(c,font=font)+track for c in text)-track
def spaced(d,x,y,text,font,fill,track):
    for ch in text:
        d.text((x,y),ch,font=font,fill=fill); x+=d.textlength(ch,font=font)+track
tw=width(TITLE,ft,TT*S); sw=width(SUB,fs,ST*S)
padx,pady=12*S,7*S
ly=pady+int(TS*S*1.12)
W=int(max(tw,sw)+2*padx); H=int(ly+3*S+SS*S*1.3+pady)
img=Image.new("RGBA",(W,H),(0,0,0,0)); d=ImageDraw.Draw(img)
d.rounded_rectangle((0,0,W-1,H-1),radius=5*S,fill=(18,14,10,195),outline=(150,98,52,210),width=S)
d.rectangle((5*S,pady,6.5*S,H-pady),fill=(196,120,54,255))
spaced(d,padx,pady-2*S,TITLE,ft,(232,220,196,255),TT*S)
d.line((padx,ly,padx+tw,ly),fill=(150,98,52,220),width=S)
spaced(d,padx,ly+3*S,SUB,fs,(196,170,130,255),ST*S)
img=img.resize((W//S,H//S),Image.LANCZOS); img.save("/tmp/clip/title-bar.png"); print(img.size)
