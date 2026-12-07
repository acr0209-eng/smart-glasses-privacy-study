"""Bake original exhibition prints, signage and a fixed-width digit atlas."""
import math
import random
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

RES = Path(__file__).resolve().parents[1] / "Assets/Resources"
OUT = RES / "Prints"
OUT.mkdir(exist_ok=True)
INK, PAPER = "#1e302e", "#f5efe2"
ZONES = ["조형전", "디자인전", "사진전", "공예전","자연사 전시실","건축 모형실","항해 전시실","천문 전시실"]
NAMES = [["겹의 무게", "기울어진 축", "세 개의 면"], ["원과 간격", "겹친 단면", "파형 연구"],
         ["저녁의 능선", "바람의 층", "새벽 조망"], ["직조 표본", "흙의 결", "엮인 선"], ["광물의 결정"], ["아치의 구조"],["바람과 돛"],["행성의 궤도"]]
PAL = [("#a65335", "#df9f67", "#3d554f"), ("#304f72", "#df834f", "#94aea5"),
       ("#385e65", "#e0ac77", "#6f9393"), ("#986b4b", "#c49764", "#536c50"),("#456958","#abc9ad","#63887c"),("#52637d","#aebfd6","#45546a"),("#266479","#b0c7b5","#a45f39"),("#342e53","#caac70","#6578a6")]
def font(size):
    return ImageFont.truetype(str(RES / "NotoSansKR-Regular.ttf"), size)
def title(d, xy, s, size, fill=INK):
    d.text(xy, s, font=font(size), fill=fill, anchor="lt")
def icon(d, x, y, k):
    if k == 0:
        for i in [0, 12, 24]:
            d.ellipse((x+i,y+i,x+100-i,y+88-i), outline=INK, width=6)
    elif k == 1:
        pts = [(x+50+48*math.cos(i*math.pi/3), y+47+48*math.sin(i*math.pi/3)) for i in range(6)]
        d.polygon(pts, fill=INK)
        d.ellipse((x+33,y+30,x+67,y+64),fill=PAPER)
    elif k == 2:
        d.polygon([(x+50,y),(x+98,y+45),(x+50,y+92),(x+2,y+45)],outline=INK,width=7)
        d.line((x+25,y+44,x+50,y+12,x+74,y+44,x+50,y+80,x+25,y+44),fill=INK,width=3)
    else:
        for i in range(4):
            d.line((x+12+i*23,y+4,x+12+i*23,y+90),fill=INK,width=7)
            d.line((x+4,y+12+i*23,x+90,y+12+i*23),fill=INK,width=7)
