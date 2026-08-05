from PIL import Image, ImageDraw, ImageFont
import os

logo = r"C:\Users\Leo\Desktop\gestor de presupuestos\BudgetManager\Recursos\LogoDentiPlan.png"
out = r"C:\Users\Leo\Desktop\gestor de presupuestos\installer-deps\DentiPlan-Wizard.png"

# Banner lateral del wizard de Inno Setup (aparece a la izquierda en 'modern' style)
W, H = 164, 314
img = Image.new("RGBA", (W, H), (13, 71, 71, 255))  # teal oscuro acorde al logo
draw = ImageDraw.Draw(img)

# Logo centrado arriba
if os.path.exists(logo):
    lg = Image.open(logo).convert("RGBA")
    # recortar a cuadrado y escalar a ~110px
    s = min(lg.size)
    lg = lg.crop(((lg.width-s)//2, (lg.height-s)//2, (lg.width+s)//2, (lg.height+s)//2))
    lg = lg.resize((110, 110), Image.LANCZOS)
    img.paste(lg, ((W-110)//2, 70), lg)

# Texto "DentiPlan" abajo
try:
    font = ImageFont.truetype("C:\\Windows\\Fonts\\segoeui.ttf", 26)
except Exception:
    font = ImageFont.load_default()
draw.text((W//2, 210), "DentiPlan", fill=(255,255,255,255), font=font, anchor="mm")

# Subtitulo
try:
    font2 = ImageFont.truetype("C:\\Windows\\Fonts\\segoeui.ttf", 11)
except Exception:
    font2 = ImageFont.load_default()
draw.text((W//2, 245), "Gestor de Presupuestos", fill=(200,230,230,255), font=font2, anchor="mm")

img.save(out)
print("Banner generado:", out, os.path.getsize(out), "bytes")
