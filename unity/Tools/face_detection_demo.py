"""Render the same public NASA sample with no intervention, detection, and masking."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
from skimage import data, feature

photo = data.astronaut()
detector = feature.Cascade(data.lbp_frontal_face_cascade_filename())
faces = detector.detect_multi_scale(photo, 1.2, 1, (60, 60), (160, 160))
if not faces:
    raise RuntimeError("No face detected")
original = Image.fromarray(photo)
warning, masked = original.copy(), original.copy()
for face in faces:
    x, y = face["c"], face["r"]
    box = (x, y, x + face["width"], y + face["height"])
    ImageDraw.Draw(warning).rectangle(box, outline="#ffca27", width=5)
    patch = original.crop(box).resize((7, 7), Image.Resampling.BOX)
    masked.paste(patch.resize((face["width"], face["height"]), Image.Resampling.NEAREST), box)
sheet = Image.new("RGB", (1536, 574), "#172e32")
draw = ImageDraw.Draw(sheet)
font = ImageFont.truetype("C:/Windows/Fonts/malgun.ttf", 24)
for i,(view,title) in enumerate(zip((original, warning, masked),("원본","얼굴 탐지 · 위치 경고","자동 모자이크"))):
    sheet.paste(view,(512*i,62))
    draw.text((512*i+20,12),title,font=font,fill="white")
out = Path(__file__).resolve().parents[1]/"Build/FaceDetectionDemo.png"
sheet.save(out)
print(f"{len(faces)} face(s) detected; {out}")
