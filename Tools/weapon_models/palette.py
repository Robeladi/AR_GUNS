# Colori sRGB realistici + metallic/smoothness (Standard shader). Usati sia per l'anteprima sia per Unity.
P = {
 'Black':      ('1D1E20', 0.10, 0.35),  # polimero nero
 'Black2':     ('161718', 0.10, 0.30),
 'Grey':       ('3A3C3F', 0.05, 0.30),  # polimero grigio scuro
 'DarkMetal':  ('2A2C2F', 0.55, 0.45),  # acciaio brunito/parkerizzato
 'Metal':      ('34373B', 0.65, 0.50),
 'LightMetal': ('4A4E53', 0.70, 0.55),
 'Main':       ('2A2C2E', 0.25, 0.40),  # M4: alluminio anodizzato nero
 'MainDark':   ('1C1D1F', 0.15, 0.35),
 'MainLight':  ('35383C', 0.30, 0.40),
 'Wood':       ('6A4529', 0.00, 0.30),  # noce
 'Tan':        ('7F6A4F', 0.05, 0.35),  # Flat Dark Earth
 'TanDark':    ('5E4F3C', 0.05, 0.35),
 'DarkWood':   ('4A2E1D', 0.00, 0.28),
 'Green':      ('4A5233', 0.00, 0.30),
 'Glass':      ('0E1520', 0.30, 0.95),
 'SightBody':  ('202124', 0.35, 0.45),
 'SightLens':  ('5A1410', 0.20, 0.95),  # lente con riflesso rosso
 'OliveDrab':  ('4B5320', 0.10, 0.35),  # verde oliva militare
 'FlashBody':  ('6B6E5A', 0.20, 0.40),  # grigio-verde
}
def lin(hexs):
    import numpy as np
    c=np.array([int(hexs[i:i+2],16)/255 for i in (0,2,4)])
    return list(np.where(c<=0.04045,c/12.92,((c+0.055)/1.055)**2.4))
