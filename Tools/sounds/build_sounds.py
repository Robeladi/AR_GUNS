"""
Prepara i suoni di AR Guns da registrazioni CC0 (vedi ThirdParty/NOTICE.md).
Uso: python3 build_sounds.py <cartella sorgenti> <Assets/ARGuns/Resources/Sounds>
  <sorgenti>/x/Prepared SFX Library/...   (The Free Firearm Sound Library, OpenGameArt)
  <sorgenti>/oga/...                      (altri pacchetti CC0 da OpenGameArt)
Richiede ffmpeg (con libvorbis) e numpy.
"""
import os, sys, subprocess, numpy as np
SRC, OUT = sys.argv[1], sys.argv[2]
os.makedirs(OUT, exist_ok=True)
SR = 44100
FFL = os.path.join(SRC, 'x', 'Prepared SFX Library')
OGA = os.path.join(SRC, 'oga')

def load(path):
    raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', path, '-ac', '1', '-ar', str(SR), '-f', 'f32le', '-'],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, dtype=np.float32).copy()

def shot_starts(x, thr_db=-20, merge=0.5):
    win = int(SR * 0.005)
    env = np.sqrt(np.convolve(x ** 2, np.ones(win) / win, 'same')) + 1e-9
    db = 20 * np.log10(env / env.max())
    res, last = [], -9
    for i in range(1, len(db)):
        if db[i] > thr_db and db[i - 1] <= thr_db and i / SR - last > merge:
            res.append(i / SR); last = i / SR
    return res

def save(name, x, peak_db=-1.0, fade=0.25):
    x = x.astype(np.float32)
    n = len(x); f = int(n * fade)
    if f > 0: x[-f:] *= np.linspace(1, 0, f) ** 2
    fi = min(int(SR * 0.003), n)
    x[:fi] *= np.linspace(0, 1, fi)
    p = np.abs(x).max()
    if p > 0: x *= (10 ** (peak_db / 20)) / p
    path = os.path.join(OUT, name + '.ogg')
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(SR), '-ac', '1', '-i', '-',
                    '-c:a', 'libvorbis', '-q:a', '4', path], input=x.tobytes(), check=True)
    return path

def seg(x, a, b): return x[int(a * SR):int(b * SR)]

# --- Spari: ogni colpo singolo dei file della libreria diventa una variazione.
SHOTS = {
    'Pistol':   (['Walther PPQ/X_39P.wav', 'Walther PPQ/X_31P.wav'], 1.1),
    'Smg':      (['Carl Gustav M45/G_31P.wav', 'Carl Gustav M45/G_20P.wav'], 0.7),
    'Shotgun':  (['Nova/O_21P.wav', 'Nova/O_17P.wav'], 1.6),
    'Assault':  (['AR-15/D_32P.wav', 'AR-15/D_24P.wav'], 0.9),
    'Lmg':      (['AK-47/C_28P.wav', 'AK-47/C_31P.wav'], 0.9),
    'Marksman': (['SKS/U_14P.wav', 'SKS/U_19P.wav'], 1.6),
}
for weapon, (files, length) in SHOTS.items():
    k = 0
    for f in files:
        x = load(os.path.join(FFL, f))
        st = shot_starts(x)
        for i, t in enumerate(st):
            end = min(t + length, st[i + 1] - 0.02 if i + 1 < len(st) else len(x) / SR)
            if end - t < length * 0.6: continue
            save(f'Shot_{weapon}_{k}', seg(x, max(0, t - 0.01), end), fade=0.35); k += 1
            if k >= 5: break
        if k >= 5: break
    print(weapon, k, 'variazioni')

# --- Ricariche, pompa, clic
x = load(os.path.join(OGA, 'gunreload1.wav'))
save('ReloadOut_Pistol', seg(x, 0.0, 1.0), fade=0.1); save('ReloadIn_Pistol', seg(x, 1.0, 1.58), fade=0.2)
x = load(os.path.join(OGA, 'assaultriflereload1_0.wav'))
save('ReloadOut_Rifle', seg(x, 0.0, 0.8), fade=0.1); save('ReloadIn_Rifle', seg(x, 0.8, 1.56), fade=0.2)
sg = os.path.join(OGA, 'shotgunsounds', 'ShotgunSounds')
save('Pump', seg(load(os.path.join(sg, 'Rack.mp3')), 0.55, 1.13), fade=0.2)
save('ShellInsert', seg(load(os.path.join(sg, 'Subsequent Shells.mp3')), 0.6, 1.45), fade=0.25)
x = load(os.path.join(OGA, 'equipmentclicks.wav'))
for i, t in enumerate(shot_starts(x, merge=0.15)):
    save(f'Click_{i}', seg(x, max(0, t - 0.01), t + 0.3), fade=0.4)

# --- Bossoli e rimbalzi (metallo)
for i, f in enumerate(['clink1_0.wav', 'clink2.wav', 'clink3.wav']):
    save(f'Casing_{i}', load(os.path.join(OGA, f)), peak_db=-6, fade=0.3)
for i, f in enumerate(['thud2.wav', 'thud3.wav']):
    save(f'Bounce_{i}', load(os.path.join(OGA, f)), peak_db=-3, fade=0.3)
save('Spoon', load(os.path.join(OGA, 'bing1.wav'))[:int(0.5 * SR)], peak_db=-6, fade=0.5)

# --- Granate
for i in range(3):
    save(f'Explosion_{i}', load(os.path.join(OGA, '25-CC0-bang-sfx', f'cannon_0{i + 1}.ogg')), fade=0.3)
for i in range(3):
    save(f'FlashBang_{i}', load(os.path.join(OGA, '25-CC0-bang-sfx', f'bang_0{i + 1}.ogg')), fade=0.3)
for i in range(3):
    save(f'Throw_{i}', load(os.path.join(OGA, 'swishes', 'swishes', f'swish-{i + 1}.wav')), peak_db=-4, fade=0.3)

# --- Colpo a segno, testa, eliminazione e interfaccia (Kenney, CC0)
K = os.path.join(OGA, 'kenney_interfaceSounds')
def kf(name):
    for root, _, files in os.walk(K):
        if name in files: return os.path.join(root, name)
    raise FileNotFoundError(name)
save('HitTick', load(kf('tick_002.ogg')), peak_db=-3, fade=0.2)
save('HeadTick', load(kf('glass_002.ogg')), peak_db=-2, fade=0.2)
save('KillTick', load(kf('confirmation_002.ogg')), peak_db=-2, fade=0.2)
save('UiClick', load(kf('click_002.ogg')), peak_db=-4, fade=0.2)
save('UiCountdown', load(kf('tick_001.ogg')), peak_db=-3, fade=0.2)
save('UiGo', load(kf('confirmation_001.ogg')), peak_db=-3, fade=0.2)
J = os.path.join(OGA, 'jingleSounds_Kenney')
def jf(name):
    for root, _, files in os.walk(J):
        if name in files: return os.path.join(root, name)
    raise FileNotFoundError(name)
save('Victory', load(jf('jingles_STEEL02.ogg')), peak_db=-3, fade=0.15)
save('Defeat', load(jf('jingles_STEEL01.ogg')), peak_db=-3, fade=0.15)
print('ok')