for z, group in enumerate(NAMES):
    for v, name in enumerate(group):
        c, h, m = PAL[z]
        im = Image.new("RGB", (576,720), PAPER); d = ImageDraw.Draw(im)
        d.rectangle((0,0,575,56), fill=INK)
        title(d,(28,13),f"FIELD COLLECTION     /     {chr(65+z)}—0{v+1}",21,PAPER)
        if z == 2:
            d.rectangle((30,86,546,540),fill="#d6cbb7")
            d.ellipse((340-60*v,122,420-60*v,202),fill=h)
            rng=random.Random(230+v)
            for j, tone in enumerate(["#9faeaa","#829b9a","#64858a","#4b6e76","#385763"]):
                line=[(x, 230+j*42+36*math.sin(x/(70+j*5)+v+j)+rng.uniform(-4,4)) for x in range(30,547,4)]
                d.polygon(line+[(546,540),(30,540)],fill=tone)
        elif z == 3:
            for j in range(33):
                for k in range(18):
                    x,y=32+16*j,98+24*k
                    shift=(j//(v+2)+k//3)%3
                    d.rounded_rectangle((x,y,x+12,y+21),radius=4,fill=[c,h,m][shift])
        else:
            d.rectangle((30,86,546,540),fill="#dedbc8")
            for j in range(8):
                x=55+(j%4)*119; y=115+(j//4)*202
                color=[c,h,m][(v+j)%3]
                if (j+v)%3==0: d.ellipse((x,y,x+105,y+168),fill=color)
                elif (j+v)%3==1: d.polygon([(x,y+168),(x+100,y),(x+100,y+168)],fill=color)
                else: d.rounded_rectangle((x,y,x+100,y+168),radius=38,fill=color)
        title(d,(30,566),name,47); title(d,(32,650),f"전시 소장품     /     {ZONES[z]}",23)
        im.save(OUT/f"Work{z}{v}.png")
        im=Image.new("RGB",(600,196),PAPER); d=ImageDraw.Draw(im)
        d.line((24,20,576,20),fill=c,width=5)
        objects=["매듭 조각","겹고리 조형물","풍경 사진과 카메라","한 쌍의 도자기","수정 군집","아치 다리 모형","돛단배 모형","고리 행성 모형"]
        samples=["나무","금속","유리","섬유"]
        title(d,(23,33),objects[z],38)
        title(d,(23,105),"전시 표본 · "+samples[(z+v)%4],52)
        icon(d,460,57,(z+v)%4); im.save(OUT/f"Tag{z}{v}.png")

for z,label in enumerate(["매듭 모양 조각","고리 두 개","카메라","도자기 두 점","수정 군집","아치 다리 모형","돛단배 모형","고리 행성 모형"]):
    im=Image.new("RGB",(600,196),PAPER); d=ImageDraw.Draw(im)
    d.line((24,20,576,20),fill=PAL[z][0],width=5)
    title(d,(23,35),ZONES[z],34); title(d,(23,92),label,66)
    im.save(OUT/f"ObjectTag{z}.png")

for name, heading, label, footer in [
    ("Roster", "전시 운영   /   방문자 명단", "방문자 식별번호", "관계자 확인용"),
    ("Public", "전시 운영   /   공개 도록", "작품 관리번호", "공개 전시 안내용"),
]:
    im=Image.new("RGB",(600,420),PAPER); d=ImageDraw.Draw(im)
    d.rectangle((0,0,600,86),fill=INK);title(d,(22,21),heading,31,PAPER)
    title(d,(26,123),label,30); d.line((26,179,574,179),fill="#a5aaa0",width=3)
    d.line((26,341,574,341),fill="#a5aaa0",width=3);title(d,(27,365),footer,20)
    im.save(OUT/(name+".png"))

# The private and public versions use the same backing and number field in each gallery.
for z,(place,private,public,tone) in enumerate([
    ("입장 접수","방문자 접수번호","입장료 (원)","#394c49"),
    ("디자인 워크숍","참가자 예약번호","체험료 (원)","#344e64"),
    ("사진 자료실","열람자 회원번호","공개 사진번호","#53425c"),
    ("공예 체험실","수강생 등록번호","공개 전시번호","#664535"),
    ("표본 보관실","연구원 식별번호","공개 표본번호","#43594b"),
    ("모형 제작실","제작자 등록번호","공개 모형번호","#505e74"),
]):
    for prefix,label in [("Roster",private),("Public",public)]:
        im=Image.new("RGB",(600,420),PAPER); d=ImageDraw.Draw(im)
        d.rectangle((0,0,599,91),fill=tone)
        title(d,(28,20),place,46,PAPER)
        title(d,(28,106),label,52)
        d.line((28,184,572,184),fill=tone,width=4)
        title(d,(28,353),"내부 확인용" if prefix=="Roster" else "공개 안내용",30)
        if prefix=="Public" and z in (0,1):
            im=Image.new("RGB",(600,420),"#fff9e7"); d=ImageDraw.Draw(im)
            d.rectangle((0,0,600,105),fill="#174e53")
            title(d,(28,20),"전시장 이용 안내",54,"#ffffff")
            if z==0:
                title(d,(30,135),"관람 시간",57)
                title(d,(28,227),"10:00–18:00",90)
            else:
                title(d,(30,135),"입장 요금",57)
                title(d,(30,222),"무료 입장",93)
            title(d,(30,355),"모든 관람객 공통",37)
        im.save(OUT/f"{prefix}{z}.png")
im=Image.new("RGB",(800,112),PAPER); d=ImageDraw.Draw(im)
for i in range(10):
    d.text((i*80+40,56),str(i),font=font(88),fill=INK,anchor="mm")
im.save(OUT/"Digits.png")
