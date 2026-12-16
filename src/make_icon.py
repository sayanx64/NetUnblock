# Generates src/icon.ico (icon D: an open padlock with a Z on a dark indigo rounded square).
from PIL import Image, ImageDraw
import os

S = 1024; k = S / 256
def b(*v): return [x * k for x in v]
img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
d = ImageDraw.Draw(img)
NAVY, LILAC, BODY = (30, 27, 75, 255), (167, 139, 250, 255), (224, 231, 255, 255)
d.rounded_rectangle(b(8, 8, 248, 248), radius=56 * k, fill=NAVY)
# open shackle: right leg into the body, left leg lifted
d.arc(b(72, 46, 196, 150), start=180, end=360, fill=LILAC, width=int(20 * k))
d.line(b(186, 98, 186, 124), fill=LILAC, width=int(20 * k))
d.line(b(82, 98, 82, 104), fill=LILAC, width=int(20 * k))
d.rounded_rectangle(b(64, 118, 192, 214), radius=18 * k, fill=BODY)
# Z on the body
w = int(14 * k)
d.line(b(104, 142, 152, 142), fill=NAVY, width=w)
d.line(b(152, 142, 104, 192), fill=NAVY, width=w)
d.line(b(104, 192, 152, 192), fill=NAVY, width=w)
for x, y in ((104, 142), (152, 142), (104, 192), (152, 192)):
    d.ellipse(b(x - 7, y - 7, x + 7, y + 7), fill=NAVY)

img = img.resize((256, 256), Image.LANCZOS)
here = os.path.dirname(os.path.abspath(__file__))
img.save(os.path.join(here, "icon.ico"), sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
img.save(os.path.join(here, "icon-preview.png"))
print("wrote icon.ico")
