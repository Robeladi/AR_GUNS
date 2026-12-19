# Suoni

`build_sounds.py` prende le registrazioni CC0 scaricate da OpenGameArt (elenco e autori in
`ThirdParty/NOTICE.md`), isola i singoli colpi, taglia, normalizza e scrive gli OGG mono 44,1 kHz in
`Assets/ARGuns/Resources/Sounds`. Serve solo per rigenerarli: i file pronti sono già nel progetto.

Le serie `Nome_0..n` sono variazioni dello stesso suono: `SoundBank` ne sceglie una a caso.
Se un file manca, il gioco usa un suono sintetizzato via codice.

Requisiti: Python 3, numpy, ffmpeg con libvorbis. Uso: `python3 build_sounds.py <cartella sorgenti> Assets/ARGuns/Resources/Sounds`.
