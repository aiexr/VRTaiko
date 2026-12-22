"""Author Matsuri's sprite sheets and sound bank. Requires Pillow, rsvg-convert and ffmpeg.
The game uses the checked-in output. Source drawings live in art/. All audio is synthesized.
"""
from math import cos, exp, sin, tau
from pathlib import Path
from random import Random
from array import array
import subprocess

from PIL import Image, ImageDraw, ImageFont

root = Path(__file__).resolve().parent
skin = root / 'Skin/System/Matsuri'
graphics = skin / 'Graphics'
game = graphics / '5_Game'
notes = game / 'Notes Skin (Taiko)/1'
ink, pearl, flame, surf, sun = '#213f50', '#fff5d6', '#ff543e', '#29d8ef', '#ffc660'
s = 3


def sheet(w, h, color=None):
    global image, pen
    image = Image.new('RGBA', (w*s, h*s), color)
    pen = ImageDraw.Draw(image)


def save(name):
    name.parent.mkdir(parents=True, exist_ok=True)
    image.resize((image.width//s, image.height//s), Image.Resampling.LANCZOS).save(name)


def points(xy):
    return [round(i*s) for i in xy]


def disk(x, y, r, color, ry=None):
    h = r if ry is None else ry
    pen.ellipse(points([x-r, y-h, x+r, y+h]), fill=color)


def box(x, y, w, h, color, radius=0):
    pen.rounded_rectangle(points([x, y, x+w, y+h]), radius*s, fill=color)


def line(xy, color, width):
    pen.line(points(xy), color, round(width*s), joint='curve')


def polygon(xy, color):
    pen.polygon(points(xy), fill=color)


def label(x, y, value, size, color, outline=0):
    font = ImageFont.truetype(str(skin/'RussoOne-Regular.ttf'), size*s)
    pen.text(points([x, y]), value, anchor='mm', fill=color, font=font,
             stroke_width=outline*s, stroke_fill=ink)


def art():
    for title in ('Rooftop', 'Express', 'Undertow'):
        subprocess.run(['rsvg-convert','-w','384',str(root/'art'/(title+'.svg')),
                        '-o',str(root/'covers'/(title+'.png'))], check=True)
    for name, width in [('Festival',1280), ('Gauge',810), ('Record',384), ('Crate',480), ('Heart',96)]:
        output = graphics / ('1_Title/Background.png' if name == 'Festival' else name+'.png')
        output.parent.mkdir(parents=True, exist_ok=True)
        subprocess.run(['rsvg-convert','-w',str(width),str(root/'art'/(name+'.svg')),
                        '-o',str(output)], check=True)


def interface():
    sheet(540,420)
    polygon([0,0,539,0,539,392,510,419,0,419], '#092839f5')
    box(0,0,7,420,'#ff663d')
    save(graphics/'Panel.png')
    for key,c in [('Focus','#fc6438'),('Row','#15384b')]:
        sheet(540,74)
        polygon([0,4,539,4,539,54,522,69,0,69],c)
        if key=='Focus':
            box(0,4,7,65,pearl)
            polygon([501,24,517,36,501,48],pearl)
        save(graphics/(key+'.png'))
    for name,c in [('Tile_Black','#000000'),('Light','#ffffff')]:
        sheet(64,64,c)
        save(graphics/(name+'.png'))
    for key, size in [('Console_Font', 13), ('Console_Font_Small', 11)]:
        sheet(512, 320)
        for region,c in enumerate([pearl,flame,surf]):
            for i in range(95):
                label(region//2*256 + i%16*16 + 8, region%2*160 + i//16*20 + 10, chr(i+32), size, c)
        save(graphics/(key+'.png'))


def play():
    sheet(1280,136,'#142b3a')
    for y in (0,132):
        box(0,y,1280,4,'#ffedc6')
    save(game/'12_Lane/Background_Main.png')
    sheet(1280,40,'#162f3b')
    box(0,36,1280,4,'#ffedc6')
    save(game/'12_Lane/Background_Sub.png')
    for name,c in [('Red',flame),('Blue',surf),('Yellow',sun),('Background_GoGo','#f97226')]:
        sheet(1280,136)
        for x in range(1280):
            pen.rectangle(points([x,0,x+1,136]), c+f'{int(90*(1-x/1280)**2):02x}')
        save(game/f'12_Lane/{name}.png')
    for name,c in [('Bar','#adcddd88'),('Bar_Branch',sun)]:
        sheet(5,130,c)
        save(game/(name+'.png'))
    sheet(130,130)
    for r,c in [(63,pearl),(58,ink),(52,'#92b4b9'),(50,ink),(12,'#90b1ab')]:
        disk(65,65,r,c)
    save(notes/'HitCircle.png')
    sheet(780,130)
    for i,c in enumerate([flame,surf,flame,surf,sun,'#fe905c']):
        x=65+i*130
        r=61 if i in (2,3) else 46
        disk(x,65,r+3,ink)
        disk(x,65,r,pearl)
        disk(x,65,r-5,c)
    save(notes/'Notes.png')
    for name,count in [('Rolls',6),('Balloons',7)]:
        sheet(count*130,130)
        for i in ([0,3] if count==6 else [4]):
            r=56 if i==3 else 39
            x=i*130+65
            for size,c in [(r,pearl),(r-5,sun if i!=4 else flame)]:
                disk(x,65,size,c)
                disk(x+260,65,size,c)
                box(x,65-size,260,2*size,c)
            for j in (0,260):
                line([x+j-8,49,x+j+7,65,x+j-8,81],ink,8)
        if count==7:
            for x,c in [(65,'#ff9062'),(325,'#68d8a2')]:
                disk(x,65,56,pearl)
                disk(x,65,51,c)
                line([x+54,65,x+75,58,x+99,71,x+122,62],pearl,4)
        save(notes/(name+'.png'))
    sheet(52,84)
    box(4,0,44,83,sun,18)
    box(9,8,13,55,pearl,6)
    save(game/'Notes_Arm.png')
    sheet(130,130)
    disk(65,65,47,flame)
    disk(65,65,38,ink)
    line([47,47,83,83],flame,9)
    line([47,83,83,47],flame,9)
    save(game/'Mine.png')
    sheet(136,30*20)
    for i,t in enumerate(['DON','DON','DON','KA','KA','DON','KA','ROLL','—','•','ROLL','POP','•','ROLL','ROLL','POP','DON','KA','DON','KA']):
        label(66,15+i*30,t,19,pearl)
    save(game/'SENotes.png')
    sheet(210,350)
    for i,t in enumerate(['GOOD','OK','MISS','BONUS','BOOM']):
        font = ImageFont.truetype(str(skin/'RussoOne-Regular.ttf'),44*s)
        for dy,w,c in [(2,7,pearl),(4,5,ink),(0,5,ink),(0,0,['#ffcb32',surf,flame,pearl,flame][i])]:
            pen.text(points([105,31+dy+70*i]),t,anchor='mm',fill=c,font=font,stroke_width=w*s,stroke_fill=c)
    save(game/'Judges Skin/1/Judge.png')
    for size,rows,name in [(224,2,'Explosion'),(152,1,'Bomb')]:
        sheet(size*7,size*rows)
        for j in range(rows):
            for i in range(7):
                x,y=(i+.5)*size,(j+.5)*size
                t = i/7
                radius = size*(.16+.31*(1-(1-t)**2))
                color = surf if j else sun
                def ring(r, w, c):
                    pen.ellipse(points([x-r,y-r,x+r,y+r]),outline=c,width=round(w*s))
                # GOOD opens like a drumhead struck from the center. OK
                # sends two smaller, slower ripples through the rim.
                if not j:
                    disk(x,y,radius*.82,'#ff9922'+f'{int(140*(1-t)**2):02x}')
                    for k in range(24):
                        a = k*tau/24
                        inner = radius*.63
                        outer = min(size*.49,radius+(36 if k%2 else 15)*(1-t))
                        line([x+inner*cos(a),y+inner*sin(a),x+outer*cos(a),y+outer*sin(a)],
                             sun if k%2 else '#ff8521',max(1,7*(1-t)))
                ring(radius, 12*(1-t), color)
                ring(radius-9, 4*(1-t), pearl)
                if j:
                    ring(radius*(.44+.43*t), 7*(1-t),surf)
        save(notes/f'Hit/{name}.png')
    sheet(48,48)
    pen.ellipse(points([4,4,44,44]),outline=sun,width=3*s)
    save(notes/'Hit/FireWorks.png')
    sheet(5*154,90)
    for i in range(5):
        box(i*154+2,5,149,78,sun,38)
        disk(i*154+23,45,6+i,flame)
    save(notes/'Roll.png')
    sheet(170,80)
    box(0,0,169,78,sun,39)
    save(notes/'Balloon.png')
    for n,path in [(10,game/'11_Balloon/Number_Roll.png'),(11,graphics/'6_Result/Number.png')]:
        sheet(n*38,56)
        for i,v in enumerate('0123456789%'[:n]):
            label(19+i*38,28,v,39,pearl,3)
        save(path)


def sound():
    rng=Random(293)
    bank={'dong':(128,69,.32,.08),'ka':(1420,740,.095,.4),'clap':(430,830,.13,.75),
          'Adlib':(930,1210,.23,.06),'Move':(625,630,.08,.03),'Decide':(780,1170,.22,.025),
          'Cancel':(587,392,.16,.04),'Change':(900,880,.09,.05),'Game start':(392,784,.42,.02),
          'Game end':(587,880,.44,.05),'balloon':(380,190,.22,.35),'Bomb':(110,62,.42,.48)}
    for key,(a,b,length,noise) in bank.items():
        dest = root/'Skin/Global/HitSounds/Matsuri' if key in ('dong','ka','clap','Adlib') else skin/'Sounds'
        samples=array('h')
        for i in range(int(44100*length)):
            t=i/44100
            transient=exp(-t*80)
            wave=sin(tau*t*(a+a*.55*transient))*.5+sin(tau*t*b)*.31+sin(tau*t*a*2.03)*.13
            sample=wave*(1-noise)+noise*rng.uniform(-1,1)
            samples.append(round(29400*sample*min(t*1600,1)*exp(-7*t/length)))
        subprocess.run(['ffmpeg','-loglevel','error','-y','-f','s16le','-ar','44100','-ac','1',
                        '-i','pipe:0','-ac','2','-c:a','vorbis','-strict','experimental','-b:a','160k',str(dest/(key+'.ogg'))],
                       input=samples.tobytes(),check=True)


if __name__ == '__main__':
    art()
    interface()
    play()
    sound()
